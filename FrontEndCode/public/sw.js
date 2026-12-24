// Shown instead of the browser's own error page when the app is opened while the restaurant's main computer is off.
// It keeps nothing: every page and request still comes from the server.
const TIMEOUT_MS = 15000;

const PAGE = `<!doctype html>
<html lang="az"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width"><title>Bağlantı yoxdur</title>
<style>
  body{margin:0;min-height:100vh;display:flex;align-items:center;justify-content:center;padding:16px;box-sizing:border-box;
    font-family:"Segoe UI",system-ui,sans-serif;background:radial-gradient(ellipse at top left,#16573f 0%,#0b3d2e 45%,#06261c 100%)}
  main{max-width:420px;background:#fff;border-radius:16px;padding:32px;text-align:center;box-shadow:0 20px 50px rgba(0,0,0,.35)}
  svg{color:#dc2626} h1{font-size:22px;margin:12px 0 8px;color:#111} p{font-size:17px;line-height:1.5;margin:0 0 24px;color:#444}
  button{width:100%;height:52px;border:0;border-radius:10px;background:#0b3d2e;color:#fff;font-size:17px;font-weight:600;cursor:pointer}
</style></head><body><main role="alert">
<svg width="56" height="56" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"><path d="M12 20h.01M8.5 16.4a5 5 0 0 1 7 0M5 12.9a10 10 0 0 1 5.2-2.8M19 12.9a10 10 0 0 0-2-1.5M2 8.8a15 15 0 0 1 4.2-2.6M22 8.8a15 15 0 0 0-11.3-3.8M2 2l20 20"/></svg>
<h1>Bağlantı qurulmadı</h1><p>Zəhmət olmasa Servis ilə əlaqə saxlayın.</p>
<button type="button" onclick="location.reload()">Yenidən yoxla</button>
</main><script>
  // Opens the app by itself once the main computer is back.
  setInterval(function () {
    fetch(location.href, { cache: "no-store" }).then(function (r) { if (r.ok) location.reload(); }).catch(function () {});
  }, 10000);
</script></body></html>`;

self.addEventListener("install", () => self.skipWaiting());
self.addEventListener("activate", (event) => event.waitUntil(self.clients.claim()));

self.addEventListener("fetch", (event) => {
  const { request } = event;
  // Only opening a page; the API's own files (exports, pictures) and everything else go straight to the server.
  if (request.mode !== "navigate" || request.method !== "GET") return;
  if (/^\/(api|hubs|foodera-files)(\/|$)/i.test(new URL(request.url).pathname)) return;

  const tooLong = new Promise((_, reject) => setTimeout(() => reject(new Error("timeout")), TIMEOUT_MS));
  event.respondWith(
    Promise.race([fetch(request), tooLong]).catch(
      () => new Response(PAGE, { status: 503, headers: { "content-type": "text/html; charset=utf-8", "cache-control": "no-store" } }),
    ),
  );
});
