/** The terminal a monitor key was made for, to show it before the key is sent. The server checks the signature. */
export function monitorNameOfKey(key: string): string | null {
  const match = /^FOODERAM-([A-Za-z0-9_-]+)\./.exec(key.trim());
  if (!match) return null;
  try {
    const base64 = match[1].replace(/-/g, "+").replace(/_/g, "/");
    const bytes = Uint8Array.from(atob(base64.padEnd(Math.ceil(base64.length / 4) * 4, "=")), (c) => c.charCodeAt(0));
    const payload = JSON.parse(new TextDecoder().decode(bytes)) as { monitorName?: unknown; MonitorName?: unknown };
    const name = payload.monitorName ?? payload.MonitorName;
    return typeof name === "string" && name ? name : null;
  } catch {
    return null;
  }
}
