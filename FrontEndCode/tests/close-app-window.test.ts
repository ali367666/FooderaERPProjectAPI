// @vitest-environment jsdom
import { afterEach, beforeEach, expect, it, vi } from "vitest";
import { closeAppWindow } from "@/lib/close-app-window";

const displayedAs = (mode: string) =>
  vi.stubGlobal("matchMedia", (query: string) => ({ matches: query === `(display-mode: ${mode})` }));

beforeEach(() => {
  vi.useFakeTimers();
  vi.spyOn(window, "close").mockImplementation(() => undefined);
  vi.spyOn(console, "error").mockImplementation(() => undefined); // jsdom cannot navigate to the scheme
  document.title = "Integra";
});
afterEach(() => {
  vi.useRealTimers();
  vi.restoreAllMocks();
  vi.unstubAllGlobals();
});

it("marks the app window for the helper, then gives its title back", async () => {
  displayedAs("standalone");
  const closing = closeAppWindow();
  await vi.advanceTimersByTimeAsync(400);
  expect(window.close).toHaveBeenCalled();
  expect(document.title).toMatch(/^Integra [0-9a-f]{32}$/);
  await vi.advanceTimersByTimeAsync(6000);
  await closing;
  expect(document.title).toBe("Integra");
});

it("never asks the helper to close an ordinary browser tab", async () => {
  displayedAs("browser");
  const closing = closeAppWindow();
  await vi.advanceTimersByTimeAsync(400);
  await closing;
  expect(document.title).toBe("Integra");
});
