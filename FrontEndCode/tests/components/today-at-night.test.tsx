// @vitest-environment jsdom
import { afterAll, afterEach, beforeAll, describe, expect, it, vi } from "vitest";
import { cleanup, render } from "@testing-library/react";
import { BanquetReservationDialog } from "@/components/reservations/banquet-reservation-dialog";

// 02:30 on 9 December in Baku is still 8 December in UTC.
const NIGHT = new Date("2026-12-08T22:30:00Z");
const before = process.env.TZ;

beforeAll(() => {
  process.env.TZ = "Asia/Baku";
});
afterAll(() => {
  process.env.TZ = before;
});
afterEach(() => {
  cleanup();
  vi.useRealTimers();
});

describe("today after midnight", () => {
  it("a new banquet booking starts on today's date, not yesterday's", () => {
    vi.useFakeTimers();
    vi.setSystemTime(NIGHT);
    expect(new Date().getDate()).toBe(9);

    render(<BanquetReservationDialog open onClose={() => {}} onCreated={() => {}} restaurants={[]} defaultDate="" />);

    const date = document.querySelector<HTMLInputElement>('input[type="date"]');
    expect(date?.value).toBe("2026-12-09");
  });
});
