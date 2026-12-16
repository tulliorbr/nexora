import type { QueryClient } from '@tanstack/react-query'
import { Outlet, createRootRouteWithContext, useRouter } from '@tanstack/react-router'
import { type Me, bootSession } from '@/features/auth/session'
import { Alert } from '@/shared/ui/alert'
import { Button } from '@/shared/ui/button'
import { PageHeading } from '@/shared/ui/page-heading'

export interface RouterContext {
  queryClient: QueryClient
  session: Me | null
}

export const Route = createRootRouteWithContext<RouterContext>()({
  // AUTH-003.FR-11: antiforgery pair + /me before any route renders; guards read `context.session`.
  beforeLoad: async ({ context }) => ({ session: await bootSession(context.queryClient) }),
  component: Outlet,
  notFoundComponent: NotFound,
  errorComponent: BootError,
})

function NotFound() {
  return (
    <main id="main" className="mx-auto max-w-xl space-y-2 px-4 py-16">
      <PageHeading title="Página não encontrada" description="O endereço acessado não existe." />
    </main>
  )
}

function BootError() {
  const router = useRouter()
  return (
    <main id="main" className="mx-auto max-w-xl space-y-4 px-4 py-16">
      <PageHeading title="Não foi possível carregar o Nexora" />
      <Alert variant="error">Não foi possível falar com o servidor. Verifique sua conexão.</Alert>
      <Button onClick={() => void router.invalidate()}>Tentar novamente</Button>
    </main>
  )
}
