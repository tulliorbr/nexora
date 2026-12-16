import { createFileRoute, redirect } from '@tanstack/react-router'

export const Route = createFileRoute('/_app/')({
  // Until organizations exist (M3), every authenticated user has 0 orgs → onboarding (AUTH-003.FR-08).
  beforeLoad: () => {
    throw redirect({ to: '/onboarding', replace: true })
  },
})
