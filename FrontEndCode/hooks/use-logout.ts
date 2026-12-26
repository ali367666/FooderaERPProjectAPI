"use client";

import { useCallback } from "react";
import { useRouter } from "next/navigation";
import { clearStoredAuth } from "@/lib/auth-client";
import { clearDialogDrafts } from "@/lib/dialog-drafts";
import { signInPath } from "@/lib/sign-in-path";

export function useLogout() {
  const router = useRouter();

  return useCallback(() => {
    clearStoredAuth();
    clearDialogDrafts();
    router.replace(signInPath());
  }, [router]);
}
