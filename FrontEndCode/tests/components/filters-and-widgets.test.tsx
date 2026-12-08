// @vitest-environment jsdom
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { act, cleanup, fireEvent, render, renderHook, screen, waitFor } from "@testing-library/react";

const push = vi.fn();
const setSelectedCompanyId = vi.fn();
let companyState: { companies: { id: number; name: string }[]; selectedCompanyId: number | null } = { companies: [], selectedCompanyId: null };
const toastInfo = vi.fn();
const toastError = vi.fn();
vi.mock("next/navigation", () => ({ useRouter: () => ({ push }) }));
vi.mock("@/contexts/selected-company-context", () => ({ useSelectedCompany: () => ({ ...companyState, setSelectedCompanyId }) }));
vi.mock("sonner", () => ({ toast: { info: (m: string) => toastInfo(m), error: (m: string) => toastError(m) } }));
vi.mock("@/lib/services/company-settings-service", () => ({ getCompanySettingsBranding: vi.fn() }));

import { AdvancedTableFilters, createInitialFilterState, matchesDateTimeRange, type TableFilterDef } from "@/components/advanced-table-filters";
import { DateTimeRangeBar, useDateTimeRange } from "@/components/date-time-range";
import { NotificationsWidget } from "@/components/notifications-widget";
import { PendingActionsWidget } from "@/components/pending-actions-widget";
import { SidebarModeSwitch } from "@/components/sidebar-mode-switch";
import { getCompanySettingsBranding } from "@/lib/services/company-settings-service";
import type { Notification, PendingAction } from "@/lib/mock-data";

beforeEach(() => {
  localStorage.clear();
  for (const fn of [push, setSelectedCompanyId, toastInfo, toastError]) fn.mockReset();
  vi.mocked(getCompanySettingsBranding).mockReset();
  companyState = { companies: [], selectedCompanyId: null };
});
afterEach(cleanup);

/** A local-time moment, as the filter reads days and hours in local time. */
const at = (y: number, mo: number, d: number, h = 0, mi = 0) => new Date(y, mo - 1, d, h, mi).getTime();
const getter = (values: Record<string, string>) => (key: string) => values[key] ?? "";

describe("matchesDateTimeRange", () => {
  it("lets everything through when nothing is set, even a missing moment", () => {
    expect(matchesDateTimeRange(0, getter({}), "r")).toBe(true);
    expect(matchesDateTimeRange(at(2026, 1, 5), getter({}), "r")).toBe(true);
  });
  it("rejects a missing moment as soon as something is set", () => {
    expect(matchesDateTimeRange(0, getter({ "r:from": "2026-01-01" }), "r")).toBe(false);
  });
  it("keeps the days inclusive", () => {
    const get = getter({ "r:from": "2026-01-02", "r:to": "2026-01-04" });
    expect(matchesDateTimeRange(at(2026, 1, 1, 23, 59), get, "r")).toBe(false);
    expect(matchesDateTimeRange(at(2026, 1, 2, 0, 0), get, "r")).toBe(true);
    expect(matchesDateTimeRange(at(2026, 1, 4, 23, 59), get, "r")).toBe(true);
    expect(matchesDateTimeRange(at(2026, 1, 5, 0, 0), get, "r")).toBe(false);
  });
  it("applies the start time to the first day only and the end time to the last day only", () => {
    const get = getter({ "r:from": "2026-01-02", "r:to": "2026-01-04", "r:fromTime": "10:00", "r:toTime": "18:00" });
    expect(matchesDateTimeRange(at(2026, 1, 2, 9, 59), get, "r")).toBe(false);
    expect(matchesDateTimeRange(at(2026, 1, 2, 10, 0), get, "r")).toBe(true);
    expect(matchesDateTimeRange(at(2026, 1, 3, 3, 0), get, "r")).toBe(true);
    expect(matchesDateTimeRange(at(2026, 1, 4, 18, 0), get, "r")).toBe(true);
    expect(matchesDateTimeRange(at(2026, 1, 4, 18, 1), get, "r")).toBe(false);
  });
  it("treats one day alone as that day, with both times applying to it", () => {
    const get = getter({ "r:from": "2026-01-02", "r:fromTime": "10:00", "r:toTime": "12:00" });
    expect(matchesDateTimeRange(at(2026, 1, 2, 11, 0), get, "r")).toBe(true);
    expect(matchesDateTimeRange(at(2026, 1, 2, 12, 1), get, "r")).toBe(false);
    expect(matchesDateTimeRange(at(2026, 1, 2, 9, 0), get, "r")).toBe(false);
  });
  it("applies the time of day to every day when no day is chosen", () => {
    const get = getter({ "r:fromTime": "10:00", "r:toTime": "12:00" });
    expect(matchesDateTimeRange(at(2026, 3, 9, 11, 0), get, "r")).toBe(true);
    expect(matchesDateTimeRange(at(2026, 7, 1, 9, 0), get, "r")).toBe(false);
    expect(matchesDateTimeRange(at(2026, 7, 1, 13, 0), get, "r")).toBe(false);
  });
});

