"use client";

import { useEffect, useState } from "react";
import { useRouter } from "next/navigation";
import { subscribeToToken } from "@/lib/auth-client";
import { adminPanelAllowedByToken } from "@/lib/jwt-permissions";

export default function AuthGuard({
  children,
  adminOnly = false,
}: {
  children: React.ReactNode;
  /** The admin panel: an account allowed to sign in to the POS only is sent there, whatever permissions it has. */
  adminOnly?: boolean;
}) {
  const router = useRouter();
  const [token, setToken] = useState<string | null | undefined>(undefined);

  useEffect(() => {
    return subscribeToToken(setToken);
  }, []);

  useEffect(() => {
    if (token === undefined) return;
    if (!token) {
      router.replace("/login");
    } else if (adminOnly && !adminPanelAllowedByToken(token)) {
      router.replace("/pos");
    }
  }, [token, router, adminOnly]);

  if (token === undefined || !token || (adminOnly && !adminPanelAllowedByToken(token))) {
    return null;
  }

  return <>{children}</>;
}
