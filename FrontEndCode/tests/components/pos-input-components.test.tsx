// @vitest-environment jsdom
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { act, cleanup, fireEvent, render, screen } from "@testing-library/react";
import { Printer } from "lucide-react";

let pathname = "/dashboard";
let restaurantState = { restaurants: [] as { id: number; name: string }[], restaurantsLoading: false, selectedRestaurantId: null as number | null, setSelectedRestaurantId: vi.fn() };
vi.mock("next/navigation", () => ({ usePathname: () => pathname }));
vi.mock("@/contexts/selected-restaurant-context", () => ({ useOptionalSelectedRestaurant: () => restaurantState, useSelectedRestaurant: () => restaurantState }));

import { AmountCalculator, AmountKeypad, applyAmountKey, cashStatus, quickCashAmounts } from "@/components/pos/amount-keypad";
import { VirtualKeyboard } from "@/components/pos/virtual-keyboard";
import { DashboardBranchToolbar } from "@/components/dashboard-branch-toolbar";
import { DocumentActionToolbar } from "@/components/documents/document-action-toolbar";
import { PageFindHighlighter } from "@/components/page-find-highlighter";
import StoreTranslator from "@/components/store/store-translator";

beforeEach(() => {
  pathname = "/dashboard";
  restaurantState = { restaurants: [], restaurantsLoading: false, selectedRestaurantId: null, setSelectedRestaurantId: vi.fn() };
});
afterEach(() => {
  cleanup();
  vi.useRealTimers();
  document.body.innerHTML = "";
  window.history.replaceState({}, "", "/");
});

describe("applyAmountKey", () => {
  it("appends digits", () => {
    expect(applyAmountKey("12", "3", false)).toBe("123");
    expect(applyAmountKey("", "5", false)).toBe("5");
  });
  it("replaces a filled-in value with the first digit typed", () => {
    expect(applyAmountKey("45.50", "7", true)).toBe("7");
  });
  it("never writes a leading zero before another digit", () => {
    expect(applyAmountKey("0", "5", false)).toBe("5");
    expect(applyAmountKey("", "0", false)).toBe("0");
  });
  it("allows 7 manat digits and 2 qəpik digits at most", () => {
    expect(applyAmountKey("1234567", "8", false)).toBe("1234567");
    expect(applyAmountKey("12.34", "5", false)).toBe("12.34");
    expect(applyAmountKey("12.3", "5", false)).toBe("12.35");
  });
  it("writes a decimal point once and starts from zero when there is nothing", () => {
    expect(applyAmountKey("", ".", false)).toBe("0.");
    expect(applyAmountKey("5", ".", false)).toBe("5.");
    expect(applyAmountKey("5.5", ".", false)).toBe("5.5");
    expect(applyAmountKey("45.50", ".", true)).toBe("0.");
  });
  it("takes both digits of the 00 key, stopping at the limit", () => {
    expect(applyAmountKey("5", "00", false)).toBe("500");
    expect(applyAmountKey("5.1", "00", false)).toBe("5.10");
    expect(applyAmountKey("123456", "00", false)).toBe("1234560");
  });
  it("clears with C, deletes one character, and clears a filled-in value on delete", () => {
    expect(applyAmountKey("12.5", "C", false)).toBe("");
    expect(applyAmountKey("12.5", "⌫", false)).toBe("12.");
    expect(applyAmountKey("", "⌫", false)).toBe("");
    expect(applyAmountKey("45.50", "⌫", true)).toBe("");
  });
  it("ignores a key that is no digit", () => {
    expect(applyAmountKey("5", "x", false)).toBe("5");
  });
});

