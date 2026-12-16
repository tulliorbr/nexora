import { screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { HttpResponse, http } from 'msw'
import { me, problem } from '@/test/auth-handlers'
import { seriousA11yViolations } from '@/test/a11y'
import { server } from '@/test/msw-server'
import { renderWithRouter } from '@/test/render'
import { LoginForm } from './login-form'

const loginResponse = {
  user: { id: me.id, displayName: me.displayName, email: me.email },
  organizations: [],
  lastActiveOrganizationId: null,
}

async function fill(
  user: ReturnType<typeof userEvent.setup>,
  email = 'ana@exemplo.com',
  password = 'correct horse battery staple',
) {
  await user.type(screen.getByLabelText('E-mail'), email)
  await user.type(screen.getByLabelText('Senha'), password)
  await user.click(screen.getByRole('button', { name: 'Entrar' }))
}

describe('LoginForm (AUTH-003)', () => {
  it('validates required fields on the client and focuses the first invalid one', async () => {
    const user = userEvent.setup()
    await renderWithRouter(<LoginForm onSuccess={vi.fn()} />)

    await user.click(screen.getByRole('button', { name: 'Entrar' }))

    expect(await screen.findByText('Informe seu e-mail.')).toBeInTheDocument()
    expect(screen.getByLabelText('E-mail')).toHaveAttribute('aria-invalid', 'true')
    expect(screen.getByLabelText('E-mail')).toHaveFocus()
  })

  it('sends the antiforgery header, loads the session and reports success', async () => {
    document.cookie = 'XSRF-TOKEN=abc123; path=/'
    let csrfHeader: string | null = null
    server.use(
      http.post('*/api/v1/auth/login', ({ request }) => {
        csrfHeader = request.headers.get('X-XSRF-TOKEN')
        return HttpResponse.json(loginResponse)
      }),
      http.get('*/api/v1/auth/me', () => HttpResponse.json(me)),
    )
    const onSuccess = vi.fn()
    const user = userEvent.setup()
    const { queryClient } = await renderWithRouter(<LoginForm onSuccess={onSuccess} />)

    await fill(user)

    await waitFor(() => {
      expect(onSuccess).toHaveBeenCalledWith(loginResponse)
    })
    expect(csrfHeader).toBe('abc123')
    expect(queryClient.getQueryData(['auth', 'session'])).toEqual(me)
  })

  it('shows the generic message for invalid credentials and clears the password (AC-02)', async () => {
    server.use(http.post('*/api/v1/auth/login', () => problem(401, 'auth.invalid_credentials')))
    const user = userEvent.setup()
    await renderWithRouter(<LoginForm onSuccess={vi.fn()} />)

    await fill(user)

    expect(await screen.findByRole('alert')).toHaveTextContent('E-mail ou senha inválidos.')
    expect(screen.getByLabelText('Senha')).toHaveValue('')
  })

  it('offers a resend for unverified accounts (FR-04)', async () => {
    let resentTo: unknown
    server.use(
      http.post('*/api/v1/auth/login', () => problem(403, 'auth.email_not_verified')),
      http.post('*/api/v1/auth/email/resend', async ({ request }) => {
        resentTo = ((await request.json()) as { email: string }).email
        return HttpResponse.json({ status: 'accepted', message: 'ok' }, { status: 202 })
      }),
    )
    const user = userEvent.setup()
    await renderWithRouter(<LoginForm onSuccess={vi.fn()} />)

    await fill(user)
    await user.click(await screen.findByRole('button', { name: 'Reenviar link de confirmação' }))

    expect(await screen.findByText(/enviaremos um novo link/)).toBeInTheDocument()
    expect(resentTo).toBe('ana@exemplo.com')
  })

  it('shows the wait time when rate limited', async () => {
    server.use(
      http.post('*/api/v1/auth/login', () =>
        HttpResponse.json(
          { status: 429, code: 'rate_limited' },
          { status: 429, headers: { 'Retry-After': '45' } },
        ),
      ),
    )
    const user = userEvent.setup()
    await renderWithRouter(<LoginForm onSuccess={vi.fn()} />)

    await fill(user)

    expect(await screen.findByRole('alert')).toHaveTextContent('Tente novamente em 45 segundos.')
  })

  it('has no serious accessibility violations, including in the error state', async () => {
    server.use(http.post('*/api/v1/auth/login', () => problem(401, 'auth.invalid_credentials')))
    const user = userEvent.setup()
    const { container } = await renderWithRouter(<LoginForm onSuccess={vi.fn()} />)
    expect(await seriousA11yViolations(container)).toEqual([])

    await fill(user)
    await screen.findByRole('alert')

    expect(await seriousA11yViolations(container)).toEqual([])
  })
})
