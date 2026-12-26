"use client";

import Link from "next/link";
import { usePathname, useRouter } from "next/navigation";
import { useEffect, useMemo, useRef, useState } from "react";
import {
  ChevronDown,
  Menu,
  PanelLeftClose,
  PanelLeftOpen,
  Pin,
  PinOff,
  Search,
  X,
} from "lucide-react";
import { cn } from "@/lib/utils";
import { LogoutButton } from "@/components/logout-button";
import { SidebarModeSwitch } from "@/components/sidebar-mode-switch";
import { PAGE_SEARCH_INDEX } from "@/lib/search-index.generated";
import { matchesAllWords, searchWords } from "@/lib/search-text";
import { searchData, type GlobalSearchResult } from "@/lib/services/global-search-service";
import { useKeepScroll } from "@/hooks/use-keep-scroll";
import { useSelectedCompany } from "@/contexts/selected-company-context";
import { useMyProfile } from "@/contexts/my-profile-context";
import { findActiveHref, useSideMenuNav, type SideMenuPage, type SideMenuSection } from "./use-side-menu-nav";
import { sectionPinKey, usePinnedPages } from "./use-pinned-pages";

type NewSideMenuProps = {
  /** Desktop only: the panel is folded to a narrow strip of icons. The mobile drawer is always full. */
  collapsed: boolean;
  onCollapsedChange: (collapsed: boolean) => void;
};

