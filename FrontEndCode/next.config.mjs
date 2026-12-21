import { readFileSync } from "node:fs"

const { version } = JSON.parse(readFileSync(new URL("./package.json", import.meta.url), "utf8"))

/** @type {import('next').NextConfig} */
const nextConfig = {
  // A restaurant's own server gets a self-contained build (deploy/local/build-package.ps1); elsewhere "next start" is used.
  output: process.env.FOODERA_STANDALONE ? "standalone" : undefined,
  typescript: {
    ignoreBuildErrors: true,
  },
  images: {
    unoptimized: true,
  },
  // No other site may show the panel inside its own page (clickjacking), and browsers must not guess file types.
  async headers() {
    return [
      {
        source: "/:path*",
        headers: [
          { key: "X-Frame-Options", value: "DENY" },
          { key: "Content-Security-Policy", value: "frame-ancestors 'none'" },
          { key: "X-Content-Type-Options", value: "nosniff" },
          { key: "Referrer-Policy", value: "same-origin" },
        ],
      },
    ]
  },
  // Shown as "Versiya" on the POS login screen.
  env: {
    NEXT_PUBLIC_APP_VERSION: version,
  },
  // Lets the dev server (and its HMR websocket) be reached from a phone on the
  // LAN via the PC's IP — Next.js otherwise blocks cross-origin dev requests.
  allowedDevOrigins: ["192.168.0.2"],
}

export default nextConfig