describe("cash helpers", () => {
  it("shows the change when enough was handed over, and what is missing otherwise", () => {
    expect(cashStatus(20, 12.5)).toEqual({ tone: "ok", label: "Qaytarılan", amount: 7.5 });
    expect(cashStatus(12.5, 12.5)).toEqual({ tone: "ok", label: "Qaytarılan", amount: 0 });
    expect(cashStatus(5, 12.5)).toEqual({ tone: "short", label: "Çatmır", amount: 7.5 });
  });
  it("rounds away floating point noise", () => {
    expect(cashStatus(0.3, 0.1).amount).toBe(0.2);
    expect(cashStatus(10, 9.9).amount).toBe(0.1);
  });
  it("offers the next round notes above the bill", () => {
    expect(quickCashAmounts(12.5)).toEqual([13, 15, 20, 50]);
    expect(quickCashAmounts(47)).toEqual([50, 60, 100, 200]);
  });
  it("offers nothing for a bill that is nothing, and nothing equal to the bill", () => {
    expect(quickCashAmounts(0)).toEqual([]);
    expect(quickCashAmounts(-3)).toEqual([]);
    expect(quickCashAmounts(20)).not.toContain(20);
  });
  it("honours the number of suggestions", () => {
    expect(quickCashAmounts(12.5, 2)).toEqual([13, 15]);
  });
});

describe("AmountKeypad", () => {
  it("types digits and the point through the buttons", () => {
    const onChange = vi.fn();
    render(<AmountKeypad value="1" fresh={false} onChange={onChange} />);
    fireEvent.click(screen.getByRole("button", { name: "7" }));
    expect(onChange).toHaveBeenLastCalledWith("17");
    fireEvent.click(screen.getByRole("button", { name: "0" }));
    expect(onChange).toHaveBeenLastCalledWith("10");
    fireEvent.click(screen.getByRole("button", { name: "Qəpik (onluq nöqtə)" }));
    expect(onChange).toHaveBeenLastCalledWith("1.");
    fireEvent.click(screen.getByRole("button", { name: "Sil" }));
    expect(onChange).toHaveBeenLastCalledWith("");
    fireEvent.click(screen.getByRole("button", { name: "Təmizlə" }));
    expect(onChange).toHaveBeenLastCalledWith("");
  });
  it("is dead while disabled", () => {
    const onChange = vi.fn();
    render(<AmountKeypad value="" fresh={false} onChange={onChange} disabled />);
    fireEvent.click(screen.getByRole("button", { name: "5" }));
    expect(onChange).not.toHaveBeenCalled();
  });
});

