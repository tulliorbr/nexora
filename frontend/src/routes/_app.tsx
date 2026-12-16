import { Outlet, createFileRoute, redirect, useNavigate } from '@tanstack/react-router'
import { AppShell } from '@/app/app-shell'
import { UserMenu } from '@/features/auth/user-menu'

export const Route = createFileRoute('/_app')({
  // Route guard: anonymous users go to login and come back afterwards (AUTH-003.FR-08).
  beforeLoad: ({ context, location }) => {
    if (!context.session) {
      throw redirect({
        to: '/login',
        search: { returnUrl: location.href === '/' ? undefined : location.href },
      })
    }
  },
  component: AppLayout,
})

function AppLayout() {
  const navigate = useNavigate()
  return (
    <AppShell
      userArea={
        <UserMenu onLoggedOut={() => void navigate({ to: '/login', search: { reason: 'logged_out' } })} />
      }
    >
      <Outlet />
    </AppShell>
  )
}
