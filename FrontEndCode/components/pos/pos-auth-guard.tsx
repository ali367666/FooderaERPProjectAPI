"use client";

import { useEffect, useState } from "react";
import { useRouter } from "next/navigation";
import { isPosSession, subscribeToToken } from "@/lib/auth-client";

export default function PosAuthGuard({
  children,
  loginPath = "/pos-login",
  tillOnly = false,
}: {
  children: React.ReactNode;
  /** Where a signed-out visitor is sent (staff: the POS login, admins: the admin login). */
  loginPath?: string;
  /** The restaurant till: only a PIN sign-in made in this window opens it, never a sign-in left by someone else. */
  tillOnly?: boolean;
}) {
  const router = useRouter();
  const [token, setToken] = useState<string | null | undefined>(undefined);

  useEffect(() => {
    return subscribeToToken(setToken);
  }, []);

  // The admin's sign-in is only kept out of the till, not ended.
  const refused = token !== undefined && (!token || (tillOnly && !isPosSession()));

  useEffect(() => {
    if (refused) router.replace(loginPath);
  }, [refused, router, loginPath]);

  if (token === undefined || refused) {
    return null;
  }

  return <>{children}</>;
}
