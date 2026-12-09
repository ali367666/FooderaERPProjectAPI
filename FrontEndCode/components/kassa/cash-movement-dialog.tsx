"use client";

import { useEffect, useRef, useState } from "react";
import { CloudUpload, FileText, Loader2, Plus, Wallet, X } from "lucide-react";
import { toast } from "sonner";
import { Button } from "@/components/ui/button";
import { Input } from "@/components/ui/input";
import { Label } from "@/components/ui/label";
import { Select, SelectContent, SelectItem, SelectSeparator, SelectTrigger, SelectValue } from "@/components/ui/select";
import { Dialog, DialogContent, DialogDescription, DialogHeader, DialogTitle } from "@/components/ui/dialog";
import { cn } from "@/lib/utils";
import {
  CashMovementType,
  createCashExpenseCategory,
  createCashMovement,
  deleteCashExpenseCategory,
  getCashExpenseCategories,
  uploadCashAttachment,
  type CashExpenseCategory,
  type CashMovementTypeValue,
} from "@/lib/services/cash-movement-service";
import { confirmDialog } from "@/lib/app-dialog";

const QUICK_AMOUNTS = [50, 100, 200, 500];
const NEW_CATEGORY = "__new__";
/** The same types the server accepts; it checks them again. */
const ACCEPT = "image/jpeg,image/png,image/webp,application/pdf";

const azn = (v: number) => `${v.toLocaleString("en-US", { minimumFractionDigits: 2, maximumFractionDigits: 2 })} ₼`;

/**
 * "Kassaya mədaxil" / "Kassadan məxaric": the amount (with quick amounts), the reason, an optional receipt or
 * document and, for a withdrawal, the expense category. `cashOnHand` is shown at the top as the current cash.
 */
