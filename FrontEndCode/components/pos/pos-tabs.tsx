"use client";

import { useLayoutEffect, useRef, useState, type ComponentType } from "react";
import Link from "next/link";
import { ChevronDown, MoreHorizontal } from "lucide-react";
import { DropdownMenu, DropdownMenuContent, DropdownMenuItem, DropdownMenuTrigger } from "@/components/ui/dropdown-menu";
import { cn } from "@/lib/utils";

export type PosTab = { href: string; label: string; icon: ComponentType<{ className?: string }> };

const GAP = 4; // gap-1

const tabClass = (active: boolean) =>
  cn(
    "flex shrink-0 items-center gap-2 whitespace-nowrap rounded-md px-3 py-2 text-sm font-medium transition-colors",
    active ? "bg-primary text-primary-foreground" : "text-muted-foreground hover:bg-muted",
  );

/**
 * The POS section tabs on one line: as many as the screen holds are shown, the rest open from "Digər".
 * The bar never scrolls sideways and never wraps onto a second line.
 */
export function PosTabs({ tabs, isActive }: { tabs: PosTab[]; isActive: (href: string) => boolean }) {
  const navRef = useRef<HTMLElement>(null);
  const measureRef = useRef<HTMLDivElement>(null);
  const [visibleCount, setVisibleCount] = useState(tabs.length);

  useLayoutEffect(() => {
    const nav = navRef.current;
    const measure = measureRef.current;
    if (!nav || !measure) return;
    const recount = () => {
      const style = getComputedStyle(nav);
      const available = nav.clientWidth - parseFloat(style.paddingLeft) - parseFloat(style.paddingRight);
      const children = Array.from(measure.children) as HTMLElement[];
      const moreWidth = children[children.length - 1]?.offsetWidth ?? 0;
      const widths = children.slice(0, -1).map((c) => c.offsetWidth);
      const total = widths.reduce((sum, w, i) => sum + w + (i > 0 ? GAP : 0), 0);
      if (total <= available) {
        setVisibleCount(widths.length);
        return;
      }
      let used = moreWidth;
      let count = 0;
      for (const w of widths) {
        if (used + GAP + w > available) break;
        used += GAP + w;
        count++;
      }
      setVisibleCount(count);
    };
    recount();
    if (typeof ResizeObserver === "undefined") return;
    const observer = new ResizeObserver(recount);
    observer.observe(nav);
    return () => observer.disconnect();
  }, [tabs]);

  const shown = tabs.slice(0, visibleCount);
  const hidden = tabs.slice(visibleCount);
  const hiddenActive = hidden.some((t) => isActive(t.href));

  return (
    <nav ref={navRef} className="relative flex shrink-0 gap-1 overflow-hidden border-b bg-background px-3 py-2">
      {/* Every tab, laid out off-screen, only to measure how wide each one is. */}
      <div ref={measureRef} aria-hidden className="pointer-events-none invisible absolute left-0 top-0 flex gap-1">
        {tabs.map((tab) => (
          <span key={tab.href} className={tabClass(false)}>
            <tab.icon className="h-4 w-4" />
            {tab.label}
          </span>
        ))}
        <span className={tabClass(false)}>
          <MoreHorizontal className="h-4 w-4" />
          Digər
          <ChevronDown className="h-4 w-4" />
        </span>
      </div>

      {shown.map((tab) => (
        <Link key={tab.href} href={tab.href} className={tabClass(isActive(tab.href))}>
          <tab.icon className="h-4 w-4" />
          {tab.label}
        </Link>
      ))}

      {hidden.length > 0 && (
        <DropdownMenu>
          <DropdownMenuTrigger className={tabClass(hiddenActive)}>
            <MoreHorizontal className="h-4 w-4" />
            Digər
            <ChevronDown className="h-4 w-4" />
          </DropdownMenuTrigger>
          <DropdownMenuContent align="end" className="min-w-52">
            {hidden.map((tab) => (
              <DropdownMenuItem key={tab.href} asChild className={cn("gap-2 py-2.5 text-sm", isActive(tab.href) && "bg-primary text-primary-foreground focus:bg-primary/90 focus:text-primary-foreground")}>
                <Link href={tab.href}>
                  <tab.icon className={cn("h-4 w-4", isActive(tab.href) && "text-primary-foreground")} />
                  {tab.label}
                </Link>
              </DropdownMenuItem>
            ))}
          </DropdownMenuContent>
        </DropdownMenu>
      )}
    </nav>
  );
}
