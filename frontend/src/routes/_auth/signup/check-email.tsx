import { Link, createFileRoute, useRouterState } from '@tanstack/react-router'
import { ResendVerification } from '@/features/auth/resend-verification'
import { PageHeading } from '@/shared/ui/page-heading'

export const Route = createFileRoute('/_auth/signup/check-email')({
  component: CheckEmailPage,
})

/** AUTH-001.FR-07: "check your e-mail" with resend; the user is not authenticated. */
function CheckEmailPage() {
  const email = useRouterState({ select: (state) => state.location.state.signupEmail })
  return (
    <>
      <PageHeading title="Verifique seu e-mail" />
      <p className="text-sm">
        {email ? (
          <>
            Enviamos um link de confirmação para <strong className="break-all">{email}</strong>.
          </>
        ) : (
          'Enviamos um link de confirmação para o e-mail informado.'
        )}{' '}
        Abra-o em até 24 horas para ativar sua conta. Confira também a caixa de spam.
      </p>
      <ResendVerification email={email} />
      <p className="text-center text-sm">
        <Link to="/login" className="underline underline-offset-4">
          Voltar para o login
        </Link>
      </p>
    </>
  )
}
