import type { ReactNode } from 'react'
import { ApiStatusLine } from '@/features/system/api-status'

/** Centered card layout of the authentication screens (UX-002: card ≤ 420 px, logo, links between screens). */
export function AuthLayout({ children }: { children: ReactNode }) {
  return (
    <div className="flex min-h-dvh flex-col">
      <a
        href="#main"
        className="sr-only focus:not-sr-only focus:fixed focus:left-4 focus:top-4 focus:z-50 focus:rounded-md focus:bg-primary focus:px-4 focus:py-2 focus:text-primary-foreground"
      >
        Pular para o conteúdo
      </a>
      <header className="px-4 pt-10 text-center">
        <span className="text-2xl font-semibold tracking-tight">Nexora</span>
      </header>
      <main
        id="main"
        tabIndex={-1}
        className="flex flex-1 items-start justify-center px-4 py-8 focus:outline-none"
      >
        <div className="w-full max-w-[420px] space-y-6 rounded-lg border border-border p-6 shadow-sm sm:p-8">
          {children}
        </div>
      </main>
      <footer className="flex flex-col items-center gap-1 py-4 text-sm text-muted-foreground">
        <span>Nexora — ambiente local</span>
        <ApiStatusLine />
      </footer>
    </div>
  )
}
