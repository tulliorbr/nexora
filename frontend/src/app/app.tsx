import { QueryClientProvider } from '@tanstack/react-query'
import { RouterProvider } from '@tanstack/react-router'
import { useEffect, useState } from 'react'
import { createQueryClient } from '@/app/query-client'
import { createAppRouter } from '@/app/router'
import { clearSession } from '@/features/auth/session'
import { createSessionAwareCaches, syncSessionAcrossTabs } from '@/features/auth/session-sync'
import { safeReturnUrl } from '@/shared/lib/return-url'

function currentPath() {
  return safeReturnUrl(`${window.location.pathname}${window.location.search}`)
}

export function App() {
  const [{ queryClient, router }] = useState(() => {
    let goToLogin: (reason: 'expired' | 'logged_out') => void = () => undefined
    const client = createQueryClient(
      createSessionAwareCaches(() => {
        clearSession(client)
        goToLogin('expired')
      }),
    )
    const appRouter = createAppRouter(client)
    goToLogin = (reason) => {
      void appRouter.navigate({
        to: '/login',
        search: { reason, returnUrl: reason === 'expired' ? currentPath() : undefined },
      })
    }
    return { queryClient: client, router: appRouter }
  })

  useEffect(
    () =>
      syncSessionAcrossTabs(queryClient, () => {
        void router.navigate({ to: '/login', search: { reason: 'logged_out' } })
      }),
    [queryClient, router],
  )

  return (
    <QueryClientProvider client={queryClient}>
      <RouterProvider router={router} />
    </QueryClientProvider>
  )
}
