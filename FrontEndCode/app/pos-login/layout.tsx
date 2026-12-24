import type { Metadata } from "next";
import { F11Fullscreen } from "@/components/pos/f11-fullscreen";

export const metadata: Metadata = { manifest: "/pos.webmanifest" };

export default function PosLoginLayout({ children }: { children: React.ReactNode }) {
  return (
    <>
      <F11Fullscreen />
      {children}
    </>
  );
}
