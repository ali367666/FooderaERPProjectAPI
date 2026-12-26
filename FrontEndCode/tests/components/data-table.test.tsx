// @vitest-environment jsdom
import { afterEach, describe, expect, it, vi } from "vitest";
import { cleanup, fireEvent, render, screen } from "@testing-library/react";
import { DataTable } from "@/components/data-table";

afterEach(cleanup);

type Row = { id: string; name: string; num: number };
const columns = [
  { key: "id" as const, label: "ID" },
  { key: "name" as const, label: "Ad" },
  { key: "num" as const, label: "Say", render: (v: number) => <b>№{v}</b> },
];
const rows = (n: number): Row[] => Array.from({ length: n }, (_, i) => ({ id: String(i + 1), name: `Ad${i + 1}`, num: i + 1 }));
const bodyRows = () => screen.getAllByRole("row").slice(1);

describe("DataTable", () => {
  it("shows the empty text without rows", () => {
    render(<DataTable columns={columns} data={[]} emptyText="Boşdur" />);
    expect(screen.getByText("Boşdur")).toBeTruthy();
  });
  it("uses a column's own render", () => {
    render(<DataTable columns={columns} data={rows(1)} />);
    expect(screen.getByText("№1")).toBeTruthy();
  });
  it("pages by ten and moves between pages", () => {
    render(<DataTable columns={columns} data={rows(25)} />);
    expect(bodyRows()).toHaveLength(10);
    expect(screen.getByText("1–10 / 25")).toBeTruthy();
    fireEvent.click(screen.getByText("Növbəti"));
    expect(screen.getByText("11–20 / 25")).toBeTruthy();
    fireEvent.click(screen.getByText("Növbəti"));
    expect(bodyRows()).toHaveLength(5);
    expect((screen.getByText("Növbəti").closest("button") as HTMLButtonElement).disabled).toBe(true);
    fireEvent.click(screen.getByText("Əvvəlki"));
    expect(screen.getByText("11–20 / 25")).toBeTruthy();
  });
  it("has no page footer for a single page", () => {
    render(<DataTable columns={columns} data={rows(10)} />);
    expect(screen.queryByText("Növbəti")).toBeNull();
  });
  it("searches only the searchable fields, ignoring case, and goes back to page 1", () => {
    render(<DataTable columns={columns} data={rows(25)} searchableFields={["name"]} />);
    fireEvent.click(screen.getByText("Növbəti"));
    fireEvent.change(screen.getByPlaceholderText("Axtar..."), { target: { value: "AD25" } });
    expect(bodyRows()).toHaveLength(1);
    expect(screen.getByText("Ad25")).toBeTruthy();
    fireEvent.change(screen.getByPlaceholderText("Axtar..."), { target: { value: "zzz" } });
    expect(screen.getByText("Məlumat tapılmadı.")).toBeTruthy();
  });
  it("shows 1, 2, 3 in creation order instead of the database id", () => {
    const data = [{ id: "2043", name: "b", num: 2 }, { id: "2001", name: "a", num: 1 }];
    render(<DataTable columns={columns} data={data} idSortKey="id" />);
    expect(bodyRows().map((r) => r.querySelectorAll("td")[0].textContent)).toEqual(["2", "1"]);
    expect(screen.queryByText("2043")).toBeNull();
  });
  it("puts the newest first, and the header switches to the oldest first and back", () => {
    const data = [{ id: "2", name: "b", num: 2 }, { id: "10", name: "c", num: 10 }, { id: "1", name: "a", num: 1 }];
    render(<DataTable columns={columns} data={data} idSortKey="id" />);
    const ids = () => bodyRows().map((r) => r.querySelectorAll("td")[1].textContent);
    expect(ids()).toEqual(["c", "b", "a"]);
    fireEvent.click(screen.getByTitle("ID üzrə sırala"));
    expect(ids()).toEqual(["a", "b", "c"]);
    fireEvent.click(screen.getByTitle("ID üzrə sırala"));
    expect(ids()).toEqual(["c", "b", "a"]);
  });
  it("keeps the row opened from a link on top until the user sorts", () => {
    render(<DataTable columns={columns} data={rows(12)} idSortKey="id" pinnedId="1" />);
    const names = () => bodyRows().map((r) => r.querySelectorAll("td")[1].textContent);
    expect(names().slice(0, 3)).toEqual(["Ad1", "Ad12", "Ad11"]);
    fireEvent.click(screen.getByTitle("ID üzrə sırala"));
    fireEvent.click(screen.getByTitle("ID üzrə sırala"));
    expect(names()[0]).toBe("Ad12");
  });
  it("calls back for add, edit, delete and row click, without a click on the buttons selecting the row", () => {
    const onAdd = vi.fn(), onEdit = vi.fn(), onDelete = vi.fn(), onRowClick = vi.fn();
    const data = rows(1);
    render(<DataTable columns={columns} data={data} onAdd={onAdd} onEdit={onEdit} onDelete={onDelete} onRowClick={onRowClick} addLabel="Əlavə" />);
    fireEvent.click(screen.getByText("Əlavə"));
    fireEvent.click(screen.getByTitle("Redaktə et"));
    fireEvent.click(screen.getByTitle("Sil"));
    expect(onAdd).toHaveBeenCalledTimes(1);
    expect(onEdit).toHaveBeenCalledWith(data[0]);
    expect(onDelete).toHaveBeenCalledWith(data[0]);
    expect(onRowClick).not.toHaveBeenCalled();
    fireEvent.click(screen.getByText("Ad1"));
    expect(onRowClick).toHaveBeenCalledWith(data[0]);
  });
  it("highlights the selected row", () => {
    render(<DataTable columns={columns} data={rows(2)} selectedId="2" />);
    expect(bodyRows()[1].className).toContain("bg-primary/10");
    expect(bodyRows()[0].className).not.toContain("bg-primary/10");
  });
  it("leaves paging, search and sorting to the server when it pages", () => {
    const onPageChange = vi.fn(), onSearchChange = vi.fn();
    render(
      <DataTable
        columns={columns}
        data={rows(10)}
        serverPaging={{ page: 2, pageSize: 10, totalCount: 35, onPageChange, search: "q", onSearchChange }}
      />,
    );
    expect(bodyRows()).toHaveLength(10);
    expect(screen.getByText("11–20 / 35")).toBeTruthy();
    expect((screen.getByPlaceholderText("Axtar...") as HTMLInputElement).value).toBe("q");
    fireEvent.change(screen.getByPlaceholderText("Axtar..."), { target: { value: "w" } });
    expect(onSearchChange).toHaveBeenCalledWith("w");
    fireEvent.click(screen.getByText("Növbəti"));
    expect(onPageChange).toHaveBeenCalledWith(3);
    fireEvent.click(screen.getByText("Əvvəlki"));
    expect(onPageChange).toHaveBeenCalledWith(1);
  });
});
