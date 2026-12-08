"use client";

import { getStoredToken } from "@/lib/auth-client";
import { getCompanyIdFromToken } from "@/lib/jwt-permissions";
import { useCallback, useEffect, useMemo, useState } from "react";
import { useParams, useRouter, useSearchParams } from "next/navigation";
import { toast } from "sonner";
import { DocumentHeader } from "@/components/documents/document-header";
import { MasterFormCard } from "@/components/documents/master-form-card";
import { DetailLinesCard } from "@/components/documents/detail-lines-card";
import { StockRequestStatusBadge } from "@/components/documents/document-status-badge";
import { WorkflowActions } from "@/components/documents/workflow-actions";
import { ConfirmDialog } from "@/components/documents/confirm-dialog";
import { Button } from "@/components/ui/button";
import { StockRequestMasterForm } from "@/components/stock-requests/stock-request-master-form";
import { StockRequestMasterReadOnly } from "@/components/stock-requests/stock-request-master-read-only";
import {
  StockRequestLinesTable,
  type StockRequestLineDraft,
} from "@/components/stock-requests/stock-request-lines-table";
import { useSelectedCompany } from "@/contexts/selected-company-context";
import { getCompanyById, type Company } from "@/lib/services/company-service";
import {
  mergeWarehousesForDocument,
  toStockRequestDetailLabels,
} from "@/lib/stock-request-detail-mapper";
import { toApiFormError } from "@/lib/api-error";
import { getWarehouses, type Warehouse } from "@/lib/services/warehouse-service";
import { getStockItemsForCompany, type StockItem } from "@/lib/services/stock-item-service";
import {
  StockRequestStatus,
  approveStockRequest,
  createStockRequest,
  deleteStockRequest,
  getStockRequestById,
  rejectStockRequest,
  submitStockRequest,
  recallStockRequest,
  updateStockRequest,
  type StockRequestDto,
} from "@/lib/services/stock-request-service";
import { AppPermissions } from "@/lib/app-permissions";
import { usePermissionSet, useIsSuperAdmin } from "@/hooks/use-auth-permissions";

function newLine(): StockRequestLineDraft {
  return {
    key: globalThis.crypto?.randomUUID?.() ?? `nl-${Date.now()}-${Math.random().toString(36).slice(2)}`,
    stockItemId: null,
    quantity: "",
  };
}

type Variant = "create" | "edit";

