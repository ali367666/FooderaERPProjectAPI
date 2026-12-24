import type { Metadata } from "next";
import { F11Fullscreen } from "@/components/pos/f11-fullscreen";
import PosShell from "./pos-shell";

// Installed from any till screen, the app opens the till.
export const metadata: Metadata = { manifest: "/pos.webmanifest" };

export default function PosLayout({ children, modal }: { children: React.ReactNode; modal: React.ReactNode }) {
  return (
    <>
      <F11Fullscreen />
      <PosShell modal={modal}>{children}</PosShell>
    </>
  );
}
