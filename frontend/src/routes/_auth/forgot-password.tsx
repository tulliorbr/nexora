import { createFileRoute, redirect } from '@tanstack/react-router'
import { ForgotPasswordForm } from '@/features/auth/forgot-password-form'
import { PageHeading } from '@/shared/ui/page-heading'

export const Route = createFileRoute('/_auth/forgot-password')({
  beforeLoad: ({ context }) => {
    if (context.session) throw redirect({ to: '/' })
  },
  component: () => (
    <>
      <PageHeading
        title="Esqueci a senha"
        description="Informe seu e-mail e enviaremos um link para redefinir a senha."
      />
      <ForgotPasswordForm />
    </>
  ),
})