/** The accordion side menu, with the user's pinned pages on top. The old menu is components/app-sidebar.tsx. */
export function NewSideMenu({ collapsed: foldedSetting, onCollapsedChange }: NewSideMenuProps) {
  // A folded panel opens while the mouse is over it (desktop only) and folds again when the mouse leaves.
  const [peek, setPeek] = useState(false);
  const peekTimer = useRef<number | undefined>(undefined);
  const collapsed = foldedSetting && !peek;
  const startPeek = () => {
    if (!foldedSetting || !window.matchMedia("(min-width: 1024px) and (hover: hover)").matches) return;
    window.clearTimeout(peekTimer.current);
    // A short delay, so merely crossing the strip on the way somewhere does not open it.
    peekTimer.current = window.setTimeout(() => setPeek(true), 150);
  };
  const endPeek = () => {
    window.clearTimeout(peekTimer.current);
    setPeek(false);
  };
  useEffect(() => () => window.clearTimeout(peekTimer.current), []);

  const pathname = usePathname();
  const router = useRouter();
  // Only the phone layout reads this: there the menu covers the page, so it waits to be asked for.
  const [isOpen, setIsOpen] = useState(false);
  const navRef = useRef<HTMLElement>(null);
  useKeepScroll(navRef, pathname, "sidebar:scroll");

  const { sections, allowedPages, isSuperAdmin, isStoreMode, brandingReady } = useSideMenuNav();
  const { profile } = useMyProfile();
  const brandName = isSuperAdmin ? "Integra" : profile?.companyName ?? "";
  const { selectedCompanyId } = useSelectedCompany();

  const activeHref = useMemo(() => findActiveHref(pathname, allowedPages.keys()), [pathname, allowedPages]);
  const activeSectionId = useMemo(
    () => sections.find((s) => s.items.some((i) => i.href === activeHref))?.id ?? null,
    [sections, activeHref],
  );

  // Open sections. The one holding the open page opens by itself; the others stay as the user left them.
  const [openIds, setOpenIds] = useState<Set<string>>(() => new Set());
  useEffect(() => {
    if (!activeSectionId) return;
    setOpenIds((prev) => (prev.has(activeSectionId) ? prev : new Set(prev).add(activeSectionId)));
  }, [activeSectionId]);
  const toggleSection = (id: string) =>
    setOpenIds((prev) => {
      const next = new Set(prev);
      if (next.has(id)) next.delete(id);
      else next.add(id);
      return next;
    });

  // Pins belong to the user; only pages the user may open now are shown (a lost permission hides the pin).
  const { pinned, togglePin, canPin } = usePinnedPages(profile?.id ?? null);
  const pinnedSet = useMemo(() => new Set(pinned), [pinned]);
  const pinnedPages = useMemo(
    () => pinned.flatMap((href) => allowedPages.get(href) ?? []),
    [pinned, allowedPages],
  );
  // Whole sections pinned by their heading: shown on top with every page of theirs the user may open now.
  const pinnedSections = useMemo(
    () => pinned.flatMap((key) => sections.filter((s) => sectionPinKey(s.id) === key)),
    [pinned, sections],
  );
  // A pinned section on top starts open (that is what it is pinned for); the user may still close it.
  const [closedPinnedIds, setClosedPinnedIds] = useState<Set<string>>(() => new Set());
  const togglePinnedSection = (id: string) =>
    setClosedPinnedIds((prev) => {
      const next = new Set(prev);
      if (next.has(id)) next.delete(id);
      else next.add(id);
      return next;
    });

  // The search looks at the page names AND at the words written inside every page.
  const [query, setQuery] = useState("");
  const searchRef = useRef<HTMLInputElement>(null);
  const words = useMemo(() => searchWords(query), [query]);
  const [dataResults, setDataResults] = useState<GlobalSearchResult[]>([]);
  useEffect(() => {
    const term = query.trim();
    if (words.length === 0 || term.length < 2) {
      setDataResults([]);
      return;
    }
    let cancelled = false;
    const timer = window.setTimeout(() => {
      searchData(term, selectedCompanyId)
        .then((rows) => !cancelled && setDataResults(rows))
        .catch(() => !cancelled && setDataResults([]));
    }, 300);
    return () => {
      cancelled = true;
      window.clearTimeout(timer);
    };
  }, [query, words, selectedCompanyId]);

  const searchResults = useMemo(() => {
    if (words.length === 0) return [];
    const results: { href: string; title: string; group: string; titleMatch: boolean; phrases: string[] }[] = [];
    for (const page of allowedPages.values()) {
      const titleMatch = matchesAllWords(`${page.label} ${page.groupTitle}`, words);
      const phrases = (PAGE_SEARCH_INDEX[page.href] ?? []).filter((p) => matchesAllWords(p, words));
      if (titleMatch || phrases.length > 0) {
        results.push({ href: page.href, title: page.label, group: page.groupTitle, titleMatch, phrases: phrases.slice(0, 3) });
      }
    }
    // Pages whose name matches come first.
    return results.sort((a, b) => Number(b.titleMatch) - Number(a.titleMatch));
  }, [words, allowedPages]);

  const closeDrawer = () => setIsOpen(false);
  const clearSearch = () => {
    setIsOpen(false);
    setQuery("");
  };

  return (
    <>
      {/* Mobile Toggle */}
      <button
        onClick={() => setIsOpen(!isOpen)}
        className="fixed top-4 left-4 z-50 rounded-md bg-primary p-2 text-primary-foreground lg:hidden"
        aria-label={isOpen ? "Menyunu bağla" : "Menyunu aç"}
      >
        {isOpen ? <X size={20} /> : <Menu size={20} />}
      </button>

      <aside
        className={cn(
          "fixed left-0 top-0 z-40 flex h-screen w-64 flex-col border-r border-sidebar-border bg-sidebar transition-all duration-300",
          collapsed && "lg:w-20",
          peek && "lg:shadow-2xl",
          !isOpen && "-translate-x-full lg:translate-x-0",
        )}
        onMouseEnter={startPeek}
        onMouseLeave={endPeek}
      >
        {/* Logo */}
        <div
          className={cn(
            "flex flex-shrink-0 items-center gap-2 border-b border-sidebar-border px-5 py-5",
            collapsed && "lg:px-5 lg:py-4",
          )}
        >
          <Link href="/dashboard" className="flex min-w-0 flex-1 items-center gap-3" title={brandName}>
            <div className="flex h-10 w-10 shrink-0 items-center justify-center rounded-xl bg-white shadow-sm">
              <img src="/logo-mark.png" alt="" className="h-8 w-8" />
            </div>
            <div className={cn("flex min-w-0 flex-col", collapsed && "lg:hidden")}>
              <span className="line-clamp-2 break-words text-lg font-bold leading-tight text-sidebar-foreground" title={brandName}>
                {brandName}
              </span>
              {isSuperAdmin && <span className="text-xs text-sidebar-foreground/60">ERP</span>}
            </div>
          </Link>
          {/* Fold / keep open (desktop only; the mobile drawer has its own toggle) */}
          <button
            type="button"
            onClick={() => {
              setQuery("");
              endPeek();
              onCollapsedChange(!foldedSetting);
            }}
            className={cn(
              "-mr-2 hidden shrink-0 rounded-md p-2 text-sidebar-foreground/70 hover:bg-sidebar-accent/20 hover:text-sidebar-foreground lg:block",
              collapsed && "lg:hidden",
            )}
            aria-label={foldedSetting ? "Paneli açıq saxla" : "Paneli yığ"}
            title={foldedSetting ? "Paneli açıq saxla" : "Paneli yığ"}
          >
            {foldedSetting ? <PanelLeftOpen size={18} /> : <PanelLeftClose size={18} />}
          </button>
        </div>

        {/* Folded panel: the search icon unfolds it */}
        {collapsed && (
          <button
            type="button"
            onClick={() => {
              onCollapsedChange(false);
              window.setTimeout(() => searchRef.current?.focus(), 50);
            }}
            className="mx-auto mt-4 hidden shrink-0 rounded-md p-3 text-sidebar-foreground/70 hover:bg-sidebar-accent/20 hover:text-sidebar-foreground lg:block"
            aria-label="Axtarış"
            title="Axtarış"
          >
            <Search size={20} />
          </button>
        )}

        {/* Search */}
        <div className={cn("flex-shrink-0 px-4 pt-4", collapsed && "lg:hidden")}>
          <div className="relative">
            <Search size={16} className="pointer-events-none absolute left-3 top-1/2 -translate-y-1/2 text-sidebar-foreground/60" />
            <input
              ref={searchRef}
              type="search"
              value={query}
              onChange={(e) => setQuery(e.target.value)}
              onKeyDown={(e) => {
                if (e.key === "Escape") setQuery("");
                if (e.key === "Enter" && searchResults[0]) {
                  router.push(`${searchResults[0].href}?find=${encodeURIComponent(query.trim())}`);
                }
              }}
              placeholder="Menyuda və səhifələrdə axtar…"
              className="h-9 w-full rounded-lg border border-sidebar-border bg-sidebar-accent/10 pl-9 pr-8 text-sm text-sidebar-foreground placeholder:text-sidebar-foreground/50 focus:outline-none focus:ring-1 focus:ring-sidebar-primary [&::-webkit-search-cancel-button]:hidden"
            />
            {query && (
              <button
                type="button"
                onClick={() => setQuery("")}
                className="absolute right-2 top-1/2 -translate-y-1/2 text-sidebar-foreground/60 hover:text-sidebar-foreground"
                aria-label="Axtarışı təmizlə"
              >
                <X size={14} />
              </button>
            )}
          </div>
        </div>

        {isSuperAdmin && brandingReady && <SidebarModeSwitch isStoreMode={isStoreMode} collapsed={collapsed} />}

        <nav
          ref={navRef}
          aria-label="Əsas menyu"
          className={cn(
            "flex-1 overflow-y-auto px-3 py-4 [scrollbar-color:rgb(255_255_255/0.22)_transparent] [scrollbar-width:thin]",
            "[&::-webkit-scrollbar]:w-1.5 [&::-webkit-scrollbar-thumb]:rounded-full [&::-webkit-scrollbar-thumb]:bg-white/20 [&::-webkit-scrollbar-track]:bg-transparent",
            collapsed && "lg:px-2",
          )}
        >
          {words.length > 0 ? (
            <div className="space-y-1">
              {searchResults.length === 0 && dataResults.length === 0 && (
                <p className="px-3 py-3 text-sm text-sidebar-foreground/60">Heç nə tapılmadı.</p>
              )}
              {searchResults.map((r) => (
                <Link
                  key={r.href}
                  href={`${r.href}?find=${encodeURIComponent(query.trim())}`}
                  onClick={clearSearch}
                  className="block rounded-lg px-3 py-2.5 text-sm text-sidebar-foreground hover:bg-sidebar-accent/15"
                >
                  <span className="block font-medium">{r.title}</span>
                  <span className="block text-[11px] uppercase tracking-wide text-sidebar-foreground/50">{r.group}</span>
                  {r.phrases.map((p) => (
                    <span key={p} className="mt-0.5 block truncate text-xs text-sidebar-foreground/70" title={p}>
                      {p}
                    </span>
                  ))}
                </Link>
              ))}
              {dataResults.length > 0 && (
                <>
                  <h3 className="px-3 pb-1 pt-4 text-xs font-semibold uppercase tracking-wider text-sidebar-foreground/60">
                    Məlumatlar
                  </h3>
                  {dataResults.map((r) => (
                    <Link
                      key={`${r.kind}-${r.title}-${r.subtitle ?? ""}`}
                      href={`${r.href}?find=${encodeURIComponent(r.title)}`}
                      onClick={clearSearch}
                      className="block rounded-lg px-3 py-2.5 text-sm text-sidebar-foreground hover:bg-sidebar-accent/15"
                    >
                      <span className="block truncate font-medium" title={r.title}>{r.title}</span>
                      <span className="block truncate text-[11px] uppercase tracking-wide text-sidebar-foreground/50">
                        {r.kind}
                        {r.subtitle ? ` · ${r.subtitle}` : ""}
                      </span>
                    </Link>
                  ))}
                </>
              )}
            </div>
          ) : (
            <>
              {(pinnedPages.length > 0 || pinnedSections.length > 0) && (
                <section aria-label="Pinlənmişlər" className="mb-3 border-b border-sidebar-border pb-3">
                  <h3
                    className={cn(
                      "flex items-center gap-1.5 px-2.5 pb-1.5 text-[11px] font-semibold uppercase tracking-wider text-sidebar-foreground/55",
                      collapsed && "lg:hidden",
                    )}
                  >
                    <Pin size={12} className="text-sidebar-primary" />
                    Pinlənmişlər
                  </h3>
                  {pinnedSections.length > 0 && (
                    <div className={cn("space-y-1", pinnedPages.length > 0 && "mb-1.5")}>
                      {pinnedSections.map((section) => (
                        <AccordionSection
                          key={section.id}
                          section={section}
                          panelId={`side-menu-pinned-${section.id}`}
                          open={!closedPinnedIds.has(section.id)}
                          holdsActive={section.id === activeSectionId}
                          collapsed={collapsed}
                          pinned
                          canPin={canPin}
                          onPin={() => togglePin(sectionPinKey(section.id))}
                          onToggle={() => {
                            if (collapsed) {
                              onCollapsedChange(false);
                              setClosedPinnedIds((prev) => {
                                const next = new Set(prev);
                                next.delete(section.id);
                                return next;
                              });
                              return;
                            }
                            togglePinnedSection(section.id);
                          }}
                        >
                          {section.items.map((page) => (
                            <MenuLink
                              key={page.href}
                              page={page}
                              active={page.href === activeHref}
                              collapsed={false}
                              pinned={pinnedSet.has(page.href)}
                              canPin={canPin}
                              onPin={togglePin}
                              onNavigate={closeDrawer}
                            />
                          ))}
                        </AccordionSection>
                      ))}
                    </div>
                  )}
                  {pinnedPages.length > 0 && (
                    <ul className="space-y-0.5">
                      {pinnedPages.map((page) => (
                        <MenuLink
                          key={page.href}
                          page={page}
                          active={page.href === activeHref}
                          collapsed={collapsed}
                          pinned
                          canPin={canPin}
                          onPin={togglePin}
                          onNavigate={closeDrawer}
                        />
                      ))}
                    </ul>
                  )}
                </section>
              )}

              <div className="space-y-1">
                {sections.map((section) => (
                  <AccordionSection
                    key={section.id}
                    section={section}
                    open={openIds.has(section.id)}
                    holdsActive={section.id === activeSectionId}
                    collapsed={collapsed}
                    pinned={pinnedSet.has(sectionPinKey(section.id))}
                    canPin={canPin}
                    onPin={() => togglePin(sectionPinKey(section.id))}
                    onToggle={() => {
                      if (collapsed) {
                        // The folded strip shows only the sections' icons: opening one unfolds the panel at it.
                        onCollapsedChange(false);
                        setOpenIds((prev) => new Set(prev).add(section.id));
                        return;
                      }
                      toggleSection(section.id);
                    }}
                  >
                    {section.items.map((page) => (
                      <MenuLink
                        key={page.href}
                        page={page}
                        active={page.href === activeHref}
                        collapsed={false}
                        pinned={pinnedSet.has(page.href)}
                        canPin={canPin}
                        onPin={togglePin}
                        onNavigate={closeDrawer}
                      />
                    ))}
                  </AccordionSection>
                ))}
              </div>
            </>
          )}
        </nav>

        {/* Footer */}
        <div className={cn("mt-auto border-t border-sidebar-border p-4", collapsed && "lg:px-2")}>
          <LogoutButton collapsed={collapsed} />
          <p className={cn("mt-2 min-w-0 text-xs text-sidebar-foreground/60", collapsed && "lg:hidden")}>
            © {new Date().getFullYear()} {isSuperAdmin ? "Integra ERP" : brandName}
          </p>
        </div>
      </aside>

      {/* Mobile Overlay */}
      {isOpen && <div className="fixed inset-0 z-30 bg-black/50 lg:hidden" onClick={closeDrawer} />}
    </>
  );
}

