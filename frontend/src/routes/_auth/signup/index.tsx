import { createFileRoute, redirect, useNavigate } from '@tanstack/react-router'
import { SignupForm } from '@/features/auth/signup-form'
import { PageHeading } from '@/shared/ui/page-heading'

export const Route = createFileRoute('/_auth/signup/')({
  beforeLoad: ({ context }) => {
    if (context.session) throw redirect({ to: '/' })
  },
  component: SignupPage,
})

function SignupPage() {
  const navigate = useNavigate()
  return (
    <>
      <PageHeading title="Criar conta" description="Comece a organizar sua equipe no Nexora." />
      <SignupForm
        onSuccess={(email) => void navigate({ to: '/signup/check-email', state: { signupEmail: email } })}
      />
    </>
  )
}
