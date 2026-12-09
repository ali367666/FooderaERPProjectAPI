// @vitest-environment jsdom
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { act, cleanup, fireEvent, render, screen } from "@testing-library/react";

import { AppDialogHost } from "@/components/app-dialog-host";
import { alertDialog, confirmDialog, promptDialog, registerAppDialogPresenter, type AppDialogRequest } from "@/lib/app-dialog";

afterEach(() => {
  cleanup();
  vi.restoreAllMocks();
});

describe("without a host the browser's own dialogs are used", () => {
  it("alert, confirm and prompt fall back to window", async () => {
    const alert = vi.spyOn(window, "alert").mockImplementation(() => {});
    const confirm = vi.spyOn(window, "confirm").mockReturnValue(true);
    const prompt = vi.spyOn(window, "prompt").mockReturnValue("12");

    await alertDialog("Salam");
    expect(await confirmDialog("Əminsiniz?")).toBe(true);
    expect(await promptDialog("Say", "5")).toBe("12");

    expect(alert).toHaveBeenCalledWith("Salam");
    expect(confirm).toHaveBeenCalledWith("Əminsiniz?");
    expect(prompt).toHaveBeenCalledWith("Say", "5");
  });
});

describe("what the host is asked to show", () => {
  let shown: AppDialogRequest[];
  let unregister: () => void;
  beforeEach(() => {
    shown = [];
    unregister = registerAppDialogPresenter((r) => shown.push(r));
  });
  afterEach(() => unregister());

  it("a message that talks about deleting is a danger confirmation with a Sil button", () => {
    void confirmDialog("«Çay» silinsin?");
    expect(shown[0]).toMatchObject({ kind: "confirm", tone: "danger", confirmLabel: "Sil" });
  });

  it("cancelling is also danger but keeps the general label, and other messages are a warning", () => {
    void confirmDialog("Sifariş ləğv edilsin?");
    void confirmDialog("Davam edək?");
    expect(shown[0]).toMatchObject({ tone: "danger", confirmLabel: "Təsdiqlə" });
    expect(shown[1]).toMatchObject({ tone: "warning", confirmLabel: "Təsdiqlə" });
  });

  it("the caller's own tone and label win", () => {
    void confirmDialog("Sil?", { tone: "info", confirmLabel: "Bəli" });
    expect(shown[0]).toMatchObject({ tone: "info", confirmLabel: "Bəli" });
  });

  it("each request gets its own id and a prompt is an info dialog with its default value", () => {
    void alertDialog("a");
    void promptDialog("b", "7");
    expect(shown[0].id).not.toBe(shown[1].id);
    expect(shown[1]).toMatchObject({ kind: "prompt", tone: "info", defaultValue: "7" });
  });

  it("a newer host replaces the older one and the old one cannot unregister the new", () => {
    const second: AppDialogRequest[] = [];
    const off = registerAppDialogPresenter((r) => second.push(r));
    void alertDialog("x");
    unregister();                                           // the first host going away must not remove the second
    void alertDialog("y");
    expect(second).toHaveLength(2);
    off();
  });
});

describe("the dialog on screen", () => {
  const show = async () => act(async () => { render(<AppDialogHost />); });
  const press = async (name: string) => act(async () => { fireEvent.click(screen.getByRole("button", { name })); });

  it("an alert has one button and resolves when it is pressed", async () => {
    await show();
    let done = false;
    act(() => { void alertDialog("Yadda saxlandı").then(() => { done = true; }); });

    expect(await screen.findByText("Yadda saxlandı")).toBeTruthy();
    expect(screen.queryByRole("button", { name: "Bağla" })).toBeNull();
    await press("Anladım");

    expect(done).toBe(true);
    expect(screen.queryByText("Yadda saxlandı")).toBeNull();
  });

  it("a confirmation resolves true on confirm and false on cancel", async () => {
    await show();
    let answer: boolean | undefined;

    act(() => { void confirmDialog("Davam edək?").then((v) => { answer = v; }); });
    await screen.findByText("Davam edək?");
    await press("Təsdiqlə");
    expect(answer).toBe(true);

    act(() => { void confirmDialog("Yenə davam edək?").then((v) => { answer = v; }); });
    await screen.findByText("Yenə davam edək?");
    await press("Ləğv et");
    expect(answer).toBe(false);
  });

  it("Escape cancels", async () => {
    await show();
    let answer: boolean | undefined;
    act(() => { void confirmDialog("Davam edək?").then((v) => { answer = v; }); });
    await screen.findByText("Davam edək?");

    await act(async () => { fireEvent.keyDown(screen.getByRole("alertdialog"), { key: "Escape" }); });

    expect(answer).toBe(false);
  });

  it("a prompt starts with its default and returns what was typed, or null when cancelled", async () => {
    await show();
    let answer: string | null | undefined;

    act(() => { void promptDialog("Say", "5").then((v) => { answer = v; }); });
    const input = (await screen.findByRole("textbox")) as HTMLInputElement;
    expect(input.value).toBe("5");
    await act(async () => { fireEvent.change(input, { target: { value: "12" } }); });
    await press("Təsdiqlə");
    expect(answer).toBe("12");

    act(() => { void promptDialog("Say", "5").then((v) => { answer = v; }); });
    await screen.findByRole("textbox");
    await press("Ləğv et");
    expect(answer).toBeNull();
  });

  it("dialogs shown together wait in a queue, one after the other", async () => {
    await show();
    const order: string[] = [];
    act(() => {
      void alertDialog("Birinci").then(() => order.push("1"));
      void alertDialog("İkinci").then(() => order.push("2"));
    });

    await screen.findByText("Birinci");
    expect(screen.queryByText("İkinci")).toBeNull();
    await press("Anladım");
    await screen.findByText("İkinci");
    await press("Anladım");

    expect(order).toEqual(["1", "2"]);
  });

  it("the names between quotes are highlighted", async () => {
    await show();
    act(() => { void alertDialog("«Çay» silindi"); });

    const name = await screen.findByText("«Çay»");
    expect(name.className).toContain("font-semibold");
  });
});
