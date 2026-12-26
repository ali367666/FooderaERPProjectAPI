import { getDeviceMonitor } from "@/lib/device-key";
import { getPosTerminalContext } from "@/lib/pos-terminal-client";

export const POS_SIGN_IN_PATH = "/pos-login";
/** The admin login asked for on purpose: the only way to it on a till, where a plain "/login" gives way to the PIN screen. */
export const ADMIN_SIGN_IN_PATH = "/login?admin=1";

/** This computer is a till or a waiter's screen: registered with a POS terminal's key, or set up as a terminal. */
export function isTillComputer(): boolean {
  try {
    return getDeviceMonitor() !== null || getPosTerminalContext() !== null;
  } catch {
    return false; // storage blocked: nothing says it is a till
  }
}

/** Where this computer signs in: a till always at the PIN screen, any other computer at the admin login. */
export const signInPath = (): string => (isTillComputer() ? POS_SIGN_IN_PATH : "/login");