describe("AmountCalculator", () => {
  const setup = (props: Partial<React.ComponentProps<typeof AmountCalculator>> = {}) => {
    const onChange = vi.fn();
    const onEnter = vi.fn();
    const view = render(<AmountCalculator due={12.5} value="" fresh={false} onChange={onChange} onEnter={onEnter} {...props} />);
    return { onChange, onEnter, ...view };
  };

  it("shows what is due and a zero before anything is typed", () => {
    setup();
    expect(screen.getByText("12.50 ₼")).toBeTruthy();
    expect(screen.getByText("0.00", { exact: false })).toBeTruthy();
  });
  it("'Tam' fills in the exact bill as a fresh value", () => {
    const { onChange } = setup();
    fireEvent.click(screen.getByText("Tam"));
    expect(onChange).toHaveBeenCalledWith("12.50", true);
  });
  it("'Tam' is off when nothing is due", () => {
    setup({ due: 0 });
    expect((screen.getByText("Tam") as HTMLButtonElement).disabled).toBe(true);
  });
  it("shows the quick notes only when asked, and fills one in as a fresh value", () => {
    const { onChange, unmount } = setup();
    expect(screen.queryByText("15 ₼")).toBeNull();
    unmount();
    const second = setup({ quickNotes: true });
    fireEvent.click(screen.getByText("15 ₼"));
    expect(second.onChange).toHaveBeenCalledWith("15.00", true);
    expect(onChange).not.toHaveBeenCalled();
  });
  it("shows the status strip with its tone", () => {
    setup({ status: { tone: "short", label: "Çatmır", amount: 2.5 } });
    expect(screen.getByText("Çatmır").parentElement?.className).toContain("bg-destructive");
    expect(screen.getByText("2.50 ₼")).toBeTruthy();
  });
  it("takes keys from a physical keyboard: digits, comma as point, backspace, delete", () => {
    const { onChange, container } = setup({ value: "12" });
    const panel = container.firstElementChild as HTMLElement;
    fireEvent.keyDown(panel, { key: "5" });
    expect(onChange).toHaveBeenLastCalledWith("125", false);
    fireEvent.keyDown(panel, { key: "," });
    expect(onChange).toHaveBeenLastCalledWith("12.", false);
    fireEvent.keyDown(panel, { key: "Backspace" });
    expect(onChange).toHaveBeenLastCalledWith("1", false);
    fireEvent.keyDown(panel, { key: "Delete" });
    expect(onChange).toHaveBeenLastCalledWith("", false);
  });
  it("calls onEnter on Enter and ignores other keys", () => {
    const { onChange, onEnter, container } = setup();
    const panel = container.firstElementChild as HTMLElement;
    fireEvent.keyDown(panel, { key: "Enter" });
    expect(onEnter).toHaveBeenCalledTimes(1);
    fireEvent.keyDown(panel, { key: "a" });
    expect(onChange).not.toHaveBeenCalled();
  });
  it("does nothing from the keyboard while disabled", () => {
    const { onChange, onEnter, container } = setup({ disabled: true });
    const panel = container.firstElementChild as HTMLElement;
    fireEvent.keyDown(panel, { key: "5" });
    fireEvent.keyDown(panel, { key: "Enter" });
    expect(onChange).not.toHaveBeenCalled();
    expect(onEnter).not.toHaveBeenCalled();
  });
  it("takes the keyboard focus when shown, unless told not to", () => {
    const { container, unmount } = setup();
    expect(document.activeElement).toBe(container.firstElementChild);
    unmount();
    setup({ autoFocus: false });
    expect(document.activeElement).toBe(document.body);
  });
});

describe("VirtualKeyboard", () => {
  const setup = (props: Partial<React.ComponentProps<typeof VirtualKeyboard>> = {}) => {
    const handlers = { onChange: vi.fn(), onClose: vi.fn() };
    render(<VirtualKeyboard value="Ali" {...handlers} {...props} />);
    return handlers;
  };

  it("appends the pressed letter, with the Azerbaijani letters present", () => {
    const { onChange } = setup();
    fireEvent.click(screen.getByText("Ə"));
    expect(onChange).toHaveBeenLastCalledWith("Aliə");
    for (const letter of ["Ü", "Ö", "Ğ", "İ".replace("İ", "I"), "Ç", "Ş"]) expect(screen.getAllByText(letter).length).toBeGreaterThan(0);
  });
  it("deletes the last letter, adds a space and clears", () => {
    const { onChange } = setup();
    fireEvent.click(screen.getByLabelText("Sil"));
    expect(onChange).toHaveBeenLastCalledWith("Al");
    fireEvent.click(screen.getByLabelText("Boşluq"));
    expect(onChange).toHaveBeenLastCalledWith("Ali ");
    fireEvent.click(screen.getByText("Təmizlə"));
    expect(onChange).toHaveBeenLastCalledWith("");
  });
  it("closes, and shows Enter only when it has a handler", () => {
    const onEnter = vi.fn();
    const { onClose } = setup();
    expect(screen.queryByLabelText("Enter")).toBeNull();
    fireEvent.click(screen.getByText("Bağla"));
    expect(onClose).toHaveBeenCalled();
    cleanup();
    setup({ onEnter });
    fireEvent.click(screen.getByLabelText("Enter"));
    expect(onEnter).toHaveBeenCalledTimes(1);
  });
  it("never takes the focus off the input it types into", () => {
    setup();
    const notPrevented = fireEvent.mouseDown(screen.getByText("Bağla"));
    expect(notPrevented).toBe(false);
  });
});

