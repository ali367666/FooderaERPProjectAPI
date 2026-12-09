// @vitest-environment jsdom
import { afterEach, beforeAll, describe, expect, it, vi } from "vitest";
import { cleanup, fireEvent, render, screen } from "@testing-library/react";
import { DateRangePicker, EMPTY_RANGE, formatPeriodRange } from "@/components/date-range-picker";

beforeAll(() => {
  // Radix popovers measure their trigger
  vi.stubGlobal("ResizeObserver", class { observe() {} unobserve() {} disconnect() {} });
});
afterEach(cleanup);

describe("formatPeriodRange", () => {
  it("is empty when no day is set", () => {
    expect(formatPeriodRange(EMPTY_RANGE)).toBe("");
    expect(formatPeriodRange({ ...EMPTY_RANGE, fromTime: "10:00" })).toBe("");
  });
  it("writes both days with their times", () => {
    expect(formatPeriodRange({ from: "2026-11-01", fromTime: "08:00", to: "2026-11-06", toTime: "23:00" })).toBe("01.11.2026 08:00 - 06.11.2026 23:00");
  });
  it("uses the one given day for both ends and leaves out missing times", () => {
    expect(formatPeriodRange({ from: "2026-11-01", fromTime: "", to: "", toTime: "" })).toBe("01.11.2026 - 01.11.2026");
    expect(formatPeriodRange({ from: "", fromTime: "", to: "2026-11-06", toTime: "18:30" })).toBe("06.11.2026 - 06.11.2026 18:30");
  });
});

describe("DateRangePicker", () => {
  it("shows the placeholder for an empty range and the formatted range otherwise", () => {
    const { unmount } = render(<DateRangePicker value={EMPTY_RANGE} onChange={vi.fn()} />);
    expect(screen.getByText("Bütün tarixlər")).toBeTruthy();
    unmount();
    render(<DateRangePicker value={{ from: "2026-11-01", fromTime: "", to: "2026-11-02", toTime: "" }} onChange={vi.fn()} placeholder="x" />);
    expect(screen.getByText("01.11.2026 - 02.11.2026")).toBeTruthy();
  });
  it("opens on today when there is no range, and applies it", () => {
    const onChange = vi.fn();
    render(<DateRangePicker value={EMPTY_RANGE} onChange={onChange} />);
    fireEvent.click(screen.getByText("Bütün tarixlər"));
    fireEvent.click(screen.getByText("Tətbiq et"));
    const today = new Date();
    const iso = `${today.getFullYear()}-${String(today.getMonth() + 1).padStart(2, "0")}-${String(today.getDate()).padStart(2, "0")}`;
    expect(onChange).toHaveBeenCalledWith({ from: iso, to: iso, fromTime: "", toTime: "" });
    expect(screen.queryByText("Tətbiq et")).toBeNull();
  });
  it("starts from the current range and clears it", () => {
    const onChange = vi.fn();
    render(<DateRangePicker value={{ from: "2026-11-01", fromTime: "08:00", to: "2026-11-06", toTime: "" }} onChange={onChange} />);
    fireEvent.click(screen.getByText("01.11.2026 08:00 - 06.11.2026"));
    expect((screen.getByLabelText("Başlanğıc tarix") as HTMLInputElement).value).toBeTruthy();
    fireEvent.click(screen.getByText("Təmizlə"));
    expect(onChange).toHaveBeenCalledWith(EMPTY_RANGE);
  });
  it("drops the times when the picker is for days only", () => {
    const onChange = vi.fn();
    render(<DateRangePicker withTime={false} value={{ from: "2026-11-01", fromTime: "08:00", to: "2026-11-06", toTime: "20:00" }} onChange={onChange} />);
    fireEvent.click(screen.getByText("01.11.2026 08:00 - 06.11.2026 20:00"));
    expect(screen.queryByLabelText("Başlanğıc saat")).toBeNull();
    fireEvent.click(screen.getByText("Tətbiq et"));
    expect(onChange).toHaveBeenCalledWith({ from: "2026-11-01", fromTime: "", to: "2026-11-06", toTime: "" });
  });
  it("uses a custom trigger when given", () => {
    render(<DateRangePicker value={EMPTY_RANGE} onChange={vi.fn()} trigger={<button>Dövr</button>} />);
    expect(screen.getByText("Dövr")).toBeTruthy();
    expect(screen.queryByText("Bütün tarixlər")).toBeNull();
  });
});