describe("createInitialFilterState", () => {
  const def = (id: string, ui: TableFilterDef<unknown>["ui"]): TableFilterDef<unknown> => ({ id, label: id, ui, match: () => true });
  it("gives each kind of filter its own empty keys", () => {
    expect(createInitialFilterState([def("a", "text"), def("b", "numberRange"), def("c", "dateRange"), def("d", "status"), def("e", "occupancy"), def("f", "select")])).toEqual({
      a: "", "b:min": "", "b:max": "", "c:from": "", "c:to": "", "c:fromTime": "", "c:toTime": "", d: "all", e: "all", f: "",
    });
  });
});

describe("AdvancedTableFilters", () => {
  type Row = { name: string; kind: string };
  const rows: Row[] = [{ name: "Pizza", kind: "yemək" }, { name: "Çay", kind: "içki" }, { name: "Plov", kind: "yemək" }];
  const defs: TableFilterDef<Row>[] = [
    { id: "name", label: "Ad", ui: "text", match: (r, get) => !get("name") || r.name.toLowerCase().includes(get("name").toLowerCase()) },
    { id: "kind", label: "Növ", ui: "select", options: [{ value: "yemək", label: "Yemək" }, { value: "içki", label: "İçki" }], match: (r, get) => !get("kind") || r.kind === get("kind") },
  ];
  const shown = () => screen.getByTestId("out").textContent;
  const bar = (props: Record<string, unknown> = {}) =>
    render(<AdvancedTableFilters defs={defs} data={rows} {...props}>{(f) => <p data-testid="out">{f.map((r) => r.name).join(",")}</p>}</AdvancedTableFilters>);

  it("shows every row until a filter is used", () => {
    bar();
    expect(shown()).toBe("Pizza,Çay,Plov");
  });
  it("filters by a text field and a select together, ignoring case", () => {
    bar();
    fireEvent.change(screen.getByLabelText("Ad"), { target: { value: "PL" } });
    expect(shown()).toBe("Plov");
    fireEvent.change(screen.getByLabelText("Ad"), { target: { value: "" } });
    fireEvent.change(screen.getByLabelText("Növ"), { target: { value: "yemək" } });
    expect(shown()).toBe("Pizza,Plov");
    fireEvent.change(screen.getByLabelText("Ad"), { target: { value: "pi" } });
    expect(shown()).toBe("Pizza");
  });
  it("resets every filter with one click", () => {
    bar();
    fireEvent.change(screen.getByLabelText("Ad"), { target: { value: "x" } });
    expect(shown()).toBe("");
    fireEvent.click(screen.getByText("Filtrləri sıfırla"));
    expect(shown()).toBe("Pizza,Çay,Plov");
    expect((screen.getByLabelText("Ad") as HTMLInputElement).value).toBe("");
  });
  it("hands the rows on untouched and reports the values when the server filters", () => {
    const onStateChange = vi.fn();
    bar({ serverSide: true, onStateChange });
    expect(onStateChange).toHaveBeenLastCalledWith({ name: "", kind: "" });
    fireEvent.change(screen.getByLabelText("Ad"), { target: { value: "x" } });
    expect(shown()).toBe("Pizza,Çay,Plov");
    expect(onStateChange).toHaveBeenLastCalledWith({ name: "x", kind: "" });
  });
  it("folds the fields away when collapsible, keeping the title", () => {
    bar({ collapsible: true });
    expect(screen.getByLabelText("Ad")).toBeTruthy();
    fireEvent.click(screen.getByText("Sütun filtrləri"));
    expect(screen.queryByLabelText("Ad")).toBeNull();
    expect(screen.getByText("Sütun filtrləri")).toBeTruthy();
    fireEvent.click(screen.getByText("Sütun filtrləri"));
    expect(screen.getByLabelText("Ad")).toBeTruthy();
  });
  it("starts folded when asked to", () => {
    bar({ collapsible: true, defaultCollapsed: true });
    expect(screen.queryByLabelText("Ad")).toBeNull();
  });
});