describe("DocumentActionToolbar", () => {
  const actions = (over: Record<string, unknown> = {}) => [
    { id: "print", label: "Çap", icon: Printer, enabled: true, onClick: vi.fn(), ...over },
    { id: "cancel", label: "Ləğv", icon: Printer, enabled: false, disabledReason: "Artıq bağlanıb", onClick: vi.fn() },
  ];

  it("asks for a selected row and keeps every button off without one", () => {
    render(<DocumentActionToolbar hasSelection={false} actions={actions()} />);
    expect(screen.getAllByText("Əməliyyatları aktivləşdirmək üçün sətir seçin").length).toBeGreaterThan(0);
    expect((screen.getByText("Çap").closest("button") as HTMLButtonElement).disabled).toBe(true);
  });
  it("enables the actions that are allowed for the selected row and explains the others", () => {
    const list = actions();
    render(<DocumentActionToolbar hasSelection selectedSummary="SR-5" actions={list} />);
    expect(screen.getByText("SR-5")).toBeTruthy();
    const print = screen.getByText("Çap").closest("button") as HTMLButtonElement;
    const cancel = screen.getByText("Ləğv").closest("button") as HTMLButtonElement;
    expect(print.disabled).toBe(false);
    expect(cancel.disabled).toBe(true);
    expect(cancel.title).toBe("Artıq bağlanıb");
    fireEvent.click(print);
    expect(list[0].onClick).toHaveBeenCalledTimes(1);
  });
  it("shows a general reason when none was given, and a count when there is no summary", () => {
    render(<DocumentActionToolbar hasSelection actions={actions().map((a) => ({ ...a, enabled: false, disabledReason: undefined }))} />);
    expect(screen.getByText("1 row selected")).toBeTruthy();
    expect((screen.getByText("Çap").closest("button") as HTMLButtonElement).title).toBe("Bu əməliyyat cari status üçün mümkün deyil.");
  });
});

describe("DashboardBranchToolbar", () => {
  const branches = [{ id: 1, name: "Nərimanov" }, { id: 2, name: "Yasamal" }];

  it("shows the branch chip only for two or more branches", () => {
    restaurantState.restaurants = [branches[0]];
    const { container, unmount } = render(<DashboardBranchToolbar />);
    expect(container.textContent).toBe("");
    unmount();
    restaurantState.restaurants = branches;
    render(<DashboardBranchToolbar />);
    expect(screen.getByText("Bütün filiallar")).toBeTruthy();
  });
  it("is hidden while loading and on the branches page itself", () => {
    restaurantState.restaurants = branches;
    restaurantState.restaurantsLoading = true;
    const { container, unmount } = render(<DashboardBranchToolbar />);
    expect(container.textContent).toBe("");
    unmount();
    restaurantState.restaurantsLoading = false;
    pathname = "/dashboard/restaurants";
    const second = render(<DashboardBranchToolbar />);
    expect(second.container.textContent).toBe("");
  });
  it("shows the selected branch", () => {
    restaurantState.restaurants = branches;
    restaurantState.selectedRestaurantId = 2;
    render(<DashboardBranchToolbar />);
    expect(screen.getByText("Yasamal")).toBeTruthy();
  });
});