/** How long the scroll follows an opening section: a little over its 200 ms height animation. */
const FOLLOW_OPENING_MS = 350;

/** Scrolls the menu just enough to show the whole section; a section taller than the menu stops with its heading on top. */
function revealSection(el: HTMLElement) {
  const nav = el.closest("nav");
  if (!nav) return;
  const gap = 8;
  const box = el.getBoundingClientRect();
  const view = nav.getBoundingClientRect();
  const below = box.bottom + gap - view.bottom;
  const roomAbove = box.top - gap - view.top;
  const move = Math.min(below, roomAbove);
  if (move > 0) nav.scrollTop += move;
}

function AccordionSection({
  section,
  panelId = `side-menu-section-${section.id}`,
  open,
  holdsActive,
  collapsed,
  pinned,
  canPin,
  onPin,
  onToggle,
  children,
}: {
  section: SideMenuSection;
  /** The pinned copy on top needs an id of its own. */
  panelId?: string;
  open: boolean;
  holdsActive: boolean;
  collapsed: boolean;
  pinned: boolean;
  canPin: boolean;
  onPin: () => void;
  onToggle: () => void;
  children: React.ReactNode;
}) {
  const Icon = section.icon;
  // On the folded strip only the icon is shown, and the section's pages stay closed.
  const expanded = open && !collapsed;
  // Only a section the user opened is scrolled to; one that opens with its page leaves the scroll where it was.
  const rootRef = useRef<HTMLDivElement>(null);
  const openedByUser = useRef(false);
  useEffect(() => {
    if (!expanded || !openedByUser.current) return;
    openedByUser.current = false;
    const start = performance.now();
    let frame = 0;
    const follow = () => {
      if (rootRef.current) revealSection(rootRef.current);
      if (performance.now() - start < FOLLOW_OPENING_MS) frame = requestAnimationFrame(follow);
    };
    frame = requestAnimationFrame(follow);
    return () => cancelAnimationFrame(frame);
  }, [expanded]);
  const pinLabel = pinned ? `${section.title}: başlığı pindən çıxar` : `${section.title}: başlığı pinlə`;
  return (
    <div ref={rootRef}>
      <div className="group/section relative">
        <button
          type="button"
          onClick={() => {
            openedByUser.current = !expanded;
            onToggle();
          }}
          aria-expanded={expanded}
          aria-controls={panelId}
          title={collapsed ? section.title : undefined}
          className={cn(
            "group flex w-full items-center gap-3 rounded-lg px-2 py-1.5 text-left text-sm font-semibold transition-colors",
            "focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-sidebar-ring",
            holdsActive ? "text-sidebar-foreground" : "text-sidebar-foreground/80 hover:text-sidebar-foreground",
            "hover:bg-sidebar-accent/10",
            collapsed && "lg:justify-center lg:px-0",
          )}
        >
          <span
            className={cn(
              "flex h-8 w-8 shrink-0 items-center justify-center rounded-lg transition-colors",
              holdsActive
                ? "bg-sidebar-primary/20 text-sidebar-primary"
                : "bg-sidebar-foreground/[0.06] text-sidebar-foreground/75 group-hover:text-sidebar-foreground",
            )}
          >
            <Icon size={17} />
          </span>
          <span className={cn("min-w-0 flex-1 truncate", canPin && "pr-7", collapsed && "lg:sr-only")}>{section.title}</span>
          <ChevronDown
            size={16}
            aria-hidden
            className={cn(
              "shrink-0 text-sidebar-foreground/45 transition-transform duration-200",
              expanded && "rotate-180",
              collapsed && "lg:hidden",
            )}
          />
        </button>
        {/* The whole section can be pinned by its heading, like a page; the button sits just left of the arrow. */}
        {canPin && (
          <button
            type="button"
            onClick={onPin}
            aria-label={pinLabel}
            aria-pressed={pinned}
            title={pinned ? "Başlığı pindən çıxar" : "Başlığı pinlə"}
            className={cn(
              "absolute right-7 top-1/2 flex h-6 w-6 -translate-y-1/2 items-center justify-center rounded-md transition-opacity",
              "text-sidebar-foreground/70 hover:bg-sidebar-accent/20 hover:text-sidebar-foreground",
              "focus-visible:opacity-100 focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-sidebar-ring",
              pinned ? "opacity-60 group-hover/section:opacity-100" : "opacity-0 group-hover/section:opacity-100",
              collapsed && "lg:hidden",
            )}
          >
            {pinned ? (
              <>
                <Pin size={13} className="fill-current group-hover/section:hidden" />
                <PinOff size={13} className="hidden group-hover/section:block" />
              </>
            ) : (
              <Pin size={13} />
            )}
          </button>
        )}
      </div>
      {/* Height animates through the grid row (0fr ↔ 1fr), so no height has to be measured. */}
      <div
        id={panelId}
        inert={!expanded}
        className={cn(
          "grid transition-[grid-template-rows,opacity] duration-200 ease-out",
          expanded ? "grid-rows-[1fr] opacity-100" : "grid-rows-[0fr] opacity-0",
        )}
      >
        <div className="overflow-hidden">
          <ul className="my-1 ml-[1.5rem] space-y-0.5 border-l border-sidebar-border pl-2">{children}</ul>
        </div>
      </div>
    </div>
  );
}

