import type { Metadata } from "next";

// The kitchen's own monitor gets an app that opens straight on the kitchen screen.
export const metadata: Metadata = { manifest: "/kitchen.webmanifest" };

export default function KitchenLayout({ children }: { children: React.ReactNode }) {
  return children;
}
