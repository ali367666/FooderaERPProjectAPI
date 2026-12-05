import { describe, expect, it } from "vitest";
import { readdirSync, readFileSync } from "node:fs";
import path from "node:path";

/**
 * Every `api.<verb>("/Path/...")` call in lib/services must hit a route that exists on the backend (same verb, same shape),
 * so a renamed or mistyped endpoint fails here instead of in production.
 */

const root = path.resolve(__dirname, "..");
const servicesDir = path.join(root, "lib", "services");
const controllersDir = path.resolve(root, "..", "src", "API", "Controllers");

type Route = { verb: string; segments: string[]; source: string };

const norm = (segment: string) => (/^\{.*\}$/.test(segment) ? "{}" : segment.toLowerCase());
const split = (p: string) =>
  p.split("?")[0].split("/").filter(Boolean).map(norm);

function backendRoutes(): Route[] {
  const routes: Route[] = [];
  for (const file of readdirSync(controllersDir).filter((f) => f.endsWith("Controller.cs"))) {
    const src = readFileSync(path.join(controllersDir, file), "utf8");
    const classMatch = /\[Route\("([^"]*)"\)\][\s\S]*?\bclass\s+(\w+)Controller\b/.exec(src);
    if (!classMatch) continue;
    const prefix = classMatch[1].replace("[controller]", classMatch[2]);
    const attr = /\[Http(Get|Post|Put|Delete|Patch)(?:\("([^"]*)"\))?[^\]]*\]/g;
    let m: RegExpExecArray | null;
    while ((m = attr.exec(src))) {
      const route = m[2] === undefined ? prefix : m[2].startsWith("/") || m[2].startsWith("~/") ? m[2].replace(/^~?\//, "") : `${prefix}/${m[2]}`;
      const segments = split(route);
      if (segments[0] === "api") segments.shift();
      routes.push({ verb: m[1].toLowerCase(), segments, source: file });
    }
  }
  return routes;
}

type Call = { verb: string; url: string; file: string };

function frontendCalls(): { calls: Call[]; dynamic: number } {
  const calls: Call[] = [];
  let dynamic = 0;
  const call = /\bapi\.(get|post|put|delete|patch)\s*(?:<[^()]*?>)?\s*\(\s*(`(?:\\.|[^`\\])*`|"[^"]*"|'[^']*')/g;
  const anyCall = /\bapi\.(get|post|put|delete|patch)\s*(?:<[^()]*?>)?\s*\(/g;
  for (const file of readdirSync(servicesDir).filter((f) => f.endsWith(".ts"))) {
    const src = readFileSync(path.join(servicesDir, file), "utf8");
    let found = 0;
    let m: RegExpExecArray | null;
    while ((m = call.exec(src))) {
      found++;
      const raw = m[2].slice(1, -1).replace(/\$\{[^}]*\}/g, "{}");
      calls.push({ verb: m[1], url: raw, file });
    }
    const total = [...src.matchAll(anyCall)].length;
    dynamic += total - found;
  }
  return { calls, dynamic };
}

const matches = (call: Call, route: Route) => {
  if (call.verb !== route.verb) return false;
  const segs = split(call.url);
  if (segs.length !== route.segments.length) return false;
  return segs.every((s, i) => s === route.segments[i] || s === "{}" || route.segments[i] === "{}");
};

describe("frontend calls match backend routes", () => {
  const routes = backendRoutes();
  const { calls, dynamic } = frontendCalls();

  it("finds the routes and the calls it is checking", () => {
    expect(routes.length).toBeGreaterThan(300);
    expect(calls.length).toBeGreaterThan(250);
    // URLs held in a variable cannot be checked statically; there should be few
    expect(dynamic).toBeLessThan(40);
  });

  it("every literal service URL exists on the backend", () => {
    const missing = calls
      .filter((c) => !c.url.startsWith("{}"))
      .filter((c) => !routes.some((r) => matches(c, r)))
      .map((c) => `${c.file}: ${c.verb.toUpperCase()} ${c.url}`);
    expect(missing).toEqual([]);
  });
});
