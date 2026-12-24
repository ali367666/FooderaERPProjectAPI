import { expect, it } from "vitest";
import { isConnectionError } from "@/lib/connection-error";

const axiosError = (response?: object) => ({ isAxiosError: true, response });

it("is a connection error only when the API itself gave no answer", () => {
  expect(isConnectionError(axiosError())).toBe(true);
  expect(isConnectionError(axiosError({ status: 502, data: "Integra ERP hələ açılmayıb" }))).toBe(true);
  expect(isConnectionError(axiosError({ status: 503, data: { message: "Baza hazır deyil" } }))).toBe(false);
  expect(isConnectionError(axiosError({ status: 400, data: { message: "Kod yanlışdır" } }))).toBe(false);
  expect(isConnectionError(new Error("Kod yanlışdır"))).toBe(false);
});
