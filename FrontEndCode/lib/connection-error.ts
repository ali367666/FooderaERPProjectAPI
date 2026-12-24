/** What a till or an office computer shows when the restaurant's main computer (the server) does not answer. */
export const CONNECTION_ERROR_MESSAGE = "Bağlantı qurulmadı. Zəhmət olmasa Servis ilə əlaqə saxlayın.";

/** How long a sign-in waits for the server; one that is switched off would otherwise keep the browser waiting much longer. */
export const SIGN_IN_TIMEOUT_MS = 15000;

export class ConnectionError extends Error {
  constructor() {
    super(CONNECTION_ERROR_MESSAGE);
    this.name = "ConnectionError";
  }
}

/** The https proxy of a restaurant's server answers with these when the program behind it is not running. */
export const isGatewayError = (status: number | undefined) => status === 502 || status === 503 || status === 504;

/** An axios error that carries no answer of the API itself. */
export function isConnectionError(error: unknown): boolean {
  if (!error || typeof error !== "object") return false;
  const { isAxiosError, response } = error as { isAxiosError?: boolean; response?: { status?: number; data?: unknown } };
  if (isAxiosError !== true) return false;
  return !response || (isGatewayError(response.status) && typeof response.data !== "object");
}
