// The https door of a restaurant's server: a secure page is what lets a tablet or a till install the app.
// Run by the "Foodera HTTPS" task with the package's own node.exe; nothing is downloaded. Settings: proxy.json beside it.
const fs = require("fs");
const http = require("http");
const https = require("https");
const net = require("net");
const path = require("path");

const folder = process.argv[2] || __dirname;
const settings = JSON.parse(fs.readFileSync(path.join(folder, "proxy.json"), "utf8").replace(/^\uFEFF/, ""));
const { httpsPort, helpPort, apiPort, webPort } = settings;

const tls = () => ({ pfx: fs.readFileSync(path.join(folder, "server.pfx")), passphrase: settings.password });
const toApi = /^\/(api|hubs|foodera-files)(\/|\?|$)/i;
const portFor = (url) => (toApi.test(url) ? apiPort : webPort);

// The API believes these two only from this computer. They are always written here, never passed on from the caller.
function headersFor(request) {
  const headers = { ...request.headers };
  delete headers.forwarded;
  headers["x-forwarded-for"] = (request.socket.remoteAddress || "").replace(/^::ffff:/, "");
  headers["x-forwarded-proto"] = "https";
  return headers;
}

const server = https.createServer(tls(), (request, response) => {
  const upstream = http.request(
    { host: "127.0.0.1", port: portFor(request.url), method: request.method, path: request.url, headers: headersFor(request) },
    (answer) => {
      response.writeHead(answer.statusCode, answer.headers);
      answer.pipe(response);
    },
  );
  upstream.on("error", () => {
    if (!response.headersSent) response.writeHead(502, { "content-type": "text/plain; charset=utf-8" });
    response.end("Integra ERP hələ açılmayıb, bir az sonra yenidən yoxlayın.");
  });
  response.on("close", () => upstream.destroy());
  request.pipe(upstream);
});

// Live updates of the screens travel over a WebSocket.
server.on("upgrade", (request, socket, head) => {
  const upstream = net.connect(portFor(request.url), "127.0.0.1", () => {
    let text = `${request.method} ${request.url} HTTP/1.1\r\n`;
    for (const [name, value] of Object.entries(headersFor(request)))
      for (const one of [].concat(value)) text += `${name}: ${one}\r\n`;
    upstream.write(`${text}\r\n`);
    if (head.length) upstream.write(head);
    upstream.pipe(socket);
    socket.pipe(upstream);
  });
  upstream.on("error", () => socket.destroy());
  socket.on("error", () => upstream.destroy());
});

// A renewed certificate is picked up without a restart.
fs.watchFile(path.join(folder, "server.pfx"), { interval: 60000 }, () => {
  try {
    Object.assign(settings, JSON.parse(fs.readFileSync(path.join(folder, "proxy.json"), "utf8").replace(/^\uFEFF/, "")));
    server.setSecureContext(tls());
  } catch (error) {
    console.error(error.message);
  }
});

server.listen(httpsPort, "0.0.0.0");

// Plain http, for one thing only: a new device fetches the certificate it has to trust.
http
  .createServer((request, response) => {
    if (request.url === "/integra-ca.crt") {
      response.writeHead(200, {
        "content-type": "application/x-x509-ca-cert",
        "content-disposition": 'attachment; filename="integra-ca.crt"',
      });
      response.end(fs.readFileSync(path.join(folder, "integra-ca.crt")));
      return;
    }
    const host = String(request.headers.host || "").split(":")[0].replace(/[^A-Za-z0-9.-]/g, "");
    const address = `https://${host}${httpsPort === 443 ? "" : `:${httpsPort}`}`;
    response.writeHead(200, { "content-type": "text/html; charset=utf-8" });
    response.end(`<!doctype html><meta charset="utf-8"><meta name="viewport" content="width=device-width">
<title>Integra ERP sertifikatı</title>
<body style="font-family:sans-serif;max-width:34rem;margin:2rem auto;padding:0 1rem;line-height:1.5">
<h2>Bu cihazı Integra ERP serverinə tanıtmaq</h2>
<p><a href="/integra-ca.crt" style="font-size:1.2rem">1. Sertifikatı endirin</a></p>
<p><b>Windows:</b> endirilən faylı açın → Sertifikatı quraşdır → Yerli kompüter → "Bütün sertifikatları bu anbara yerləşdir"
→ Etibarlı kök sertifikatlaşdırma mərkəzləri → Bitir. Sonra brauzeri bağlayıb yenidən açın.</p>
<p><b>Android:</b> Ayarlar → "sertifikat" axtarın → CA sertifikatı quraşdır → endirilən faylı seçin.</p>
<p>2. Sonra proqramı bu ünvanla açın: <a href="${address}">${address}</a><br>
Brauzerin menyusundan "Quraşdır" (Install app) seçin.</p></body>`);
  })
  .listen(helpPort, "0.0.0.0");