function MenuLink({
  page,
  active,
  collapsed,
  pinned,
  canPin,
  onPin,
  onNavigate,
}: {
  page: SideMenuPage;
  active: boolean;
  collapsed: boolean;
  pinned: boolean;
  canPin: boolean;
  onPin: (href: string) => void;
  onNavigate: () => void;
}) {
  const Icon = page.icon;
  const pinLabel = pinned ? `${page.label}: pindən çıxar` : `${page.label}: pinlə`;
  return (
    <li className="group/item relative">
      <Link
        href={page.href}
        aria-current={active ? "page" : undefined}
        onClick={onNavigate}
        title={collapsed ? page.label : undefined}
        className={cn(
          "flex items-center gap-2.5 rounded-lg py-2 pl-2.5 text-[13px] font-medium transition-colors",
          canPin ? "pr-9" : "pr-2.5",
          "focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-sidebar-ring",
          active
            ? "bg-sidebar-primary text-sidebar-primary-foreground shadow-sm"
            : "text-sidebar-foreground/75 hover:bg-sidebar-accent/15 hover:text-sidebar-foreground",
          collapsed && "lg:justify-center lg:pl-0 lg:pr-0",
        )}
      >
        <Icon size={16} className="shrink-0" />
        <span className={cn("min-w-0 flex-1 truncate", collapsed && "lg:sr-only")}>{page.label}</span>
        {page.badge && (
          <span
            className={cn(
              "rounded-full bg-sidebar-primary px-2 py-0.5 text-xs text-sidebar-primary-foreground",
              collapsed && "lg:hidden",
            )}
          >
            {page.badge}
          </span>
        )}
      </Link>
      {canPin && (
        <button
          type="button"
          onClick={() => onPin(page.href)}
          aria-label={pinLabel}
          aria-pressed={pinned}
          title={pinned ? "Pindən çıxar" : "Pinlə"}
          className={cn(
            "absolute right-1.5 top-1/2 flex h-6 w-6 -translate-y-1/2 items-center justify-center rounded-md transition-opacity",
            "focus-visible:opacity-100 focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-sidebar-ring",
            // Shown on hover; a pinned page keeps a quiet mark in its own section.
            pinned ? "opacity-60 group-hover/item:opacity-100" : "opacity-0 group-hover/item:opacity-100",
            active
              ? "text-sidebar-primary-foreground hover:bg-black/10"
              : "text-sidebar-foreground/70 hover:bg-sidebar-accent/20 hover:text-sidebar-foreground",
            collapsed && "lg:hidden",
          )}
        >
          {pinned ? (
            <>
              <Pin size={13} className="fill-current group-hover/item:hidden" />
              <PinOff size={13} className="hidden group-hover/item:block" />
            </>
          ) : (
            <Pin size={13} />
          )}
        </button>
      )}
    </li>
  );
}
