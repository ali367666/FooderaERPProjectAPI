import type { Metadata } from 'next'
import { Geist, Geist_Mono } from 'next/font/google'
import { Analytics } from '@vercel/analytics/next'
import { AppDialogHost } from '@/components/app-dialog-host'
import { OfflinePageRegistration } from '@/components/offline-page-registration'
import './globals.css'

const _geist = Geist({ subsets: ["latin"] });
const _geistMono = Geist_Mono({ subsets: ["latin"] });

export const metadata: Metadata = {
  title: 'Integra ERP',
  description: 'Bizneslər üçün idarəetmə sistemi',
  generator: 'v0.app',
  // Lets the computer install it as an app; the till and the kitchen screen name their own.
  manifest: '/admin.webmanifest',
  icons: {
    icon: [
      {
        url: '/icon.svg',
        type: 'image/svg+xml',
      },
    ],
  },
}

export default function RootLayout({
  children,
}: Readonly<{
  children: React.ReactNode
}>) {
  return (
    <html lang="en" className="bg-background" suppressHydrationWarning>
      <body className="font-sans antialiased">
        {children}
        <AppDialogHost />
        <OfflinePageRegistration />
        {process.env.NODE_ENV === 'production' && <Analytics />}
      </body>
    </html>
  )
}
