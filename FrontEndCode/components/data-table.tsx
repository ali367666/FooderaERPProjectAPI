"use client";

import { useState, useMemo, useEffect } from "react";
import { Input } from "@/components/ui/input";
import { Button } from "@/components/ui/button";
import { Card } from "@/components/ui/card";
import { Search, SquarePen, Trash2, Plus, ArrowUp, ArrowDown, ChevronLeft, ChevronRight } from "lucide-react";

interface Column<T> {
  key: keyof T;
  label: string;
  render?: (value: any, row: T) => React.ReactNode;
}

export type IdSortDirection = "asc" | "desc";

function sortKeyNumericValue(val: unknown): number {
  if (typeof val === "number" && Number.isFinite(val)) return val;
  const n = Number(val);
  if (Number.isFinite(n)) return n;
  return 0;
}

/**
 * A list the server pages: `data` is already the current page, so the table does not search, sort or slice it itself.
 * The parent loads the page for `page` / `search` and passes the total so the page buttons are right.
 */
export type DataTableServerPaging = {
  page: number;
  pageSize: number;
  totalCount: number;
  onPageChange: (page: number) => void;
  search: string;
  onSearchChange: (search: string) => void;
};

interface DataTableProps<T> {
  columns: Column<T>[];
  data: T[];
  onAdd?: () => void;
  onEdit?: (item: T) => void;
  onDelete?: (item: T) => void;
  title?: string;
  searchPlaceholder?: string;
  searchableFields?: (keyof T)[];
  /** The newest row (highest id) comes first; the matching column header switches between newest and oldest first. */
  idSortKey?: keyof T;
  /** The row opened from a link (?id=…): stays on top until the user sorts the list. */
  pinnedId?: string | null;
  /** Clicking a row selects it; the row whose id equals selectedId is highlighted. */
  onRowClick?: (item: T) => void;
  selectedId?: string | null;
  /** Text of the add button (default "Yeni əlavə et"). */
  addLabel?: string;
  /** Shown when there is no row (default "Məlumat tapılmadı."). */
  emptyText?: string;
  /** Turns on server-side paging and search (see `DataTableServerPaging`). */
  serverPaging?: DataTableServerPaging;
}

