/** Raised in the window after the SuperAdmin saves the platform's contact details. */
export const PLATFORM_CONTACT_SAVED = "platform-contact-saved";

/** A chat with that number; wa.me takes digits only. */
export const whatsAppLink = (phone: string) => `https://wa.me/${phone.replace(/\D/g, "")}`;