export function CashMovementDialog({
  open,
  onOpenChange,
  type,
  restaurantId,
  cashOnHand,
  onSaved,
}: {
  open: boolean;
  onOpenChange: (open: boolean) => void;
  type: CashMovementTypeValue;
  restaurantId: number;
  cashOnHand: number | null;
  onSaved: () => void | Promise<void>;
}) {
  const isWithdrawal = type === CashMovementType.Withdrawal;
  const [amount, setAmount] = useState("");
  const [reason, setReason] = useState("");
  const [category, setCategory] = useState("");
  const [categories, setCategories] = useState<CashExpenseCategory[]>([]);
  const [newCategory, setNewCategory] = useState("");
  const [addingCategory, setAddingCategory] = useState(false);
  const [file, setFile] = useState<{ name: string; url: string } | null>(null);
  const [uploading, setUploading] = useState(false);
  const [saving, setSaving] = useState(false);
  const fileRef = useRef<HTMLInputElement>(null);

  // A fresh form every time it opens; the categories are read once per opening of a withdrawal.
  useEffect(() => {
    if (!open) return;
    setAmount("");
    setReason("");
    setCategory("");
    setNewCategory("");
    setFile(null);
    if (isWithdrawal) {
      getCashExpenseCategories()
        .then(setCategories)
        .catch(() => setCategories([]));
    }
  }, [open, isWithdrawal]);

  const addCategory = async () => {
    const name = newCategory.trim();
    if (!name) return;
    setAddingCategory(true);
    try {
      const created = await createCashExpenseCategory(name);
      setCategories((list) => [...list.filter((c) => c.id !== created.id), created].sort((a, b) => a.name.localeCompare(b.name, "az")));
      setCategory(created.name);
      setNewCategory("");
    } catch (e) {
      toast.error(e instanceof Error ? e.message : "Kateqoriya əlavə olunmadı.");
    } finally {
      setAddingCategory(false);
    }
  };

  const chosenCategory = categories.find((c) => c.name === category);

  const removeCategory = async () => {
    if (!chosenCategory || !await confirmDialog(`"${chosenCategory.name}" kateqoriyası silinsin?`)) return;
    try {
      await deleteCashExpenseCategory(chosenCategory.id);
      setCategories((list) => list.filter((c) => c.id !== chosenCategory.id));
      setCategory("");
    } catch (e) {
      toast.error(e instanceof Error ? e.message : "Kateqoriya silinmədi.");
    }
  };

  const pickFile = async (picked: File | undefined) => {
    if (!picked) return;
    setUploading(true);
    try {
      const url = await uploadCashAttachment(picked);
      setFile({ name: picked.name, url });
    } catch (e) {
      toast.error(e instanceof Error ? e.message : "Fayl yüklənmədi.");
    } finally {
      setUploading(false);
      if (fileRef.current) fileRef.current.value = "";
    }
  };

  const save = async () => {
    const value = Number(amount.replace(",", "."));
    if (!Number.isFinite(value) || value <= 0) {
      toast.error("Məbləğ düzgün deyil.");
      return;
    }
    setSaving(true);
    try {
      await createCashMovement({
        restaurantId,
        type,
        amount: value,
        reason: reason.trim() || null,
        category: isWithdrawal && category && category !== NEW_CATEGORY ? category : null,
        attachmentUrl: file?.url ?? null,
      });
      toast.success(isWithdrawal ? "Məxaric qeydə alındı." : "Mədaxil qeydə alındı.");
      onOpenChange(false);
      await onSaved();
    } catch (e) {
      toast.error(e instanceof Error ? e.message : "Yadda saxlanılmadı.");
    } finally {
      setSaving(false);
    }
  };

  const numeric = Number(amount.replace(",", "."));
  const overCash = isWithdrawal && cashOnHand != null && Number.isFinite(numeric) && numeric > cashOnHand;

  return (
    <Dialog open={open} onOpenChange={(o) => !saving && onOpenChange(o)}>
      <DialogContent className="sm:max-w-md">
        <DialogHeader className="space-y-3">
          <DialogTitle className="text-2xl">{isWithdrawal ? "Kassadan məxaric" : "Kassaya mədaxil"}</DialogTitle>
          <DialogDescription className="sr-only">Məbləği, səbəbi və istəsəniz sənədi əlavə edin.</DialogDescription>
          {cashOnHand != null && (
            <span className="inline-flex w-fit items-center gap-2 rounded-lg bg-emerald-100 px-3 py-1.5 text-sm font-medium text-emerald-900 dark:bg-emerald-950/60 dark:text-emerald-200">
              <Wallet className="h-4 w-4" />
              Cari Nağd Qalıq: <span className="tabular-nums">{azn(cashOnHand)}</span>
            </span>
          )}
        </DialogHeader>

        <div className="space-y-4">
          {isWithdrawal && (
            <div className="space-y-1.5">
              <Label>Xərc kateqoriyası</Label>
              <Select value={category} onValueChange={setCategory}>
                <SelectTrigger className="h-11! w-full">
                  <SelectValue placeholder="Seçin..." />
                </SelectTrigger>
                <SelectContent>
                  {categories.map((c) => (
                    <SelectItem key={c.id} value={c.name}>
                      {c.name}
                    </SelectItem>
                  ))}
                  {categories.length > 0 && <SelectSeparator />}
                  <SelectItem value={NEW_CATEGORY}>
                    <Plus className="h-4 w-4" />
                    Yeni kateqoriya
                  </SelectItem>
                </SelectContent>
              </Select>
              {chosenCategory && (
                <button
                  type="button"
                  className="text-xs text-muted-foreground underline-offset-2 hover:text-destructive hover:underline"
                  onClick={() => void removeCategory()}
                >
                  Kateqoriyanı sil
                </button>
              )}
              {category === NEW_CATEGORY && (
                <div className="flex gap-2">
                  <Input
                    autoFocus
                    value={newCategory}
                    onChange={(e) => setNewCategory(e.target.value)}
                    onKeyDown={(e) => e.key === "Enter" && void addCategory()}
                    placeholder="Kateqoriyanın adı"
                    maxLength={100}
                  />
                  <Button type="button" variant="outline" disabled={addingCategory || !newCategory.trim()} onClick={() => void addCategory()}>
                    {addingCategory ? <Loader2 className="h-4 w-4 animate-spin" /> : "Əlavə et"}
                  </Button>
                </div>
              )}
            </div>
          )}

          <div className="space-y-1.5">
            <Label htmlFor="mv-amount">Məbləğ</Label>
            <div className="relative">
              <Input
                id="mv-amount"
                inputMode="decimal"
                autoFocus={!isWithdrawal}
                className="h-11 pr-8 tabular-nums"
                value={amount}
                onChange={(e) => setAmount(e.target.value.replace(/[^\d.,]/g, ""))}
                placeholder="0.00"
              />
              <span className="pointer-events-none absolute right-3 top-1/2 -translate-y-1/2 text-sm text-muted-foreground">₼</span>
            </div>
            <div className="flex flex-wrap gap-2 pt-1">
              {QUICK_AMOUNTS.map((v) => (
                <button
                  key={v}
                  type="button"
                  onClick={() => setAmount(String(v))}
                  className={cn(
                    "rounded-full border px-4 py-1.5 text-sm font-medium tabular-nums transition-colors",
                    numeric === v
                      ? "border-primary bg-primary text-primary-foreground"
                      : "border-emerald-300 bg-emerald-50 text-emerald-900 hover:bg-emerald-100 dark:border-emerald-800 dark:bg-emerald-950/40 dark:text-emerald-200",
                  )}
                >
                  {v} ₼
                </button>
              ))}
            </div>
            {overCash && (
              <p className="text-xs text-amber-600">Məbləğ cari nağd qalıqdan çoxdur.</p>
            )}
          </div>

          <div className="space-y-1.5">
            <Label htmlFor="mv-reason">Səbəb</Label>
            <Input
              id="mv-reason"
              className="h-11"
              value={reason}
              onChange={(e) => setReason(e.target.value)}
              placeholder="Səbəbi daxil edin..."
            />
          </div>

          <input
            ref={fileRef}
            type="file"
            accept={ACCEPT}
            className="hidden"
            onChange={(e) => void pickFile(e.target.files?.[0])}
          />
          {file ? (
            <div className="flex items-center gap-2 rounded-lg border bg-muted/40 px-3 py-2.5 text-sm">
              <FileText className="h-4 w-4 shrink-0 text-muted-foreground" />
              <a href={file.url} target="_blank" rel="noreferrer" className="min-w-0 flex-1 truncate hover:underline">
                {file.name}
              </a>
              <Button variant="ghost" size="icon" className="h-7 w-7" title="Faylı götür" onClick={() => setFile(null)}>
                <X className="h-4 w-4" />
              </Button>
            </div>
          ) : (
            <button
              type="button"
              disabled={uploading}
              onClick={() => fileRef.current?.click()}
              className="flex w-full items-center justify-center gap-2 rounded-lg border border-dashed border-input px-3 py-3.5 text-sm text-foreground transition-colors hover:border-primary/60 hover:bg-muted/40 disabled:opacity-60"
            >
              {uploading ? <Loader2 className="h-5 w-5 animate-spin" /> : <CloudUpload className="h-5 w-5" />}
              {uploading ? "Yüklənir…" : "Sənəd / Qəbz əlavə et"}
            </button>
          )}
        </div>

        <div className="mt-2 flex justify-end gap-2">
          <Button variant="outline" onClick={() => onOpenChange(false)} disabled={saving}>
            Ləğv et
          </Button>
          <Button onClick={() => void save()} disabled={saving || uploading}>
            {saving ? "Saxlanılır…" : "Saxla"}
          </Button>
        </div>
      </DialogContent>
    </Dialog>
  );
}
