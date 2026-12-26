"use client";

import { useEffect } from "react";
import { useRouter } from "next/navigation";
import { subscribeToToken } from "@/lib/auth-client";
import { isTillComputer, POS_SIGN_IN_PATH } from "@/lib/sign-in-path";

export default function HomePage() {
  const router = useRouter();

  useEffect(() => {
    return subscribeToToken((token) => {
      // A till starts at the PIN screen, whoever used it last.
      if (isTillComputer()) router.replace(POS_SIGN_IN_PATH);
      else router.replace(token ? "/dashboard" : "/login");
    });
  }, [router]);

  return null;
}
