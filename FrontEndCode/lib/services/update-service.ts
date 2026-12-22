import { api } from "@/lib/api";
import { toApiFormError } from "@/lib/api-error";

/** A restaurant server's waiting update. */
export type UpdateStatus = {
  installedVersion: string | null;
  availableVersion: string | null;
  requested: boolean;
  canInstallHere: boolean;
};

export async function getUpdateStatus(): Promise<UpdateStatus> {
  return (await api.get<UpdateStatus>("/sync/update")).data;
}

export async function installUpdate(): Promise<void> {
  try {
    await api.post("/sync/update/install");
  } catch (error) {
    throw toApiFormError(error, "Yeniləmə başladılmadı");
  }
}
