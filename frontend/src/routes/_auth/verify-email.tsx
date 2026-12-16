import { createFileRoute } from '@tanstack/react-router'
import { useFragmentToken } from '@/features/auth/fragment-token'
import { VerifyEmail } from '@/features/auth/verify-email'
import { PageHeading } from '@/shared/ui/page-heading'

export const Route = createFileRoute('/_auth/verify-email')({
  component: VerifyEmailPage,
})

function VerifyEmailPage() {
  const token = useFragmentToken()
  return (
    <>
      <PageHeading title="Confirmação de e-mail" />
      <VerifyEmail token={token} />
    </>
  )
}
