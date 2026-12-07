// @vitest-environment jsdom
import { afterEach, describe, expect, it, vi } from "vitest";
import { act, cleanup, fireEvent, render, screen } from "@testing-library/react";

const { toast } = vi.hoisted(() => ({ toast: { success: vi.fn(), error: vi.fn() } }));
vi.mock("sonner", () => ({ toast }));
vi.mock("@/lib/services/discount-service", async (original) => ({
  ...(await original<object>()),
  getDiscounts: vi.fn(async () => []),
  getDiscountCards: vi.fn(async () => null),
  createDiscount: vi.fn(),
  updateDiscount: vi.fn(),
  deleteDiscount: vi.fn(),
}));

import { DiscountsPage } from "@/components/discounts/discounts-page";
import { createDiscount } from "@/lib/services/discount-service";

const field = (label: RegExp) =>
  screen.getByText(label, { selector: "label" }).parentElement!.querySelector("input") as HTMLInputElement;
const type = async (input: HTMLInputElement, value: string) => act(async () => { fireEvent.change(input, { target: { value } }); });
const press = async (name: RegExp | string) => act(async () => { fireEvent.click(screen.getByRole("button", { name })); });
const openNew = async () => {
  await act(async () => { render(<DiscountsPage />); });
  await press(/Yeni endirim/);
  await type(field(/Kupon kodu/), "YAY");
  await type(field(/^Ad/), "Yay");
};
const value = () => screen.getByText("Dəyər", { exact: false, selector: "label" }).parentElement!.querySelector("input")!;

afterEach(() => {
  cleanup();
  vi.clearAllMocks();
});

describe("discounts", () => {
  it("reads a comma as the decimal mark", async () => {
    await openNew();
    await type(value(), "1,5");
    await press("Yarat");
    expect(createDiscount).toHaveBeenCalledWith(expect.objectContaining({ value: 1.5 }));
  });
  it("does not save a value that is only a dot", async () => {
    await openNew();
    await type(value(), ".");
    await press("Yarat");
    expect(createDiscount).not.toHaveBeenCalled();
  });
});
