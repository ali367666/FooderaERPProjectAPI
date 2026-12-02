import { api } from "@/lib/api";
import { readBaseResponseData } from "@/lib/api-base-response";
import { toApiFormError } from "@/lib/api-error";

/** How companies reach us. Edited by the SuperAdmin, read by everyone signed in. */
export type PlatformContact = {
  name: string;
  logoUrl: string | null;
  phone: string | null;
  secondPhone: string | null;
  whatsApp: string | null;
  email: string | null;
  website: string | null;
  address: string | null;
  workHours: string | null;
};

export async function getPlatformContact(): Promise<PlatformContact | null> {
  try {
    return readBaseResponseData<PlatformContact>((await api.get("/platform-contact")).data);
  } catch (error) {
    throw toApiFormError(error, "Əlaqə məlumatları yüklənmədi");
  }
}

export async function savePlatformContact(contact: PlatformContact): Promise<PlatformContact> {
  try {
    const saved = readBaseResponseData<PlatformContact>((await api.put("/platform-contact", contact)).data);
    return saved ?? contact;
  } catch (error) {
    throw toApiFormError(error, "Yadda saxlanılmadı");
  }
}
