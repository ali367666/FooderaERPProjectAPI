import { api } from "@/lib/api";
import { readBaseResponseData, readBaseResponseList } from "@/lib/api-base-response";
import { toApiFormError } from "@/lib/api-error";

export type CompanyDataCount = { name: string; count: number };

export type CompanyDataSummary = {
  companyId: number;
  companyName: string;
  operations: CompanyDataCount[];
  catalogs: CompanyDataCount[];
};

export async function getCompanyDataSummary(companyId: number): Promise<CompanyDataSummary> {
  try {
    const summary = readBaseResponseData<CompanyDataSummary>((await api.get(`/company-data/${companyId}`)).data);
    if (!summary) throw new Error("Məlumat yüklənmədi");
    return summary;
  } catch (error) {
    throw toApiFormError(error, "Məlumat yüklənmədi");
  }
}

export async function resetCompanyData(request: {
  companyId: number;
  operations: boolean;
  catalogs: boolean;
  full?: boolean;
  confirmName: string;
}): Promise<CompanyDataCount[]> {
  try {
    return readBaseResponseList<CompanyDataCount>((await api.post("/company-data/reset", request, { timeout: 0 })).data);
  } catch (error) {
    throw toApiFormError(error, "Data sıfırlanmadı");
  }
}
