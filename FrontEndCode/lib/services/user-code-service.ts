import { api } from "@/lib/api";
import { assertApiSuccess, readBaseResponseData } from "@/lib/api-base-response";
import { toApiFormError } from "@/lib/api-error";

/** The account's staff code; null when it was set before codes could be shown. */
export async function getUserCode(userId: number): Promise<string | null> {
  try {
    const response = await api.get(`/users/${userId}/code`);
    assertApiSuccess(response.data);
    return readBaseResponseData<{ code: string | null }>(response.data)?.code ?? null;
  } catch (error) {
    throw toApiFormError(error, "Kod alınmadı");
  }
}
