"use client";

import { AppSidebar } from "@/components/app-sidebar";
import { SIDE_MENU_VERSION } from "@/lib/side-menu-config";
import { NewSideMenu } from "./new-side-menu";

type SideMenuProps = {
  collapsed: boolean;
  onCollapsedChange: (collapsed: boolean) => void;
};

/** The dashboard's side menu: the new accordion menu or the old one, as SIDE_MENU_VERSION (lib/side-menu-config.ts) says. */
export function SideMenu(props: SideMenuProps) {
  return SIDE_MENU_VERSION === "OLD" ? <AppSidebar {...props} /> : <NewSideMenu {...props} />;
}
