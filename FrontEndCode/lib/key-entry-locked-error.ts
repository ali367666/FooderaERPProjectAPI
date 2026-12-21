/** The server locked key or code entry on this computer. */
export class KeyEntryLockedError extends Error {
  constructor(message: string, readonly retryAfterSeconds: number) {
    super(message);
  }
}
