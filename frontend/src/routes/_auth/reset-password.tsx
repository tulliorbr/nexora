import { createFileRoute, useNavigate } from '@tanstack/react-router'
import { useFragmentToken } from '@/features/auth/fragment-token'
import { ResetPasswordForm } from '@/features/auth/reset-password-form'
import { PageHeading } from '@/shared/ui/page-heading'

export const Route = createFileRoute('/_auth/reset-password')({
  component: ResetPasswordPage,
})

function ResetPasswordPage() {
  const token = useFragmentToken()
  const navigate = useNavigate()
  return (
    <>
      <PageHeading title="Redefinir senha" />
      <ResetPasswordForm
        token={token}
        onSuccess={() => void navigate({ to: '/login', search: { reason: 'password_reset' }, replace: true })}
      />
    </>
  )
}
