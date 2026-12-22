"use client";

import { DashboardLicenseBadge } from "@/components/dashboard-license-badge";
import AuthGuard from "@/components/auth-guard";
import { CloudManagedNotice } from "@/components/cloud-managed-notice";
import { SideMenu } from "@/components/side-menu";
import { DashboardCompanyToolbar } from "@/components/dashboard-company-toolbar";
import { DashboardBranchToolbar } from "@/components/dashboard-branch-toolbar";
import { DashboardPermissionGuard } from "@/components/dashboard-permission-guard";
import { Toaster } from "@/components/ui/sonner";
import { PageFindHighlighter } from "@/components/page-find-highlighter";
import { SectionTabs } from "@/components/section-tabs";
import { CompanyScopedPage } from "@/components/company-scoped-page";
import { SelectedCompanyProvider } from "@/contexts/selected-company-context";
import { SelectedRestaurantProvider } from "@/contexts/selected-restaurant-context";
import { MyProfileProvider } from "@/contexts/my-profile-context";
import { ProfileCorner } from "@/components/profile/profile-corner";
import { PlatformContactButton } from "@/components/platform-contact-button";
import { NotificationBell } from "@/components/notifications/notification-bell";
import { WhatsAppChatButton } from "@/components/whatsapp-chat-button";
import { UpdateNotice } from "@/components/update-notice";
import { useSidebarCollapsed } from "@/hooks/use-sidebar-collapsed";
import { cn } from "@/lib/utils";

export default function DashboardLayout({
  children,
}: {
  children: React.ReactNode;
}) {
  const [sidebarCollapsed, setSidebarCollapsed] = useSidebarCollapsed();

  return (
    <AuthGuard adminOnly>
      <SelectedCompanyProvider>
        <SelectedRestaurantProvider>
          <MyProfileProvider>
            <div className="min-h-screen bg-background">
              <SideMenu collapsed={sidebarCollapsed} onCollapsedChange={setSidebarCollapsed} />
              <main
                className={cn(
                  "min-h-screen p-6 pb-20 transition-all duration-300",
                  // The sidebar's width plus the same gap as the other sides (p-6), so pages never touch it.
                  sidebarCollapsed ? "lg:pl-26" : "lg:pl-70",
                )}
              >
                {/* One compact header row: the data scope (company, branch) on the left, licence and account on the right. */}
                <div className="mb-4 flex flex-wrap items-center justify-between gap-x-3 gap-y-2">
                  <div className="flex min-w-0 flex-wrap items-center gap-2">
                    <DashboardCompanyToolbar />
                    <DashboardBranchToolbar />
                  </div>
                  <div className="ml-auto flex items-center gap-2">
                    <DashboardLicenseBadge />
                    <PlatformContactButton />
                    <NotificationBell />
                    <ProfileCorner />
                  </div>
                </div>
                <Toaster richColors closeButton position="top-center" />
                <PageFindHighlighter />
                <SectionTabs />
                <CloudManagedNotice />
                <UpdateNotice />
                <CompanyScopedPage>
                  <DashboardPermissionGuard>{children}</DashboardPermissionGuard>
                </CompanyScopedPage>
              </main>
              <WhatsAppChatButton />
            </div>
          </MyProfileProvider>
        </SelectedRestaurantProvider>
      </SelectedCompanyProvider>
    </AuthGuard>
  );
}