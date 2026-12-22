"use client";

import { useEffect, useState } from "react";
import { getPlatformContact } from "@/lib/services/platform-contact-service";
import { PLATFORM_CONTACT_SAVED, whatsAppLink } from "@/lib/whatsapp";

/** The green corner icon of the admin panel: opens a WhatsApp chat with the number the SuperAdmin entered. */
export function WhatsAppChatButton() {
  const [phone, setPhone] = useState<string | null>(null);

  useEffect(() => {
    let current = true;
    const load = () => {
      getPlatformContact()
        .then((contact) => {
          if (current) setPhone(contact?.whatsApp ?? null);
        })
        // The icon is an extra: the contact window reports a failed load itself.
        .catch(() => {});
    };
    load();
    window.addEventListener(PLATFORM_CONTACT_SAVED, load);
    return () => {
      current = false;
      window.removeEventListener(PLATFORM_CONTACT_SAVED, load);
    };
  }, []);

  if (!phone || !/\d/.test(phone)) return null;

  return (
    <a
      href={whatsAppLink(phone)}
      target="_blank"
      rel="noopener noreferrer"
      title="WhatsApp ilə yazın"
      aria-label="WhatsApp ilə yazın"
      className="fixed bottom-4 right-4 z-40 flex size-12 items-center justify-center rounded-full bg-[#25d366] text-white shadow-lg transition-transform hover:scale-105 print:hidden"
    >
      <svg viewBox="0 0 24 24" className="size-7" fill="currentColor" aria-hidden="true">
        <path d="M12 2a10 10 0 0 0-8.6 15.1L2 22l5-1.3A10 10 0 1 0 12 2Zm0 18.2a8.2 8.2 0 0 1-4.2-1.2l-.3-.2-3 .8.8-2.9-.2-.3A8.2 8.2 0 1 1 12 20.2Zm4.5-6.1c-.2-.1-1.5-.7-1.7-.8s-.4-.1-.5.1l-.8 1c-.1.2-.3.2-.5.1a6.7 6.7 0 0 1-3.3-2.9c-.3-.4.3-.4.7-1.3.1-.2 0-.3 0-.5l-.8-1.8c-.2-.5-.4-.4-.5-.4h-.5a.9.9 0 0 0-.7.3 2.8 2.8 0 0 0-.9 2.1 4.9 4.9 0 0 0 1 2.6 11.2 11.2 0 0 0 4.3 3.8c1.6.7 2.3.8 3.1.6.5-.1 1.5-.6 1.7-1.2s.2-1.1.2-1.2-.2-.2-.4-.3Z" />
      </svg>
    </a>
  );
}
