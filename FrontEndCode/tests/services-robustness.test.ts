/// <reference types="vite/client" />
import { beforeEach, describe, expect, it, vi } from "vitest";

vi.mock("@/lib/api", () => {
  const fn = () => vi.fn();
  return { api: { get: fn(), post: fn(), put: fn(), delete: fn(), patch: fn() }, resolveApiBaseUrl: () => "http://x/api" };
});

import { api } from "@/lib/api";

const modules = import.meta.glob("../lib/services/*.ts", { eager: true }) as Record<string, Record<string, unknown>>;
const mocked = api as unknown as Record<"get" | "post" | "put" | "delete" | "patch", ReturnType<typeof vi.fn>>;

/** What the server might answer with: nothing useful at all, in every shape the services have to cope with. */
const answers: [string, unknown][] = [
  ["null", null],
  ["empty object", {}],
  ["empty list", []],
  ["wrapped empty list", { success: true, data: [] }],
  ["wrapped null", { success: true, data: null }],
  ["wrapped PascalCase", { Success: true, Data: [] }],
  ["failure", { success: false, message: "boom" }],
  ["string", "oops"],
];

/** Plausible arguments: ids, a text, and an empty payload object. */
const day = new Date();
const argSets: unknown[][] = [
  [1, 1],
  ["x", 1],
  [{}],
  [[1, 2]],
  [{}, [1, 2]],
  [1, { companyId: 1, reason: "r" }],
  [{ from: day, to: day, companyId: 1 }],
  [{ companyId: 1, from: day, to: day }, 1],
];

describe("service functions never crash on an unexpected answer", () => {
  beforeEach(() => {
    vi.stubGlobal("localStorage", { getItem: () => null, setItem: () => undefined, removeItem: () => undefined });
    for (const fn of Object.values(mocked)) fn.mockReset();
    for (const level of ["log", "info", "warn", "debug", "error"] as const) vi.spyOn(console, level).mockImplementation(() => undefined);
  });

  it("covers every service module", () => {
    expect(Object.keys(modules).length).toBeGreaterThan(50);
  });

  it("an empty or malformed answer never causes a TypeError or ReferenceError inside a service function", async () => {
    const crashes = new Set<string>();
    let calls = 0;
    for (const [file, mod] of Object.entries(modules)) {
      for (const [name, fn] of Object.entries(mod)) {
        if (typeof fn !== "function" || /^[A-Z]/.test(name)) continue;
        for (const [label, body] of answers) {
          for (const verb of Object.keys(mocked) as (keyof typeof mocked)[]) mocked[verb].mockResolvedValue({ data: body, status: 200, headers: {} });
          let ok = false;
          let lastCrash = "";
          for (const args of argSets) {
            calls++;
            try {
              await (fn as (...a: unknown[]) => unknown)(...args);
              ok = true;
            } catch (e) {
              if (e instanceof TypeError || e instanceof ReferenceError) lastCrash = e.message;
              else ok = true;
            }
          }
          // crashing on every argument shape means the answer, not the arguments, is what the function cannot cope with
          if (!ok) crashes.add(`${file.split("/").pop()}::${name} [${label}] -> ${lastCrash}`);
        }
      }
    }
    expect(calls).toBeGreaterThan(5000);
    expect([...crashes].sort()).toEqual([]);
  }, 120_000);
});
