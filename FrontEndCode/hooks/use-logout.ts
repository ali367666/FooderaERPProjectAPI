"use client";

import { useCallback } from "react";
import { useRouter } from "next/navigation";
import { clearStoredAuth } from "@/lib/auth-client";
import { clearDialogDrafts } from "@/lib/dialog-drafts";

export function useLogout() {
  const router = useRouter();

  return useCallback(() => {
    clearStoredAuth();
    clearDialogDrafts();
    router.replace("/login");
  }, [router]);
}
