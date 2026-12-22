"use client";

import { useCallback, useEffect, useState } from "react";
import Link from "next/link";
import { useRouter } from "next/navigation";
import { Bell, BellOff, ChevronRight } from "lucide-react";
import { Button } from "@/components/ui/button";
import { Popover, PopoverContent, PopoverTrigger } from "@/components/ui/popover";
import { cn } from "@/lib/utils";
import { useSelectedCompany } from "@/contexts/selected-company-context";
import {
  NOTIFICATIONS_CHANGED_EVENT,
  OPEN_NOTIFICATION_EVENT,
  getNotifications,
  getUnreadNotificationCount,
  markNotificationRead,
  type NotificationDto,
} from "@/lib/services/notification-service";
import {
  notificationTimeAgo as timeAgo,
  notificationTypeLook as typeLook,
} from "@/components/notifications/notification-look";

const PREVIEW_COUNT = 3;
const POLL_MS = 60_000;

/**
 * The bell of the admin panel header: the unread count on it, and on a click the latest notifications (unread ones
 * marked with a dot) with "Daha çox" to the notifications page.
 */
export function NotificationBell() {
  const router = useRouter();
  const { selectedCompanyId } = useSelectedCompany();
  const companyFilter = selectedCompanyId != null && selectedCompanyId > 0 ? selectedCompanyId : undefined;
  const [open, setOpen] = useState(false);
  const [unread, setUnread] = useState(0);
  const [items, setItems] = useState<NotificationDto[] | null>(null);
  const [failed, setFailed] = useState(false);

  const loadCount = useCallback(() => {
    getUnreadNotificationCount(companyFilter)
      .then(setUnread)
      .catch(() => {
        // the badge just keeps its last value
      });
  }, [companyFilter]);

  const loadList = useCallback(() => {
    getNotifications(companyFilter)
      .then((list) => {
        const latest = [...list]
          .sort((a, b) => new Date(b.createdAtUtc).getTime() - new Date(a.createdAtUtc).getTime() || b.id - a.id)
          .slice(0, PREVIEW_COUNT);
        setItems(latest);
        setFailed(false);
      })
      .catch(() => setFailed(true));
  }, [companyFilter]);

  // The count is kept fresh in the background; the list is fetched when the bell is opened.
  useEffect(() => {
    loadCount();
    const timer = window.setInterval(loadCount, POLL_MS);
    const onChanged = () => {
      loadCount();
      if (open) loadList();
    };
    window.addEventListener(NOTIFICATIONS_CHANGED_EVENT, onChanged);
    window.addEventListener("focus", loadCount);
    return () => {
      window.clearInterval(timer);
      window.removeEventListener(NOTIFICATIONS_CHANGED_EVENT, onChanged);
      window.removeEventListener("focus", loadCount);
    };
  }, [loadCount, loadList, open]);

  const onOpenChange = (next: boolean) => {
    setOpen(next);
    if (next) {
      loadList();
      loadCount();
    }
  };

  // Read first, then open it on the notifications page, so the page already shows it as read.
  const openItem = async (n: NotificationDto) => {
    setOpen(false);
    if (!n.isRead) {
      try {
        await markNotificationRead(n.id, n.companyId > 0 ? n.companyId : undefined);
        setItems((prev) => prev?.map((x) => (x.id === n.id ? { ...x, isRead: true } : x)) ?? prev);
      } catch {
        // it stays unread; the page opens it anyway
      }
    }
    router.push(`/dashboard/notifications?open=${n.id}`);
    window.dispatchEvent(new CustomEvent(OPEN_NOTIFICATION_EVENT, { detail: n.id }));
  };

  const now = Date.now();
  const badge = unread > 99 ? "99+" : String(unread);

  return (
    <Popover open={open} onOpenChange={onOpenChange}>
      <PopoverTrigger asChild>
        <Button
          variant="outline"
          size="icon"
          className="relative rounded-full"
          title="Bildirişlər"
          aria-label={unread > 0 ? `Bildirişlər, ${unread} oxunmamış` : "Bildirişlər"}
        >
          <Bell className="size-5" />
          {unread > 0 && (
            <span className="absolute -right-1 -top-1 flex h-5 min-w-5 items-center justify-center rounded-full bg-destructive px-1 text-[10px] font-semibold leading-none text-white ring-2 ring-background">
              {badge}
            </span>
          )}
        </Button>
      </PopoverTrigger>
      <PopoverContent align="end" sideOffset={8} className="w-[22rem] p-0">
        <div className="flex items-center justify-between border-b px-4 py-3">
          <p className="text-sm font-semibold text-foreground">Bildirişlər</p>
          {unread > 0 && (
            <span className="rounded-full bg-red-100 px-2.5 py-0.5 text-xs font-medium text-red-700 dark:bg-red-950/50 dark:text-red-300">
              {unread} yeni
            </span>
          )}
        </div>

        <div className="p-2">
          {items == null && !failed ? (
            <div className="space-y-2">
              {Array.from({ length: PREVIEW_COUNT }, (_, i) => (
                <div key={i} className="h-16 animate-pulse rounded-lg bg-muted" />
              ))}
            </div>
          ) : failed ? (
            <p className="px-2 py-6 text-center text-sm text-muted-foreground">Bildirişlər yüklənmədi.</p>
          ) : items!.length === 0 ? (
            <div className="flex flex-col items-center gap-2 py-8 text-center text-muted-foreground">
              <BellOff className="size-8 opacity-50" />
              <p className="text-sm">Bildiriş yoxdur</p>
            </div>
          ) : (
            <ul className="space-y-1">
              {items!.map((n) => {
                const { icon: Icon, box } = typeLook(n.type);
                return (
                  <li key={n.id}>
                    <button
                      type="button"
                      onClick={() => void openItem(n)}
                      className={cn(
                        "flex w-full items-start gap-3 rounded-lg p-2.5 text-left transition-colors hover:bg-muted",
                        !n.isRead && "bg-muted/50",
                      )}
                    >
                      <span className={cn("shrink-0 rounded-lg p-1.5", box)}>
                        <Icon className="size-4" />
                      </span>
                      <span className="min-w-0 flex-1">
                        <span
                          className={cn(
                            "block truncate text-sm",
                            n.isRead ? "font-medium text-muted-foreground" : "font-semibold text-foreground",
                          )}
                        >
                          {n.title}
                        </span>
                        <span className="mt-0.5 line-clamp-2 block text-xs text-muted-foreground">{n.message}</span>
                        <span className="mt-1 block text-[11px] text-muted-foreground">{timeAgo(n.createdAtUtc, now)}</span>
                      </span>
                      {!n.isRead && (
                        <span className="mt-1.5 size-2.5 shrink-0 rounded-full bg-primary" title="Oxunmayıb" aria-label="Oxunmayıb" />
                      )}
                    </button>
                  </li>
                );
              })}
            </ul>
          )}
        </div>

        <div className="border-t p-2">
          <Button variant="ghost" className="w-full justify-center gap-1 text-sm font-medium text-primary hover:bg-primary/10 hover:text-primary dark:hover:bg-primary/15" asChild>
            <Link href="/dashboard/notifications" onClick={() => setOpen(false)}>
              Daha çox
              <ChevronRight className="size-4" />
            </Link>
          </Button>
        </div>
      </PopoverContent>
    </Popover>
  );
}
