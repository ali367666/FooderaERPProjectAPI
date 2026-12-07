import { readFileSync } from "node:fs";
import path from "node:path";
import { describe, expect, it } from "vitest";
import { navGroups } from "@/lib/constants";
import { STORE_ROLE_TEMPLATES } from "@/lib/store/role-templates";

/** A permission the menu or a role template asks for must exist on the backend, or the page is hidden for everyone but the SuperAdmin. */
const source = readFileSync(path.resolve(__dirname, "..", "..", "src", "Domain", "Constants", "AppPermissions.cs"), "utf8");
const backend = new Set([...source.matchAll(/=\s*"([A-Za-z]+(?:\.[A-Za-z]+)+)"/g)].map((m) => m[1]));

describe("permission names", () => {
  it("reads the backend list", () => {
    expect(backend.size).toBeGreaterThan(50);
    expect(backend.has("StoreSale.View")).toBe(true);
  });
  it("every menu entry's permission exists on the backend", () => {
    const missing = navGroups.flatMap((g) => g.items).filter((i) => i.permission && !backend.has(i.permission)).map((i) => `${i.href}: ${i.permission}`);
    expect(missing).toEqual([]);
  });
  it("every permission of a store role template exists on the backend", () => {
    const missing = STORE_ROLE_TEMPLATES.flatMap((t) => t.permissions.filter((p) => !backend.has(p)).map((p) => `${t.key}: ${p}`));
    expect(missing).toEqual([]);
  });
  it("a template lists no permission twice and has a unique key", () => {
    for (const t of STORE_ROLE_TEMPLATES) expect(new Set(t.permissions).size, t.key).toBe(t.permissions.length);
    expect(new Set(STORE_ROLE_TEMPLATES.map((t) => t.key)).size).toBe(STORE_ROLE_TEMPLATES.length);
  });
  it("the branch manager template contains everything the cashier has", () => {
    const cashier = STORE_ROLE_TEMPLATES.find((t) => t.key === "cashier")!;
    const manager = STORE_ROLE_TEMPLATES.find((t) => t.key === "branch-manager")!;
    expect(cashier.permissions.filter((p) => !manager.permissions.includes(p))).toEqual([]);
  });
});

import { readdirSync, statSync } from "node:fs";

function sourceFiles(dir: string): string[] {
  return readdirSync(dir).flatMap((name) => {
    if (name === "node_modules" || name === ".next" || name === "tests") return [];
    const full = path.join(dir, name);
    return statSync(full).isDirectory() ? sourceFiles(full) : /\.(ts|tsx)$/.test(name) ? [full] : [];
  });
}

describe("permission checks written in the code", () => {
  it("every literal given to hasPermission / useHasPermission exists on the backend", () => {
    const root = path.resolve(__dirname, "..");
    const call = /\b(?:hasPermission|useHasPermission|can)\(\s*["']([A-Za-z]+(?:\.[A-Za-z]+)+)["']/g;
    const missing: string[] = [];
    let checked = 0;
    for (const file of ["app", "components", "lib", "hooks", "contexts"].flatMap((d) => sourceFiles(path.join(root, d)))) {
      for (const m of readFileSync(file, "utf8").matchAll(call)) {
        checked++;
        if (!backend.has(m[1])) missing.push(`${path.relative(root, file)}: ${m[1]}`);
      }
    }
    expect(checked).toBeGreaterThan(20);
    expect(missing).toEqual([]);
  });
});
