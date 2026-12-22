/**
 * Registered-device key (Online/Offline licensing). A restaurant till/terminal gets it once by
 * entering the platform admin's one-time code; it is then sent with every API request.
 */
const DEVICE_KEY = "fooderaDeviceKey";
const DEVICE_NAME = "fooderaDeviceName";
const DEVICE_MONITOR = "fooderaDeviceMonitor";

/** The POS terminal this computer's monitor key was made for. */
export type DeviceMonitor = {
  companyId: number;
  workstationId: number;
  workstationName: string;
  restaurantId: number | null;
  restaurantName: string | null;
};

export function getDeviceMonitor(): DeviceMonitor | null {
  if (typeof window === "undefined") return null;
  try {
    const raw = localStorage.getItem(DEVICE_MONITOR);
    return raw ? (JSON.parse(raw) as DeviceMonitor) : null;
  } catch {
    return null;
  }
}

export function getDeviceKey(): string | null {
  if (typeof window === "undefined") return null;
  try {
    return localStorage.getItem(DEVICE_KEY);
  } catch {
    return null;
  }
}

export function getDeviceName(): string | null {
  if (typeof window === "undefined") return null;
  try {
    return localStorage.getItem(DEVICE_NAME);
  } catch {
    return null;
  }
}

export function storeDevice(key: string, name: string, monitor: DeviceMonitor | null = null): void {
  localStorage.setItem(DEVICE_KEY, key);
  localStorage.setItem(DEVICE_NAME, name);
  if (monitor) localStorage.setItem(DEVICE_MONITOR, JSON.stringify(monitor));
  else localStorage.removeItem(DEVICE_MONITOR);
}

export function clearDevice(): void {
  try {
    localStorage.removeItem(DEVICE_KEY);
    localStorage.removeItem(DEVICE_NAME);
    localStorage.removeItem(DEVICE_MONITOR);
  } catch {
    // ignore
  }
}