export function DataTable<T extends { id: string }>({
  columns,
  data,
  onAdd,
  onEdit,
  onDelete,
  title,
  searchPlaceholder = "Axtar...",
  searchableFields = [],
  idSortKey,
  pinnedId,
  onRowClick,
  selectedId,
  addLabel = "Yeni əlavə et",
  emptyText = "Məlumat tapılmadı.",
  serverPaging,
}: DataTableProps<T>) {
  const [searchTerm, setSearchTerm] = useState("");
  const [currentPage, setCurrentPage] = useState(1);
  const [idSortDirection, setIdSortDirection] = useState<IdSortDirection>("desc");
  const [sortedByUser, setSortedByUser] = useState(false);
  const itemsPerPage = 10;

  const filteredData = useMemo(() => {
    if (serverPaging || !searchTerm) return data;

    return data.filter((item) => {
      return searchableFields.some((field) => {
        const value = item[field];
        return (
          value &&
          value
            .toString()
            .toLowerCase()
            .includes(searchTerm.toLowerCase())
        );
      });
    });
  }, [data, searchTerm, searchableFields, serverPaging]);

  const sortedData = useMemo(() => {
    if (serverPaging || !idSortKey) return filteredData;
    const pinned = sortedByUser ? null : pinnedId;
    const copy = [...filteredData];
    copy.sort((a, b) => {
      if (pinned != null && a.id !== b.id) {
        if (a.id === pinned) return -1;
        if (b.id === pinned) return 1;
      }
      const av = sortKeyNumericValue(a[idSortKey]);
      const bv = sortKeyNumericValue(b[idSortKey]);
      return idSortDirection === "asc" ? av - bv : bv - av;
    });
    return copy;
  }, [filteredData, idSortKey, idSortDirection, pinnedId, sortedByUser, serverPaging]);

  // The database id ("2043") means nothing to the user: the "ID" column shows 1, 2, 3… in creation order instead.
  const ordinals = useMemo(() => {
    if (!idSortKey || serverPaging) return null;
    const byId = [...data].sort((a, b) => sortKeyNumericValue(a[idSortKey]) - sortKeyNumericValue(b[idSortKey]));
    return new Map(byId.map((item, index) => [item.id, index + 1]));
  }, [data, idSortKey, serverPaging]);

  const isNumberColumn = (column: Column<T>) => column.key === idSortKey && column.label === "ID" && !column.render;

  const totalPages = Math.ceil(sortedData.length / itemsPerPage) || 1;

  useEffect(() => {
    if (serverPaging) return;
    setCurrentPage((prev) => {
      if (prev > totalPages) return totalPages;
      if (prev < 1) return 1;
      return prev;
    });
  }, [totalPages, serverPaging]);

  const paginatedData = useMemo(() => {
    if (serverPaging) return sortedData;
    const startIndex = (currentPage - 1) * itemsPerPage;
    const endIndex = startIndex + itemsPerPage;
    return sortedData.slice(startIndex, endIndex);
  }, [sortedData, currentPage, serverPaging]);

  // The numbers the footer shows: the server's when it pages the list, the table's own otherwise.
  const shownPage = serverPaging?.page ?? currentPage;
  const shownPageSize = serverPaging?.pageSize ?? itemsPerPage;
  const shownTotal = serverPaging?.totalCount ?? sortedData.length;
  const displayTotalPages = Math.ceil(shownTotal / shownPageSize);
  const goToPage = (page: number) => (serverPaging ? serverPaging.onPageChange(page) : setCurrentPage(page));

  const toggleIdSort = () => {
    setIdSortDirection((d) => (d === "desc" ? "asc" : "desc"));
    setSortedByUser(true);
    setCurrentPage(1);
  };

  return (
    <Card className="gap-0 rounded-2xl border p-6 shadow-sm">
      {/* Header */}
      <div className="mb-6 flex flex-col items-start justify-between gap-4 sm:flex-row sm:items-center">
        <h2 className="text-xl font-semibold text-foreground">{title}</h2>
        {onAdd && (
          <Button onClick={onAdd} className="h-10 px-4 shadow-sm">
            <Plus size={18} className="mr-1.5" />
            {addLabel}
          </Button>
        )}
      </div>

      {/* Search */}
      {(searchableFields.length > 0 || serverPaging) && (
        <div className="mb-6 relative">
          <Search className="absolute left-3 top-1/2 -translate-y-1/2 text-muted-foreground" size={18} />
          <Input
            placeholder={searchPlaceholder}
            value={serverPaging ? serverPaging.search : searchTerm}
            onChange={(e) => {
              if (serverPaging) {
                serverPaging.onSearchChange(e.target.value);
                return;
              }
              setSearchTerm(e.target.value);
              setCurrentPage(1);
            }}
            className="h-11 rounded-lg border-transparent bg-muted pl-10 focus-visible:border-ring"
          />
        </div>
      )}

      {/* Table */}
      <div className="overflow-x-auto">
        <table className="w-full text-sm">
          <thead>
            <tr className="border-b border-border">
              {columns.map((column) => {
                const isIdSortable = Boolean(idSortKey && column.key === idSortKey);
                return (
                  <th
                    key={String(column.key)}
                    className="whitespace-nowrap px-4 py-3.5 text-left font-semibold text-foreground"
                  >
                    {isIdSortable ? (
                      <button
                        type="button"
                        onClick={toggleIdSort}
                        className="inline-flex items-center gap-1.5 rounded-md py-0.5 -mx-1 px-1 text-left hover:bg-muted/80 hover:text-foreground transition-colors"
                        title="ID üzrə sırala"
                      >
                        <span>{isNumberColumn(column) ? "№" : column.label}</span>
                        {idSortDirection === "asc" ? (
                          <ArrowUp className="h-4 w-4 shrink-0 text-primary" aria-hidden />
                        ) : (
                          <ArrowDown className="h-4 w-4 shrink-0 text-primary" aria-hidden />
                        )}
                      </button>
                    ) : (
                      column.label
                    )}
                  </th>
                );
              })}
              {(onEdit || onDelete) && (
                <th className="whitespace-nowrap px-4 py-3.5 text-left font-semibold text-foreground">
                  Əməliyyatlar
                </th>
              )}
            </tr>
          </thead>
          <tbody>
            {paginatedData.length === 0 ? (
              <tr>
                <td
                  colSpan={columns.length + (onEdit || onDelete ? 1 : 0)}
                  className="py-10 text-center text-muted-foreground"
                >
                  {emptyText}
                </td>
              </tr>
            ) : (
              paginatedData.map((item, rowIndex) => (
                <tr
                  key={item.id}
                  onClick={onRowClick ? () => onRowClick(item) : undefined}
                  className={`border-b border-border hover:bg-muted/50 transition-colors${
                    onRowClick ? " cursor-pointer" : ""
                  }${selectedId != null && selectedId === item.id ? " bg-primary/10" : ""}`}
                >
                  {columns.map((column) => (
                    <td
                      key={String(column.key)}
                      className="px-4 py-4 text-foreground"
                    >
                      {isNumberColumn(column)
                        ? (ordinals?.get(item.id) ?? (shownPage - 1) * shownPageSize + rowIndex + 1)
                        : column.render
                          ? column.render(item[column.key], item)
                          : String(item[column.key])}
                    </td>
                  ))}
                  {(onEdit || onDelete) && (
                    <td className="py-4 px-4">
                      <div className="flex items-center gap-1">
                        {onEdit && (
                          <button
                            type="button"
                            onClick={(e) => {
                              e.stopPropagation();
                              onEdit(item);
                            }}
                            className="rounded-md p-1.5 text-foreground hover:bg-muted"
                            title="Redaktə et"
                          >
                            <SquarePen size={18} />
                          </button>
                        )}
                        {onDelete && (
                          <button
                            type="button"
                            onClick={(e) => {
                              e.stopPropagation();
                              onDelete(item);
                            }}
                            className="rounded-md p-1.5 text-destructive hover:bg-destructive/10"
                            title="Sil"
                          >
                            <Trash2 size={18} />
                          </button>
                        )}
                      </div>
                    </td>
                  )}
                </tr>
              ))
            )}
          </tbody>
        </table>
      </div>

      {/* Pagination */}
      {displayTotalPages > 1 && (
        <div className="mt-6 flex flex-wrap items-center justify-between gap-2">
          <p className="text-sm tabular-nums text-muted-foreground">
            {(shownPage - 1) * shownPageSize + 1}–{Math.min(shownPage * shownPageSize, shownTotal)} /{" "}
            {shownTotal}
          </p>
          <div className="flex items-center gap-2">
            <Button
              variant="outline"
              size="sm"
              onClick={() => goToPage(Math.max(1, shownPage - 1))}
              disabled={shownPage === 1}
            >
              <ChevronLeft className="mr-1 h-4 w-4" />
              Əvvəlki
            </Button>
            <span className="text-sm tabular-nums text-muted-foreground">
              {shownPage} / {displayTotalPages}
            </span>
            <Button
              variant="outline"
              size="sm"
              onClick={() => goToPage(Math.min(displayTotalPages, shownPage + 1))}
              disabled={shownPage === displayTotalPages}
            >
              Növbəti
              <ChevronRight className="ml-1 h-4 w-4" />
            </Button>
          </div>
        </div>
      )}
    </Card>
  );
}