export function StockRequestFormPage({ variant }: { variant: Variant }) {
  const router = useRouter();
  const params = useParams();
  const searchParams = useSearchParams();
  const permissions = usePermissionSet();
  const { companies, selectedCompanyId: toolbarCompanyId } = useSelectedCompany();
  const isSuperAdmin = useIsSuperAdmin();
  // The server always works in the caller's own company, except for the SuperAdmin.
  const ownCompanyId = isSuperAdmin ? null : getCompanyIdFromToken(getStoredToken());

  const documentId = variant === "edit" ? Number(params.id) : NaN;
  const modeParam = (searchParams.get("mode") ?? "edit") as "view" | "edit";

  const [allWarehouses, setAllWarehouses] = useState<Warehouse[]>([]);
  const [stockItems, setStockItems] = useState<StockItem[]>([]);
  const [loaded, setLoaded] = useState<StockRequestDto | null>(null);
  const [loading, setLoading] = useState(variant === "edit");
  const [loadError, setLoadError] = useState<string | null>(null);
  const [saving, setSaving] = useState(false);
  const [deleteOpen, setDeleteOpen] = useState(false);

  const [companyId, setCompanyId] = useState("");
  const [requestingWarehouseId, setRequestingWarehouseId] = useState("");
  const [supplyingWarehouseId, setSupplyingWarehouseId] = useState("");
  const [note, setNote] = useState("");
  const [lines, setLines] = useState<StockRequestLineDraft[]>([newLine()]);

  const [masterErrors, setMasterErrors] = useState<{
    company?: string;
    requestingWarehouse?: string;
    supplyingWarehouse?: string;
    warehousesSame?: string;
  }>({});
  const [lineErrors, setLineErrors] = useState<Record<string, string | undefined>>({});
  const [extraCompany, setExtraCompany] = useState<Company | null>(null);

  const companiesForMaster = useMemo(() => {
    const list = [...companies];
    if (extraCompany && !list.some((c) => c.id === extraCompany.id)) {
      list.push(extraCompany);
    }
    return list.sort((a, b) => a.name.localeCompare(b.name));
  }, [companies, extraCompany]);

  const warehousesForCompany = useMemo(() => {
    const cid = companyId ? Number(companyId) : NaN;
    const base = allWarehouses.filter(
      (w) => Number.isFinite(cid) && cid > 0 && w.companyId === cid,
    );
    if (variant === "edit" && loaded && loaded.companyId === cid) {
      return mergeWarehousesForDocument(base, loaded);
    }
    return base;
  }, [allWarehouses, companyId, loaded, variant]);

  const effectiveReadOnly = useMemo(() => {
    if (variant === "create") return false;
    if (!loaded) return true;
    if (modeParam === "view") return true;
    return loaded.status !== StockRequestStatus.Draft;
  }, [variant, loaded, modeParam]);

  /** True for existing documents shown as read-only ERP detail (view or non-draft). */
  const useReadOnlyPresentation = variant === "edit" && effectiveReadOnly;

  const detailLabels = useMemo(() => {
    if (!loaded) return null;
    const companyName =
      companiesForMaster.find((c) => c.id === loaded.companyId)?.name?.trim() || "—";
    return toStockRequestDetailLabels(loaded, companyName);
  }, [loaded, companiesForMaster]);

  const hydrateLinesFromDto = useCallback((doc: StockRequestDto) => {
    setLines(
      doc.lines.length > 0
        ? doc.lines.map((l) => ({
            key: `ex-${l.id}`,
            lineId: l.id,
            stockItemId: l.stockItemId,
            stockItemName: l.stockItemName?.trim() || undefined,
            quantity: String(l.quantity),
          }))
        : [newLine()],
    );
  }, []);

  const refreshStockItems = useCallback(async (cid: number) => {
    const list = await getStockItemsForCompany(cid);
    setStockItems(list);
  }, []);

  useEffect(() => {
    let cancelled = false;
    (async () => {
      try {
        const wh = await getWarehouses();
        if (!cancelled) setAllWarehouses(wh);
      } catch {
        if (!cancelled) toast.error("Anbarlar yüklənmədi");
      }
    })();
    return () => {
      cancelled = true;
    };
  }, []);

  useEffect(() => {
    if (variant !== "edit" || !loaded) {
      setExtraCompany(null);
      return;
    }
    const found = companies.some((c) => c.id === loaded.companyId);
    if (found) {
      setExtraCompany(null);
      return;
    }
    let cancelled = false;
    void getCompanyById(loaded.companyId)
      .then((c) => {
        if (!cancelled) setExtraCompany(c);
      })
      .catch(() => {
        if (!cancelled) setExtraCompany(null);
      });
    return () => {
      cancelled = true;
    };
  }, [variant, loaded, companies]);

  useEffect(() => {
    const cid = Number(companyId);
    if (!companyId || !Number.isFinite(cid) || cid <= 0) {
      setStockItems([]);
      return;
    }
    let cancelled = false;
    void (async () => {
      try {
        await refreshStockItems(cid);
      } catch {
        if (!cancelled) toast.error("Məhsullar yüklənmədi");
      }
    })();
    return () => {
      cancelled = true;
    };
  }, [companyId, refreshStockItems]);

  useEffect(() => {
    if (variant !== "create") return;
    if (ownCompanyId) {
      if (companyId !== String(ownCompanyId)) setCompanyId(String(ownCompanyId));
      return;
    }
    if (companyId) return;
    if (toolbarCompanyId != null) setCompanyId(String(toolbarCompanyId));
  }, [variant, companyId, toolbarCompanyId, ownCompanyId]);

  useEffect(() => {
    if (variant !== "edit") return;
    if (!Number.isFinite(documentId) || documentId <= 0) {
      setLoadError("Yanlış sənəd");
      setLoading(false);
      return;
    }
    let cancelled = false;
    void (async () => {
      try {
        setLoading(true);
        setLoadError(null);
        const doc = await getStockRequestById(documentId);
        if (cancelled) return;
        setLoaded(doc);
        setCompanyId(String(doc.companyId));
        setRequestingWarehouseId(String(doc.requestingWarehouseId));
        setSupplyingWarehouseId(String(doc.supplyingWarehouseId));
        setNote(doc.note ?? "");
        hydrateLinesFromDto(doc);
      } catch (e) {
        if (!cancelled) setLoadError(toApiFormError(e, "Yüklənmədi").message);
      } finally {
        if (!cancelled) setLoading(false);
      }
    })();
    return () => {
      cancelled = true;
    };
  }, [variant, documentId, hydrateLinesFromDto]);

  useEffect(() => {
    if (variant !== "edit" || !loaded) return;
    if (modeParam === "edit" && loaded.status !== StockRequestStatus.Draft) {
      toast.message("Bu sənəd redaktə edilə bilməz; baxış rejimində açılır.");
      router.replace(`/dashboard/stock-requests/${loaded.id}?mode=view`);
    }
  }, [variant, loaded, modeParam, router]);

  const validate = (): boolean => {
    const me: typeof masterErrors = {};
    const le: Record<string, string | undefined> = {};
    if (!companyId) me.company = "Şirkət seçilməlidir.";
    if (!requestingWarehouseId) me.requestingWarehouse = "Sorğu edən anbar seçilməlidir.";
    if (!supplyingWarehouseId) me.supplyingWarehouse = "Təchiz edən anbar seçilməlidir.";
    if (
      requestingWarehouseId &&
      supplyingWarehouseId &&
      requestingWarehouseId === supplyingWarehouseId
    ) {
      me.warehousesSame = "Sorğu edən və təchiz edən anbarlar fərqli olmalıdır.";
    }

    const nonEmptyLines = lines.filter(
      (l) => l.stockItemId != null || (l.quantity && Number(l.quantity) !== 0),
    );
    if (nonEmptyLines.length === 0) {
      le._form = "Ən azı bir sətir olmalıdır.";
    }

    for (const line of lines) {
      const hasQty = line.quantity !== "" && Number.isFinite(Number(line.quantity));
      const isRowTouched = line.stockItemId != null || hasQty;
      if (!isRowTouched) continue;
      if (line.stockItemId == null) le[line.key] = "Məhsul seçilməlidir.";
      else if (!hasQty || Number(line.quantity) <= 0)
        le[line.key] = "Miqdar 0-dan böyük olmalıdır.";
    }

    setMasterErrors(me);
    setLineErrors(le);
    const masterOk = Object.keys(me).length === 0;
    const linesOk = Object.keys(le).length === 0;
    if (!linesOk && le._form) toast.error(le._form);
    return masterOk && linesOk;
  };

  const buildPayloadLines = () => {
    return lines
      .filter((l) => l.stockItemId != null && l.quantity !== "" && Number(l.quantity) > 0)
      .map((l) => ({
        id: l.lineId,
        stockItemId: l.stockItemId as number,
        quantity: Number(l.quantity),
      }));
  };

  /** What is on screen differs from the saved document. */
  const hasUnsavedChanges = () => {
    if (!loaded || effectiveReadOnly) return false;
    const onScreen = lines
      .filter((l) => l.stockItemId != null || l.quantity !== "")
      .map((l) => [l.stockItemId, Number(l.quantity)]);
    const saved = loaded.lines.map((l) => [l.stockItemId, Number(l.quantity)]);
    return (
      requestingWarehouseId !== String(loaded.requestingWarehouseId) ||
      supplyingWarehouseId !== String(loaded.supplyingWarehouseId) ||
      note.trim() !== (loaded.note ?? "").trim() ||
      JSON.stringify(onScreen) !== JSON.stringify(saved)
    );
  };

  const handleSave = async (closeAfter: boolean) => {
    if (effectiveReadOnly) return;
    if (!validate()) return;
    const cid = Number(companyId);
    const rw = Number(requestingWarehouseId);
    const sw = Number(supplyingWarehouseId);
    const payloadLines = buildPayloadLines();
    setSaving(true);
    try {
      if (variant === "create") {
        const id = await createStockRequest({
          companyId: cid,
          requestingWarehouseId: rw,
          supplyingWarehouseId: sw,
          note: note.trim() || null,
          lines: payloadLines.map((l) => ({ stockItemId: l.stockItemId, quantity: l.quantity })),
        });
        toast.success("Stok sorğusu yaradıldı");
        if (closeAfter) router.push("/dashboard/stock-requests");
        else router.push(`/dashboard/stock-requests/${id}?mode=edit`);
      } else if (loaded) {
        await updateStockRequest(loaded.id, {
          requestingWarehouseId: rw,
          supplyingWarehouseId: sw,
          note: note.trim() || null,
          lines: payloadLines.map((l) => ({
            id: l.id,
            stockItemId: l.stockItemId,
            quantity: l.quantity,
          })),
        });
        toast.success("Yadda saxlanıldı");
        const doc = await getStockRequestById(loaded.id);
        setLoaded(doc);
        hydrateLinesFromDto(doc);
        if (closeAfter) router.push("/dashboard/stock-requests");
      }
    } catch (e) {
      toast.error(toApiFormError(e, "Yadda saxlamaq alınmadı").message);
    } finally {
      setSaving(false);
    }
  };

  const docNo =
    variant === "create"
      ? "Yeni sənəd"
      : loaded
        ? `SR-${String(loaded.id).padStart(5, "0")}`
        : "…";

  const status = loaded?.status ?? StockRequestStatus.Draft;

  const workflow = (
    <WorkflowActions
      actions={[
        {
          key: "submit",
          label: "Göndər",
          show:
            variant === "edit" &&
            !!loaded &&
            loaded.status === StockRequestStatus.Draft &&
            permissions.has(AppPermissions.StockRequestSubmit),
          disabled: saving,
          onClick: async () => {
            if (!loaded) return;
            // Submitting sends the saved document, not what was typed since.
            if (hasUnsavedChanges()) {
              toast.error("Save your changes before submitting.");
              return;
            }
            try {
              await submitStockRequest(loaded.id);
              toast.success("Göndərildi");
              const doc = await getStockRequestById(loaded.id);
              setLoaded(doc);
              router.replace(`/dashboard/stock-requests/${loaded.id}?mode=view`);
            } catch (e) {
              toast.error(toApiFormError(e, "Göndərmə alınmadı").message);
            }
          },
        },
        {
          key: "recall",
          label: "Geri çağır",
          show:
            variant === "edit" &&
            !!loaded &&
            loaded.status === StockRequestStatus.Submitted &&
            permissions.has(AppPermissions.StockRequestRecall),
          disabled: saving,
          onClick: async () => {
            if (!loaded) return;
            try {
              await recallStockRequest(loaded.id);
              toast.success("Sorğu geri çağırıldı");
              const doc = await getStockRequestById(loaded.id);
              setLoaded(doc);
              hydrateLinesFromDto(doc);
              router.replace(`/dashboard/stock-requests/${loaded.id}?mode=edit`);
            } catch (e) {
              toast.error(toApiFormError(e, "Geri çağırmaq alınmadı").message);
            }
          },
        },
        {
          key: "approve",
          label: "Təsdiqlə",
          variant: "default",
          show:
            variant === "edit" &&
            !!loaded &&
            loaded.status === StockRequestStatus.Submitted &&
            permissions.has(AppPermissions.StockRequestApprove),
          disabled: saving,
          onClick: async () => {
            if (!loaded) return;
            try {
              await approveStockRequest(loaded.id);
              toast.success("Təsdiqləndi");
              const doc = await getStockRequestById(loaded.id);
              setLoaded(doc);
              hydrateLinesFromDto(doc);
            } catch (e) {
              toast.error(toApiFormError(e, "Təsdiqləmə alınmadı").message);
            }
          },
        },
        {
          key: "reject",
          label: "Rədd et",
          variant: "destructive",
          show:
            variant === "edit" &&
            !!loaded &&
            loaded.status === StockRequestStatus.Submitted &&
            permissions.has(AppPermissions.StockRequestReject),
          disabled: saving,
          onClick: async () => {
            if (!loaded) return;
            try {
              await rejectStockRequest(loaded.id);
              toast.success("Rədd edildi");
              const doc = await getStockRequestById(loaded.id);
              setLoaded(doc);
              hydrateLinesFromDto(doc);
            } catch (e) {
              toast.error(toApiFormError(e, "Rədd etmə alınmadı").message);
            }
          },
        },
      ]}
    />
  );

  if (variant === "edit" && loadError) {
    return (
      <div className="space-y-4">
        <p className="text-destructive text-sm">{loadError}</p>
        <Button type="button" variant="outline" onClick={() => router.push("/dashboard/stock-requests")}>
          Siyahıya qayıt
        </Button>
      </div>
    );
  }

  if (variant === "edit" && loading) {
    return <p className="text-sm text-muted-foreground">Sənəd yüklənir…</p>;
  }

  return (
    <div className="space-y-6 max-w-6xl">
      <DocumentHeader
        title={variant === "create" ? "Yeni stok sorğusu" : "Stok sorğusu"}
        documentNo={docNo}
        statusBadge={<StockRequestStatusBadge status={status} />}
        rightSlot={
          <div className="flex flex-wrap gap-2 justify-end">
            {workflow}
            {!effectiveReadOnly ? (
              <>
                <Button type="button" variant="outline" disabled={saving} onClick={() => handleSave(false)}>
                  Yadda saxla
                </Button>
                <Button type="button" disabled={saving} onClick={() => handleSave(true)}>
                  Yadda saxla və bağla
                </Button>
              </>
            ) : null}
            {variant === "edit" && loaded?.status === StockRequestStatus.Draft ? (
              <Button type="button" variant="outline" onClick={() => setDeleteOpen(true)}>
                Sil
              </Button>
            ) : null}
            <Button
              type="button"
              variant="ghost"
              onClick={() => router.push("/dashboard/stock-requests")}
            >
              Ləğv et
            </Button>
          </div>
        }
      />

      <MasterFormCard
        title="Əsas məlumatlar"
        description={
          useReadOnlyPresentation
            ? undefined
            : "Sorğu edən anbar təyinat, təchiz edən anbar isə mənbədir."
        }
      >
        {useReadOnlyPresentation && loaded && detailLabels ? (
          <StockRequestMasterReadOnly status={status} labels={detailLabels} />
        ) : (
          <>
            <StockRequestMasterForm
              companies={companiesForMaster}
              showCompany={isSuperAdmin}
              warehouses={warehousesForCompany}
              companyId={companyId}
              onCompanyIdChange={(v) => {
                setCompanyId(v);
                setRequestingWarehouseId("");
                setSupplyingWarehouseId("");
              }}
              requestingWarehouseId={requestingWarehouseId}
              onRequestingWarehouseIdChange={setRequestingWarehouseId}
              supplyingWarehouseId={supplyingWarehouseId}
              onSupplyingWarehouseIdChange={setSupplyingWarehouseId}
              note={note}
              onNoteChange={setNote}
              status={status}
              readOnly={effectiveReadOnly}
              errors={masterErrors}
            />
            {variant === "create" && !companyId ? (
              <p className="text-xs text-muted-foreground">Anbar sahələrini aktivləşdirmək üçün şirkət seçin.</p>
            ) : null}
          </>
        )}
      </MasterFormCard>

      <DetailLinesCard
        lineCount={lines.length}
        headerRight={
          !effectiveReadOnly ? (
            <span className="text-xs text-muted-foreground">
              {companyId && stockItems.length === 0 ? "Bu şirkətdə stok məhsulu tapılmadı." : "Seçilmiş şirkətin məhsullarını əlavə edin."}
            </span>
          ) : null
        }
      >
        <StockRequestLinesTable
          lines={lines}
          stockItems={stockItems}
          companyId={Number(companyId) || 0}
          onItemCreated={(item) => setStockItems((prev) => [...prev.filter((s) => s.id !== item.id), item].sort((a, b) => a.name.localeCompare(b.name, "az")))}
          onChange={setLines}
          readOnly={effectiveReadOnly}
          rowErrors={lineErrors}
        />
      </DetailLinesCard>

      <ConfirmDialog
        open={deleteOpen}
        onOpenChange={setDeleteOpen}
        title="Bu qaralama silinsin?"
        description="Bu əməliyyat geri qaytarıla bilməz."
        destructive
        confirmLabel="Sil"
        onConfirm={async () => {
          if (!loaded) return;
          try {
            await deleteStockRequest(loaded.id);
            toast.success("Silindi");
            router.push("/dashboard/stock-requests");
          } catch (e) {
            toast.error(toApiFormError(e, "Silmək alınmadı").message);
          }
        }}
      />
    </div>
  );
}
