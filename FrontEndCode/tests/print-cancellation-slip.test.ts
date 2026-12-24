import { beforeEach, expect, it, vi } from "vitest";

const { toast, post } = vi.hoisted(() => ({ toast: { error: vi.fn() }, post: vi.fn() }));
vi.mock("sonner", () => ({ toast }));
vi.mock("@/lib/api", () => ({ api: { post } }));

import { printCancellationSlip } from "@/lib/print-cancellation-slip";

beforeEach(() => vi.clearAllMocks());

it("is silent when every printer got the slip", async () => {
  post.mockResolvedValue({ data: { count: 1, notReached: [] } });
  await printCancellationSlip(7);
  expect(post).toHaveBeenCalledWith("/Orders/7/print-cancellations");
  expect(toast.error).not.toHaveBeenCalled();
});

it("names the kitchen printer that did not get it, and can send it again", async () => {
  post.mockResolvedValue({ data: { count: 1, notReached: ["Mətbəx"] } });
  await printCancellationSlip(7);
  const [text, options] = toast.error.mock.lastCall!;
  expect(text).toContain("Ləğv çeki çıxmadı: Mətbəx.");
  options.action.onClick();
  expect(post).toHaveBeenCalledTimes(2);
});
