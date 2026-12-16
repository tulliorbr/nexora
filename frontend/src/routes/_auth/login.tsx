import { createFileRoute, redirect, useNavigate } from '@tanstack/react-router'
import { z } from 'zod'
import { postLoginDestination } from '@/features/auth/destination'
import { LoginForm } from '@/features/auth/login-form'
import { safeReturnUrl } from '@/shared/lib/return-url'
import { Alert } from '@/shared/ui/alert'
import { PageHeading } from '@/shared/ui/page-heading'

const reasons = {
  expired: 'Sua sessão expirou. Entre novamente.',
  logged_out: 'Você saiu da sua conta.',
  password_reset: 'Senha redefinida. Entre com a nova senha.',
} as const

const searchSchema = z.object({
  returnUrl: z.string().optional().catch(undefined),
  reason: z.enum(['expired', 'logged_out', 'password_reset']).optional().catch(undefined),
})

export const Route = createFileRoute('/_auth/login')({
  validateSearch: searchSchema,
  beforeLoad: ({ context, search }) => {
    if (context.session) throw redirect({ href: safeReturnUrl(search.returnUrl) ?? '/' })
  },
  component: LoginPage,
})

function LoginPage() {
  const { returnUrl, reason } = Route.useSearch()
  const navigate = useNavigate()
  return (
    <>
      <PageHeading title="Entrar" description="Acesse sua conta do Nexora." />
      {reason ? <Alert variant={reason === 'expired' ? 'info' : 'success'}>{reasons[reason]}</Alert> : null}
      <LoginForm
        onSuccess={(response) => {
          void navigate({
            href: postLoginDestination({
              returnUrl,
              organizations: response.organizations,
              lastActiveOrganizationId: response.lastActiveOrganizationId,
            }),
            replace: true,
          })
        }}
      />
    </>
  )
}
