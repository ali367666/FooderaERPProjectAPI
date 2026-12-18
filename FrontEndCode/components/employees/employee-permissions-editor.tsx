"use client";

import { useEffect, useMemo, useState } from "react";
import {
  getPermissions,
  getRolePermissionIds,
  getUserPermissions,
  type PermissionDto,
} from "@/lib/services/role-permission-service";
import { isPermissionForMode, translateModuleLabel, translatePermissionLabel } from "@/lib/permission-translations";

export type PermissionChange = { grantedIds: number[]; revokedIds: number[] };

/**
 * One person's permissions: what the job title (role) gives is ticked already, and ticking or unticking a permission
 * changes it for this person only. The roles themselves stay as they are.
 */
export function EmployeePermissionsEditor({
  userId,
  roleId,
  storeMode,
  showAllModes,
  onChange,
}: {
  /** The account already linked to the employee; null for a new one (its roles are not known yet, so the job title is used). */
  userId: number | null;
  roleId: number | null;
  /** The company is a store: the same permissions are offered as on the role screen (restaurant ones or store ones). */
  storeMode: boolean;
  /** The platform SuperAdmin with no company picked sees every permission, as on the role screen. */
  showAllModes: boolean;
  /** The person's own difference from the roles, as it stands now. */
  onChange: (change: PermissionChange) => void;
}) {
  const [open, setOpen] = useState(false);
  const [loading, setLoading] = useState(false);
  const [loadError, setLoadError] = useState<string | null>(null);
  const [permissions, setPermissions] = useState<PermissionDto[]>([]);
  const [fromRoles, setFromRoles] = useState<Set<number>>(new Set());
  const [checked, setChecked] = useState<Set<number>>(new Set());
  const [loaded, setLoaded] = useState(false);
  const [search, setSearch] = useState("");

  useEffect(() => {
    if (!open || loaded) return;
    let cancelled = false;
    setLoading(true);
    setLoadError(null);
    (async () => {
      try {
        const all = await getPermissions();
        let role = new Set<number>();
        let ticked = new Set<number>();
        if (userId != null) {
          const mine = await getUserPermissions(userId);
          role = new Set(mine.rolePermissionIds);
          ticked = new Set(mine.rolePermissionIds.filter((id) => !mine.revokedIds.includes(id)));
          mine.grantedIds.forEach((id) => ticked.add(id));
        } else if (roleId != null) {
          role = new Set(await getRolePermissionIds(roleId));
          ticked = new Set(role);
        }
        if (cancelled) return;
        setPermissions(all.filter((p) => showAllModes || isPermissionForMode(p.module, storeMode, p.name)));
        setFromRoles(role);
        setChecked(ticked);
        setLoaded(true);
      } catch (err) {
        if (!cancelled) setLoadError(err instanceof Error ? err.message : "İcazələr yüklənmədi.");
      } finally {
        if (!cancelled) setLoading(false);
      }
    })();
    return () => {
      cancelled = true;
    };
  }, [open, loaded, userId, roleId, storeMode, showAllModes]);

  const shownIds = useMemo(() => new Set(permissions.map((p) => p.id)), [permissions]);

  const emit = (next: Set<number>) => {
    // Only what is shown here counts; the rest of the permissions is not touched by this section.
    const grantedIds = [...next].filter((id) => shownIds.has(id) && !fromRoles.has(id));
    const revokedIds = [...fromRoles].filter((id) => shownIds.has(id) && !next.has(id));
    onChange({ grantedIds, revokedIds });
  };

  const toggle = (id: number) => {
    const next = new Set(checked);
    if (next.has(id)) next.delete(id);
    else next.add(id);
    setChecked(next);
    emit(next);
  };

  const backToRole = () => {
    const next = new Set([...fromRoles].filter((id) => shownIds.has(id)));
    // Permissions that are not shown stay as they were.
    checked.forEach((id) => {
      if (!shownIds.has(id)) next.add(id);
    });
    setChecked(next);
    onChange({ grantedIds: [], revokedIds: [] });
  };

  const groups = useMemo(() => {
    const byModule = new Map<string, PermissionDto[]>();
    const term = search.trim().toLowerCase();
    for (const p of permissions) {
      const label = translatePermissionLabel(p.name, p.displayName || `${p.module}.${p.action}`, storeMode);
      if (term && !`${label} ${p.name} ${translateModuleLabel(p.module, storeMode)}`.toLowerCase().includes(term)) continue;
      const list = byModule.get(p.module) ?? [];
      list.push(p);
      byModule.set(p.module, list);
    }
    return [...byModule.entries()].sort(([a], [b]) =>
      translateModuleLabel(a, storeMode).localeCompare(translateModuleLabel(b, storeMode), "az"),
    );
  }, [permissions, search, storeMode]);

  const own = loaded
    ? permissions.filter((p) => checked.has(p.id) !== fromRoles.has(p.id)).length
    : 0;

  return (
    <div className="rounded-md border p-3 md:col-span-2">
      <button
        type="button"
        className="flex w-full items-center justify-between text-left text-sm font-medium"
        onClick={() => setOpen((v) => !v)}
        aria-expanded={open}
      >
        <span>
          Fərdi icazələr{own > 0 ? ` (${own} dəyişiklik)` : ""}
        </span>
        <span className="text-xs text-muted-foreground">{open ? "Gizlət" : "Aç"}</span>
      </button>

      {open && (
        <div className="mt-3 space-y-3">
          <p className="text-xs text-muted-foreground">
            Vəzifənin icazələri işarələnib. Burada işarəni dəyişsəniz, yalnız bu işçi üçün dəyişir; vəzifənin özü və digər işçilər dəyişmir.
          </p>

          {loading && <p className="text-sm text-muted-foreground">Yüklənir...</p>}
          {loadError && <p className="text-sm text-destructive">{loadError}</p>}
          {!loading && !loadError && userId == null && roleId == null && (
            <p className="text-sm text-muted-foreground">Əvvəlcə vəzifəni seçin.</p>
          )}

          {loaded && (
            <>
              <div className="flex flex-wrap items-center gap-3">
                <input
                  type="search"
                  value={search}
                  onChange={(e) => setSearch(e.target.value)}
                  placeholder="İcazə axtar..."
                  className="h-9 w-56 rounded-md border border-input bg-background px-3 text-sm"
                />
                <button type="button" className="text-xs underline" onClick={backToRole} disabled={own === 0}>
                  Vəzifənin icazələrinə qaytar
                </button>
                <span className="text-xs text-muted-foreground">{permissions.length} icazə</span>
              </div>
              {groups.length === 0 && <p className="text-sm text-muted-foreground">Heç nə tapılmadı.</p>}
              <div className="space-y-3">
                {groups.map(([module, list]) => (
                  <div key={module}>
                    <div className="mb-1 text-xs font-semibold uppercase text-muted-foreground">{translateModuleLabel(module, storeMode)}</div>
                    <div className="grid grid-cols-1 gap-1 md:grid-cols-2">
                      {list.map((p) => {
                        const isOn = checked.has(p.id);
                        const inRole = fromRoles.has(p.id);
                        return (
                          <label key={p.id} className="flex items-center gap-2 text-sm">
                            <input type="checkbox" checked={isOn} onChange={() => toggle(p.id)} />
                            <span>{translatePermissionLabel(p.name, p.displayName || `${p.module}.${p.action}`, storeMode)}</span>
                            {isOn && !inRole && <span className="text-xs text-green-600">əlavə</span>}
                            {!isOn && inRole && <span className="text-xs text-red-600">götürülüb</span>}
                          </label>
                        );
                      })}
                    </div>
                  </div>
                ))}
              </div>
            </>
          )}
        </div>
      )}
    </div>
  );
}
