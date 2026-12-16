import { createFileRoute } from '@tanstack/react-router'
import { useQuery } from '@tanstack/react-query'
import { sessionQuery } from '@/features/auth/session'
import { Alert } from '@/shared/ui/alert'
import { PageHeading } from '@/shared/ui/page-heading'

export const Route = createFileRoute('/_app/onboarding')({
  component: OnboardingPage,
})

/** Destination for users without organizations (AUTH-003.FR-08). Creating an organization arrives with TEN-001 (M3). */
function OnboardingPage() {
  const { data: me } = useQuery(sessionQuery)
  return (
    <section className="max-w-prose space-y-4">
      <PageHeading
        title={me ? `Olá, ${me.displayName}` : 'Bem-vindo'}
        description="Você está conectado ao Nexora."
      />
      <Alert>
        Você ainda não participa de nenhuma organização. A criação de organizações chega em breve.
      </Alert>
    </section>
  )
}
