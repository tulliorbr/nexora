import type { ReactNode } from 'react'
import { ApiStatusLine } from '@/features/system/api-status'

/**
 * Accessible application shell (UX-001): skip link, header/main/footer landmarks, user area.
 * Organization switcher and navigation arrive with TEN-003.
 */
export function AppShell({ children, userArea }: { children: ReactNode; userArea?: ReactNode }) {
  return (
    <div className="flex min-h-dvh flex-col">
      <a
        href="#main"
        className="sr-only focus:not-sr-only focus:fixed focus:left-4 focus:top-4 focus:z-50 focus:rounded-md focus:bg-primary focus:px-4 focus:py-2 focus:text-primary-foreground"
      >
        Pular para o conteúdo
      </a>
      <header className="border-b border-border">
        <div className="mx-auto flex max-w-6xl items-center justify-between gap-4 px-4 py-3">
          <span className="text-lg font-semibold tracking-tight">Nexora</span>
          {userArea}
        </div>
      </header>
      <main id="main" tabIndex={-1} className="mx-auto w-full max-w-6xl flex-1 px-4 py-8 focus:outline-none">
        {children}
      </main>
      <footer className="flex flex-col items-center gap-1 border-t border-border py-4 text-sm text-muted-foreground">
        <span>Nexora — ambiente local</span>
        <ApiStatusLine />
      </footer>
    </div>
  )
}
