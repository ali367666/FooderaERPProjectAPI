// @vitest-environment jsdom
import { cleanup, render } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { F11Fullscreen } from "@/components/pos/f11-fullscreen";

const request = vi.fn(() => Promise.resolve());
const exit = vi.fn(() => Promise.resolve());

function setUp(element: Element | null, browserFullscreen = false) {
  Object.defineProperty(document, "fullscreenEnabled", { configurable: true, value: true });
  Object.defineProperty(document, "fullscreenElement", { configurable: true, value: element });
  Object.defineProperty(document, "exitFullscreen", { configurable: true, value: exit });
  Object.defineProperty(document.documentElement, "requestFullscreen", { configurable: true, value: request });
  vi.stubGlobal("matchMedia", () => ({ matches: browserFullscreen }));
  render(<F11Fullscreen />);
}

function press(init: KeyboardEventInit) {
  const event = new KeyboardEvent("keydown", { bubbles: true, cancelable: true, ...init });
  document.body.dispatchEvent(event);
  return event;
}

beforeEach(() => vi.clearAllMocks());
afterEach(() => {
  cleanup();
  vi.unstubAllGlobals();
});

describe("F11 on the till", () => {
  it("opens the page's own full screen instead of the browser's", () => {
    setUp(null);
    expect(press({ key: "F11" }).defaultPrevented).toBe(true);
    expect(request).toHaveBeenCalledTimes(1);
  });

  it("leaves the full screen the settings button opened", () => {
    setUp(document.documentElement);
    press({ key: "F11" });
    expect(exit).toHaveBeenCalledTimes(1);
    expect(request).not.toHaveBeenCalled();
  });

  it("is left to the browser when the browser's own full screen is already on", () => {
    setUp(null, true);
    expect(press({ key: "F11" }).defaultPrevented).toBe(false);
    expect(request).not.toHaveBeenCalled();
  });

  it("ignores a held key and other keys", () => {
    setUp(null);
    press({ key: "F11", repeat: true });
    press({ key: "F10" });
    expect(request).not.toHaveBeenCalled();
  });
});
