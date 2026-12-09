import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { AxiosError, type InternalAxiosRequestConfig } from "axios";
// The client keeps module state (the "already redirecting" flag), so every test loads a fresh copy of it and of axios.
let axios: typeof import("axios").default;
let api: typeof import("@/lib/api").api;
let resolveApiBaseUrl: typeof import("@/lib/api").resolveApiBaseUrl;

type Handler = (config: InternalAxiosRequestConfig) => Promise<unknown>;

/** A browser-like world: localStorage, sessionStorage and a window with a mutable location. */
function stubBrowser(pathname = "/dashboard/orders", hostname = "localhost") {
  const store = new Map<string, string>();
  const storage = {
    getItem: (k: string) => store.get(k) ?? null,
    setItem: (k: string, v: string) => void store.set(k, v),
    removeItem: (k: string) => void store.delete(k),
  };
  const location = { pathname, search: "?a=1", hostname, href: "" };
  vi.stubGlobal("window", { location });
  vi.stubGlobal("localStorage", storage);
  vi.stubGlobal("sessionStorage", { ...storage, getItem: () => null, removeItem: () => undefined });
  return { store, location };
}

const respond = (config: InternalAxiosRequestConfig, status: number, data: unknown = {}) =>
  ({ data, status, statusText: "", headers: {}, config });

const failWith = (config: InternalAxiosRequestConfig, status: number, data: unknown = {}) =>
  Promise.reject(new AxiosError(`status ${status}`, String(status), config, undefined, respond(config, status, data) as never));

function useAdapter(handler: Handler) {
  api.defaults.adapter = async (config) => {
    const result = (await handler(config)) as ReturnType<typeof respond>;
    return result;
  };
}