describe("useDateTimeRange and DateTimeRangeBar", () => {
  it("is inactive and matches everything until a value is set", () => {
    const { result } = renderHook(() => useDateTimeRange());
    expect(result.current.active).toBe(false);
    expect(result.current.matches(null)).toBe(true);
  });
  it("matches an ISO moment against the chosen range and treats a missing one as outside", () => {
    const { result } = renderHook(() => useDateTimeRange());
    act(() => result.current.setRange((r) => ({ ...r, from: "2026-01-02", to: "2026-01-02" })));
    expect(result.current.active).toBe(true);
    expect(result.current.matches(new Date(2026, 0, 2, 12).toISOString())).toBe(true);
    expect(result.current.matches(new Date(2026, 0, 3, 12).toISOString())).toBe(false);
    expect(result.current.matches(null)).toBe(false);
  });
  it("edits the range through the bar and clears it with one button", () => {
    const Harness = ({ timeOnly }: { timeOnly?: boolean }) => {
      const range = useDateTimeRange();
      return (
        <>
          <DateTimeRangeBar value={range} timeOnly={timeOnly} />
          <p data-testid="active">{String(range.active)}</p>
        </>
      );
    };
    render(<Harness />);
    expect(screen.queryByText("Təmizlə")).toBeNull();
    fireEvent.change(screen.getByLabelText("Saat: başlanğıc"), { target: { value: "10:30" } });
    expect(screen.getByTestId("active").textContent).toBe("true");
    fireEvent.click(screen.getByText("Təmizlə"));
    expect(screen.getByTestId("active").textContent).toBe("false");
    expect((screen.getByLabelText("Saat: başlanğıc") as HTMLInputElement).value).toBe("");
  });
  it("offers only the hours for a one-day view", () => {
    const Harness = () => <DateTimeRangeBar value={useDateTimeRange()} timeOnly />;
    render(<Harness />);
    expect(screen.queryByLabelText("Başlanğıc tarix")).toBeNull();
    expect(screen.queryByLabelText("Son tarix")).toBeNull();
    expect(screen.getByLabelText("Saat: son")).toBeTruthy();
  });
});

describe("NotificationsWidget", () => {
  const ago = (minutes: number) => new Date(Date.now() - minutes * 60_000);
  const note = (over: Partial<Notification>): Notification => ({ id: "1", title: "T", message: "M", type: "info", timestamp: ago(5), read: false, ...over });

  it("says there is nothing when the list is empty", () => {
    render(<NotificationsWidget notifications={[]} />);
    expect(screen.getByText("Bildiriş yoxdur")).toBeTruthy();
    expect(screen.queryByText(/new$/)).toBeNull();
  });
  it("counts only the unread ones", () => {
    render(<NotificationsWidget notifications={[note({ id: "1" }), note({ id: "2", read: true }), note({ id: "3" })]} />);
    expect(screen.getByText("2 yeni")).toBeTruthy();
  });
  it("shows the age in minutes, hours or days", () => {
    render(<NotificationsWidget notifications={[note({ id: "1", timestamp: ago(30) }), note({ id: "2", timestamp: ago(180) }), note({ id: "3", timestamp: ago(60 * 24 * 3) })]} />);
    expect(screen.getByText("30 dəq əvvəl")).toBeTruthy();
    expect(screen.getByText("3 saat əvvəl")).toBeTruthy();
    expect(screen.getByText("3 gün əvvəl")).toBeTruthy();
  });
  it("shows only the first four", () => {
    render(<NotificationsWidget notifications={Array.from({ length: 6 }, (_, i) => note({ id: String(i), title: `N${i}` }))} />);
    expect(screen.getByText("N3")).toBeTruthy();
    expect(screen.queryByText("N4")).toBeNull();
  });
});

describe("PendingActionsWidget", () => {
  const inDays = (d: number) => new Date(Date.now() + d * 86_400_000 - 1000);
  const action = (over: Partial<PendingAction>): PendingAction => ({ id: "1", title: "A", type: "approval", description: "D", dueDate: inDays(2), assignee: "x", ...over });

  it("says everything is done when there are no actions", () => {
    render(<PendingActionsWidget actions={[]} />);
    expect(screen.getByText("Hər şey tamamlanıb!")).toBeTruthy();
    expect(screen.getByText("0 element")).toBeTruthy();
  });
  it("shows the count and the due date as today, tomorrow or in days", () => {
    render(<PendingActionsWidget actions={[action({ id: "1", dueDate: inDays(0) }), action({ id: "2", dueDate: inDays(1) }), action({ id: "3", dueDate: inDays(4) })]} />);
    expect(screen.getByText("3 element")).toBeTruthy();
    expect(screen.getByText("Son tarix: Bu gün")).toBeTruthy();
    expect(screen.getByText("Son tarix: Sabah")).toBeTruthy();
    expect(screen.getByText("Son tarix: 4 gün")).toBeTruthy();
  });
});