describe("StoreTranslator", () => {
  it("swaps known texts and attributes for English and puts them back", () => {
    document.body.innerHTML = `<main><p id="a">Adi kassa</p><p id="b">Naməlum mətn</p><button id="c" title="Adi kassa">x</button><input id="d" value="Adi kassa"></main>`;
    const { unmount } = render(<StoreTranslator lang="en" />);
    expect(document.getElementById("a")!.textContent).toBe("Ordinary register");
    expect(document.getElementById("b")!.textContent).toBe("Naməlum mətn");
    expect(document.getElementById("c")!.getAttribute("title")).toBe("Ordinary register");
    unmount();
    expect(document.getElementById("a")!.textContent).toBe("Adi kassa");
    expect(document.getElementById("c")!.getAttribute("title")).toBe("Adi kassa");
  });
  it("keeps the spaces around a translated text", () => {
    document.body.innerHTML = `<main><p id="a">  Adi kassa </p></main>`;
    render(<StoreTranslator lang="en" />);
    expect(document.getElementById("a")!.textContent).toBe("  Ordinary register ");
  });
  it("leaves scripts and code alone", () => {
    document.body.innerHTML = `<main><code id="a">Adi kassa</code><textarea id="b">Adi kassa</textarea></main>`;
    render(<StoreTranslator lang="en" />);
    expect(document.getElementById("a")!.textContent).toBe("Adi kassa");
    expect((document.getElementById("b") as HTMLTextAreaElement).value).toBe("Adi kassa");
  });
  it("translates what is added to the page later", async () => {
    document.body.innerHTML = `<main id="m"></main>`;
    render(<StoreTranslator lang="en" />);
    const p = document.createElement("p");
    p.textContent = "Adi kassa";
    document.getElementById("m")!.appendChild(p);
    await act(async () => {
      await Promise.resolve();
    });
    await vi.waitFor(() => expect(p.textContent).toBe("Ordinary register"));
  });
  it("does nothing for Azerbaijani", () => {
    document.body.innerHTML = `<main><p id="a">Adi kassa</p></main>`;
    render(<StoreTranslator lang="az" />);
    expect(document.getElementById("a")!.textContent).toBe("Adi kassa");
  });
});

describe("PageFindHighlighter", () => {
  const prepare = (search: string) => {
    window.history.replaceState({}, "", `/dashboard/settings${search}`);
    document.body.innerHTML = `<main><p id="a">Vergi dərəcəsi</p><p id="b">Çek şablonu</p></main>`;
    // jsdom has no layout: every element would count as hidden, and nothing scrolls
    for (const el of document.querySelectorAll<HTMLElement>("p")) {
      Object.defineProperty(el, "offsetParent", { get: () => document.body, configurable: true });
      el.scrollIntoView = vi.fn();
    }
    vi.useFakeTimers();
  };

  it("scrolls to the first place with every searched word, ignoring case and Azerbaijani letters, and flashes it", () => {
    prepare("?find=CEK%20sablonu");
    render(<PageFindHighlighter />);
    act(() => void vi.advanceTimersByTime(400));
    const target = document.getElementById("b")!;
    expect(target.scrollIntoView).toHaveBeenCalled();
    expect(target.classList.contains("find-flash")).toBe(true);
    expect(document.getElementById("a")!.classList.contains("find-flash")).toBe(false);
    act(() => void vi.advanceTimersByTime(3600));
    expect(target.classList.contains("find-flash")).toBe(false);
  });
  it("does nothing without a ?find word", () => {
    prepare("");
    render(<PageFindHighlighter />);
    act(() => void vi.advanceTimersByTime(1000));
    expect(document.querySelector(".find-flash")).toBeNull();
  });
  it("keeps looking while the page loads its data", () => {
    prepare("?find=gecikmə");
    render(<PageFindHighlighter />);
    act(() => void vi.advanceTimersByTime(400));
    expect(document.querySelector(".find-flash")).toBeNull();
    const late = document.createElement("p");
    late.textContent = "Gecikmə cəriməsi";
    Object.defineProperty(late, "offsetParent", { get: () => document.body });
    late.scrollIntoView = vi.fn();
    document.querySelector("main")!.appendChild(late);
    act(() => void vi.advanceTimersByTime(700));
    expect(late.classList.contains("find-flash")).toBe(true);
  });
  it("skips hidden elements", () => {
    prepare("?find=sablonu");
    Object.defineProperty(document.getElementById("b")!, "offsetParent", { get: () => null, configurable: true });
    render(<PageFindHighlighter />);
    act(() => void vi.advanceTimersByTime(400));
    expect(document.querySelector(".find-flash")).toBeNull();
  });
});