describe("api client", () => {
  beforeEach(async () => {
    vi.resetModules();
    axios = (await import("axios")).default;
    ({ api, resolveApiBaseUrl } = await import("@/lib/api"));
  });
  afterEach(() => {
    vi.unstubAllGlobals();
    vi.restoreAllMocks();
  });

  describe("base url", () => {
    it("uses the local https backend on localhost and the plain-http one on a LAN address", () => {
      stubBrowser("/", "localhost");
      expect(resolveApiBaseUrl()).toBe("https://localhost:7145/api");
      stubBrowser("/", "192.168.1.20");
      expect(resolveApiBaseUrl()).toBe("http://192.168.1.20:5167/api");
    });
    it("falls back to localhost without a browser", () => {
      vi.unstubAllGlobals();
      expect(resolveApiBaseUrl()).toBe("https://localhost:7145/api");
    });
  });

  describe("request headers", () => {
    it("sends the bearer token and the device key when they are stored", async () => {
      const { store } = stubBrowser("/pos");
      store.set("token", "T1");
      store.set("fooderaDeviceKey", "DK");
      let seen: InternalAxiosRequestConfig | undefined;
      useAdapter(async (c) => { seen = c; return respond(c, 200); });

      await api.get("/x");

      expect(seen!.headers.Authorization).toBe("Bearer T1");
      expect(seen!.headers["X-Device-Key"]).toBe("DK");
      expect(seen!.headers["X-Company-Id"]).toBeUndefined();
    });
    it("sends nothing extra for a signed-out browser", async () => {
      stubBrowser("/pos");
      let seen: InternalAxiosRequestConfig | undefined;
      useAdapter(async (c) => { seen = c; return respond(c, 200); });
      await api.get("/x");
      expect(seen!.headers.Authorization).toBeUndefined();
      expect(seen!.headers["X-Device-Key"]).toBeUndefined();
    });
    it("adds the selected company only on dashboard pages and only when it is a positive number", async () => {
      const { store, location } = stubBrowser("/dashboard/orders");
      let seen: InternalAxiosRequestConfig | undefined;
      useAdapter(async (c) => { seen = c; return respond(c, 200); });

      store.set("dashboardSelectedCompanyId", "7");
      await api.get("/x");
      expect(seen!.headers["X-Company-Id"]).toBe("7");

      store.set("dashboardSelectedCompanyId", "0");
      await api.get("/x");
      expect(seen!.headers["X-Company-Id"]).toBeUndefined();

      store.set("dashboardSelectedCompanyId", "7");
      location.pathname = "/pos";
      await api.get("/x");
      expect(seen!.headers["X-Company-Id"]).toBeUndefined();
    });
  });

  describe("error handling", () => {
    it("sends the user to the licence page when the device is not licensed, once", async () => {
      const { location } = stubBrowser("/dashboard/orders");
      useAdapter((c) => failWith(c, 403, { code: "LICENSE_REQUIRED" }));
      await expect(api.get("/x")).rejects.toBeInstanceOf(AxiosError);
      expect(location.href).toBe(`/license?next=${encodeURIComponent("/dashboard/orders?a=1")}`);

      location.href = "";
      location.pathname = "/license";
      await expect(api.get("/x")).rejects.toBeInstanceOf(AxiosError);
      expect(location.href).toBe("");
    });
    it("shows the subscription page for an expired or archived company", async () => {
      const { location } = stubBrowser("/dashboard");
      useAdapter((c) => failWith(c, 403, { code: "SUBSCRIPTION_EXPIRED" }));
      await expect(api.get("/x")).rejects.toBeDefined();
      expect(location.href).toBe("/subscription-expired?reason=expired");

      useAdapter((c) => failWith(c, 403, { code: "COMPANY_ARCHIVED" }));
      await expect(api.get("/x")).rejects.toBeDefined();
      expect(location.href).toBe("/subscription-expired?reason=archived");
    });
    it("asks an unregistered device to register", async () => {
      const { location } = stubBrowser("/pos");
      useAdapter((c) => failWith(c, 403, { code: "DEVICE_NOT_REGISTERED" }));
      await expect(api.get("/x")).rejects.toBeDefined();
      expect(location.href).toContain("/device-register?next=");
    });
    it("passes other errors through untouched", async () => {
      const { location } = stubBrowser("/dashboard");
      useAdapter((c) => failWith(c, 500));
      await expect(api.get("/x")).rejects.toBeDefined();
      useAdapter((c) => failWith(c, 403, { code: "SOMETHING_ELSE" }));
      await expect(api.get("/x")).rejects.toBeDefined();
      expect(location.href).toBe("");
    });
  });

  describe("expired access token", () => {
    it("refreshes the token once and replays the request with the new one", async () => {
      const { store } = stubBrowser("/dashboard");
      store.set("token", "old");
      store.set("refreshToken", "R1");
      const post = vi.spyOn(axios, "post").mockResolvedValue({ data: { success: true, data: { accessToken: "new", refreshToken: "R2" } } });
      const seenAuth: (string | undefined)[] = [];
      useAdapter(async (c) => {
        seenAuth.push(c.headers.Authorization as string | undefined);
        return c.headers.Authorization === "Bearer new" ? respond(c, 200, { ok: true }) : failWith(c, 401);
      });

      const result = await api.get("/orders");

      expect((result as { data: unknown }).data).toEqual({ ok: true });
      expect(seenAuth).toEqual(["Bearer old", "Bearer new"]);
      expect(post).toHaveBeenCalledWith(expect.stringContaining("/Auth/refresh-token"), { refreshToken: "R1" });
      expect(store.get("token")).toBe("new");
      expect(store.get("refreshToken")).toBe("R2");
    });
    it("shares one refresh between simultaneous failing requests", async () => {
      const { store } = stubBrowser("/dashboard");
      store.set("token", "old");
      store.set("refreshToken", "R1");
      const post = vi.spyOn(axios, "post").mockResolvedValue({ data: { data: { accessToken: "new" } } });
      useAdapter(async (c) => (c.headers.Authorization === "Bearer new" ? respond(c, 200) : failWith(c, 401)));

      await Promise.all([api.get("/a"), api.get("/b"), api.get("/c")]);

      expect(post).toHaveBeenCalledTimes(1);
    });
    it("signs the user out and goes to the login page when there is no way to refresh", async () => {
      const { store, location } = stubBrowser("/dashboard");
      store.set("token", "old");
      store.set("dashboardSelectedCompanyId", "3");
      useAdapter((c) => failWith(c, 401));

      await expect(api.get("/orders")).rejects.toBeDefined();

      expect(store.has("token")).toBe(false);
      expect(store.has("dashboardSelectedCompanyId")).toBe(false);
      expect(location.href).toBe("/login?expired=1");
    });
    it("signs out when the refresh itself fails", async () => {
      const { store, location } = stubBrowser("/dashboard");
      store.set("token", "old");
      store.set("refreshToken", "R1");
      vi.spyOn(axios, "post").mockRejectedValue(new Error("down"));
      useAdapter((c) => failWith(c, 401));

      await expect(api.get("/orders")).rejects.toBeDefined();

      expect(store.has("token")).toBe(false);
      expect(location.href).toBe("/login?expired=1");
    });
    it("never tries to refresh for the auth endpoints themselves", async () => {
      stubBrowser("/login");
      const post = vi.spyOn(axios, "post");
      useAdapter((c) => failWith(c, 401));
      await expect(api.post("/Auth/login", {})).rejects.toBeDefined();
      expect(post).not.toHaveBeenCalled();
    });
    it("does not loop when the replayed request is rejected again", async () => {
      const { store } = stubBrowser("/dashboard");
      store.set("token", "old");
      store.set("refreshToken", "R1");
      vi.spyOn(axios, "post").mockResolvedValue({ data: { data: { accessToken: "new" } } });
      let calls = 0;
      useAdapter((c) => { calls++; return failWith(c, 401); });

      await expect(api.get("/orders")).rejects.toBeDefined();

      expect(calls).toBe(2);
    });
  });
});