describe("SidebarModeSwitch", () => {
  const withOwnCompany = (id: number) => localStorage.setItem("token", `h.${btoa(JSON.stringify({ companyId: String(id) }))}.s`);
  const store = (isStore: boolean) => ({ moduleDataSecimi: isStore }) as never;
  const modeButton = (name: string) => screen.getByRole("button", { name }) as HTMLButtonElement;

  it("marks the current mode", () => {
    render(<SidebarModeSwitch isStoreMode={false} collapsed={false} />);
    expect(modeButton("Restoran").getAttribute("aria-pressed")).toBe("true");
    expect(modeButton("Mağaza").getAttribute("aria-pressed")).toBe("false");
  });
  it("does nothing when the current mode is clicked", () => {
    render(<SidebarModeSwitch isStoreMode={false} collapsed={false} />);
    fireEvent.click(modeButton("Restoran"));
    expect(getCompanySettingsBranding).not.toHaveBeenCalled();
  });
  it("prefers 'all companies' when the user's own company works in the wanted mode", async () => {
    withOwnCompany(1);
    vi.mocked(getCompanySettingsBranding).mockResolvedValue(store(true));
    render(<SidebarModeSwitch isStoreMode={false} collapsed={false} />);
    fireEvent.click(modeButton("Mağaza"));
    await waitFor(() => expect(push).toHaveBeenCalledWith("/dashboard"));
    expect(setSelectedCompanyId).toHaveBeenCalledWith(null);
  });
  it("otherwise picks the first other company in that mode and says so", async () => {
    withOwnCompany(1);
    companyState = { companies: [{ id: 1, name: "Öz" }, { id: 2, name: "Dükan" }, { id: 3, name: "Digər" }], selectedCompanyId: 1 };
    vi.mocked(getCompanySettingsBranding).mockImplementation(async (id) => store(id === 2 || id === 3));
    render(<SidebarModeSwitch isStoreMode={false} collapsed={false} />);
    fireEvent.click(modeButton("Mağaza"));
    await waitFor(() => expect(setSelectedCompanyId).toHaveBeenCalledWith(2));
    expect(toastInfo).toHaveBeenCalledWith("Dükan seçildi");
    expect(push).toHaveBeenCalledWith("/dashboard");
  });
  it("skips the company that is already selected and one whose settings cannot be read", async () => {
    companyState = { companies: [{ id: 2, name: "Seçilmiş" }, { id: 3, name: "Xətalı" }, { id: 4, name: "Düz" }], selectedCompanyId: 2 };
    vi.mocked(getCompanySettingsBranding).mockImplementation(async (id) => {
      if (id === 3) throw new Error("x");
      return store(true);
    });
    render(<SidebarModeSwitch isStoreMode={false} collapsed={false} />);
    fireEvent.click(modeButton("Mağaza"));
    await waitFor(() => expect(setSelectedCompanyId).toHaveBeenCalledWith(4));
  });
  it("explains when no company works in the wanted mode", async () => {
    companyState = { companies: [{ id: 2, name: "A" }], selectedCompanyId: null };
    vi.mocked(getCompanySettingsBranding).mockResolvedValue(store(false));
    render(<SidebarModeSwitch isStoreMode={false} collapsed={false} />);
    fireEvent.click(modeButton("Mağaza"));
    await waitFor(() => expect(toastError).toHaveBeenCalled());
    expect(toastError.mock.calls[0][0]).toContain("Mağaza rejimində şirkət yoxdur");
    expect(push).not.toHaveBeenCalled();
    expect(modeButton("Mağaza").disabled).toBe(false);
  });
  it("shows the folded strip with the current mode only when collapsed", () => {
    const { unmount } = render(<SidebarModeSwitch isStoreMode collapsed={false} />);
    expect(screen.queryByTitle("Rejim: Mağaza")).toBeNull();
    unmount();
    render(<SidebarModeSwitch isStoreMode collapsed />);
    expect(screen.getByTitle("Rejim: Mağaza")).toBeTruthy();
  });
});
