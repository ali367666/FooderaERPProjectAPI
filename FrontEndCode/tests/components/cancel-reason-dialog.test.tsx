// @vitest-environment jsdom
import { afterEach, describe, expect, it } from "vitest";
import { act, cleanup, fireEvent, render, screen } from "@testing-library/react";
import { CANCEL_REASONS, useCancelReason } from "@/components/cancel-reason-dialog";
import type { CancelReason } from "@/lib/services/order-service";

afterEach(cleanup);

let ask: (title: string) => Promise<CancelReason | null>;
function Harness() {
  const [dialog, askReason] = useCancelReason();
  ask = askReason;
  return <>{dialog}</>;
}

const open = (title = "Sifarişi ləğv et") => {
  let result: Promise<CancelReason | null>;
  act(() => {
    result = ask(title);
  });
  return result!;
};
const submit = () => screen.getByText("Ləğv et", { selector: "button" }) as HTMLButtonElement;

describe("useCancelReason", () => {
  it("shows nothing until asked, then the title and every preset reason", async () => {
    render(<Harness />);
    expect(screen.queryByText("Sifarişi ləğv et")).toBeNull();
    open();
    expect(await screen.findByText("Sifarişi ləğv et")).toBeTruthy();
    for (const r of CANCEL_REASONS) expect(screen.getByText(r)).toBeTruthy();
  });
  it("cannot be confirmed before a reason is picked", async () => {
    render(<Harness />);
    open();
    await screen.findByText("Sifarişi ləğv et");
    expect(submit().disabled).toBe(true);
  });
  it("resolves with the picked reason and the trimmed note", async () => {
    render(<Harness />);
    const answer = open();
    await screen.findByText("Sifarişi ləğv et");
    fireEvent.click(screen.getByText("Gecikmə"));
    fireEvent.change(screen.getByLabelText("Qeyd (istəyə görə)"), { target: { value: "  yarım saat  " } });
    fireEvent.click(submit());
    expect(await answer).toEqual({ reason: "Gecikmə", note: "yarım saat" });
  });
  it("leaves an empty note out", async () => {
    render(<Harness />);
    const answer = open();
    await screen.findByText("Sifarişi ləğv et");
    fireEvent.click(screen.getByText("Səhv vuruldu"));
    fireEvent.click(submit());
    expect(await answer).toEqual({ reason: "Səhv vuruldu", note: undefined });
  });
  it("demands a written note for the reason 'Digər'", async () => {
    render(<Harness />);
    const answer = open();
    await screen.findByText("Sifarişi ləğv et");
    fireEvent.click(screen.getByText("Digər"));
    expect(submit().disabled).toBe(true);
    fireEvent.change(screen.getByLabelText("Qeyd (istəyə görə)"), { target: { value: "   " } });
    expect(submit().disabled).toBe(true);
    fireEvent.change(screen.getByLabelText("Qeyd (istəyə görə)"), { target: { value: "başqa səbəb" } });
    expect(submit().disabled).toBe(false);
    fireEvent.click(submit());
    expect(await answer).toEqual({ reason: "Digər", note: "başqa səbəb" });
  });
  it("resolves with null when the user backs out", async () => {
    render(<Harness />);
    const answer = open();
    await screen.findByText("Sifarişi ləğv et");
    fireEvent.click(screen.getByText("İmtina"));
    expect(await answer).toBeNull();
  });
  it("answers an earlier question with null when a new one is asked, and starts the form clean", async () => {
    render(<Harness />);
    const first = open("Birinci");
    await screen.findByText("Birinci");
    fireEvent.click(screen.getByText("Gecikmə"));
    const second = open("İkinci");
    expect(await first).toBeNull();
    await screen.findByText("İkinci");
    expect(submit().disabled).toBe(true);
    fireEvent.click(screen.getByText("İmtina"));
    expect(await second).toBeNull();
  });
});
