import { QueryClientProvider } from '@tanstack/react-query'
import { RouterProvider, createMemoryHistory } from '@tanstack/react-router'
import { render, screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { HttpResponse, http } from 'msw'
import { createQueryClient } from '@/app/query-client'
import { createAppRouter } from '@/app/router'
import { authenticatedHandlers, me } from '@/test/auth-handlers'
import { server } from '@/test/msw-server'

function renderApp(path: string) {
  const queryClient = createQueryClient()
  queryClient.setDefaultOptions({ queries: { retry: false } })
  const router = createAppRouter(queryClient, createMemoryHistory({ initialEntries: [path] }))
  render(
    <QueryClientProvider client={queryClient}>
      <RouterProvider router={router} />
    </QueryClientProvider>,
  )
  return { router, queryClient }
}

describe('routes and session boot (AUTH-003.FR-08/FR-11, UX-002)', () => {
  it('sends anonymous users from a protected route to login with returnUrl', async () => {
    const { router } = renderApp('/onboarding')

    expect(await screen.findByRole('heading', { level: 1, name: 'Entrar' })).toBeInTheDocument()
    expect(router.state.location.pathname).toBe('/login')
    expect(router.state.location.search).toEqual({ returnUrl: '/onboarding' })
  })

  it('moves focus to the page heading and updates the document title (UX.AC-04)', async () => {
    renderApp('/login')

    const heading = await screen.findByRole('heading', { level: 1, name: 'Entrar' })
    await waitFor(() => {
      expect(heading).toHaveFocus()
    })
    expect(document.title).toBe('Entrar — Nexora')
  })

  it('sends authenticated users away from login to their destination', async () => {
    server.use(...authenticatedHandlers)
    const { router } = renderApp('/login')

    expect(
      await screen.findByRole('heading', { level: 1, name: `Olá, ${me.displayName}` }),
    ).toBeInTheDocument()
    expect(router.state.location.pathname).toBe('/onboarding')
  })

  it('logs in and lands on the validated returnUrl, ignoring external ones', async () => {
    let authenticated = false
    server.use(
      http.post('*/api/v1/auth/login', () => {
        authenticated = true
        return HttpResponse.json({
          user: { id: me.id, displayName: me.displayName, email: me.email },
          organizations: [],
          lastActiveOrganizationId: null,
        })
      }),
      http.get('*/api/v1/auth/me', () =>
        authenticated
          ? HttpResponse.json(me)
          : HttpResponse.json({ code: 'auth.unauthenticated' }, { status: 401 }),
      ),
    )
    const user = userEvent.setup()
    const { router } = renderApp('/login?returnUrl=%2F%2Fmalicioso.com')

    await user.type(await screen.findByLabelText('E-mail'), me.email)
    await user.type(screen.getByLabelText('Senha'), 'correct horse battery staple')
    await user.click(screen.getByRole('button', { name: 'Entrar' }))

    expect(
      await screen.findByRole('heading', { level: 1, name: `Olá, ${me.displayName}` }),
    ).toBeInTheDocument()
    expect(router.state.location.pathname).toBe('/onboarding')
  })

  it('logs out, clears cached data and shows the login with a message (FR-09, FR-12)', async () => {
    let authenticated = true
    server.use(
      http.get('*/api/v1/auth/me', () =>
        authenticated
          ? HttpResponse.json(me)
          : HttpResponse.json({ code: 'auth.unauthenticated' }, { status: 401 }),
      ),
      http.post('*/api/v1/auth/logout', () => {
        authenticated = false
        return new HttpResponse(null, { status: 204 })
      }),
    )
    const user = userEvent.setup()
    const { queryClient } = renderApp('/onboarding')

    await user.click(await screen.findByRole('button', { name: 'Sair' }))

    expect(await screen.findByText('Você saiu da sua conta.')).toBeInTheDocument()
    expect(queryClient.getQueryData(['auth', 'session'])).toBeNull()
  })

  it('shows a retryable error when the server cannot be reached at boot', async () => {
    server.use(http.get('*/api/v1/auth/csrf', () => HttpResponse.error()))
    renderApp('/login')

    expect(
      await screen.findByRole('heading', { level: 1, name: 'Não foi possível carregar o Nexora' }),
    ).toBeInTheDocument()
    expect(screen.getByRole('button', { name: 'Tentar novamente' })).toBeInTheDocument()
  })
})
