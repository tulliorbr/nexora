import { screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { HttpResponse, http } from 'msw'
import { problem } from '@/test/auth-handlers'
import { seriousA11yViolations } from '@/test/a11y'
import { server } from '@/test/msw-server'
import { renderWithRouter } from '@/test/render'
import { SignupForm } from './signup-form'

async function fill(user: ReturnType<typeof userEvent.setup>, password = 'correct horse battery staple') {
  await user.type(screen.getByLabelText('Nome'), 'Ana Souza')
  await user.type(screen.getByLabelText('E-mail'), 'ana@exemplo.com')
  await user.type(screen.getByLabelText('Senha'), password)
  await user.click(screen.getByLabelText(/Li e aceito/))
}

describe('SignupForm (AUTH-001)', () => {
  it('sends the request with the current terms version and reports the e-mail (FR-07)', async () => {
    let body: unknown
    server.use(
      http.post('*/api/v1/auth/signup', async ({ request }) => {
        body = await request.json()
        return HttpResponse.json({ status: 'accepted', message: 'ok' }, { status: 202 })
      }),
    )
    const onSuccess = vi.fn()
    const user = userEvent.setup()
    await renderWithRouter(<SignupForm onSuccess={onSuccess} />)

    await fill(user)
    await user.click(screen.getByRole('button', { name: 'Criar conta' }))

    await waitFor(() => {
      expect(onSuccess).toHaveBeenCalledWith('ana@exemplo.com')
    })
    expect(body).toEqual({
      displayName: 'Ana Souza',
      email: 'ana@exemplo.com',
      password: 'correct horse battery staple',
      acceptTerms: true,
      termsVersion: '2026-12',
    })
  })

  it('validates on the client with a summary for several errors', async () => {
    const user = userEvent.setup()
    await renderWithRouter(<SignupForm onSuccess={vi.fn()} />)

    await user.type(screen.getByLabelText('Senha'), 'curta')
    await user.click(screen.getByRole('button', { name: 'Criar conta' }))

    expect(await screen.findByText('Corrija 4 campos:')).toBeInTheDocument()
    expect(screen.getAllByText('A senha deve ter pelo menos 10 caracteres.').length).toBeGreaterThan(0)
    expect(screen.getByLabelText('Nome')).toHaveFocus()
    expect(screen.getByRole('link', { name: /Nome: Informe seu nome/ })).toHaveAttribute(
      'href',
      '#field-displayName',
    )
  })

  it('accepts a 10-character password without composition rules (AC-05)', async () => {
    server.use(
      http.post('*/api/v1/auth/signup', () =>
        HttpResponse.json({ status: 'accepted', message: 'ok' }, { status: 202 }),
      ),
    )
    const onSuccess = vi.fn()
    const user = userEvent.setup()
    await renderWithRouter(<SignupForm onSuccess={onSuccess} />)

    await fill(user, 'zqxwvutsrp')
    await user.click(screen.getByRole('button', { name: 'Criar conta' }))

    await waitFor(() => {
      expect(onSuccess).toHaveBeenCalled()
    })
  })

  it('maps the server password policy error to the password field (AC-04)', async () => {
    server.use(
      http.post('*/api/v1/auth/signup', () =>
        problem(400, 'auth.password_policy', {
          errors: { password: ['Esta senha é muito comum. Escolha outra.'] },
        }),
      ),
    )
    const user = userEvent.setup()
    await renderWithRouter(<SignupForm onSuccess={vi.fn()} />)

    await fill(user, 'password1234')
    await user.click(screen.getByRole('button', { name: 'Criar conta' }))

    expect(await screen.findByText('Esta senha é muito comum. Escolha outra.')).toBeInTheDocument()
    expect(screen.getByLabelText('Senha')).toHaveAttribute('aria-invalid', 'true')
    expect(screen.getByLabelText('Senha')).toHaveFocus()
    expect(screen.queryByRole('alert')).not.toBeInTheDocument()
  })

  it('rejects a password containing the e-mail before calling the API', async () => {
    const user = userEvent.setup()
    await renderWithRouter(<SignupForm onSuccess={vi.fn()} />)

    await fill(user, 'xx-ana@exemplo.com-xx')
    await user.click(screen.getByRole('button', { name: 'Criar conta' }))

    expect(await screen.findByText('A senha não pode conter o seu e-mail.')).toBeInTheDocument()
  })

  it('has no serious accessibility violations', async () => {
    const user = userEvent.setup()
    const { container } = await renderWithRouter(<SignupForm onSuccess={vi.fn()} />)
    await user.click(screen.getByRole('button', { name: 'Criar conta' }))
    await screen.findByText('Corrija 4 campos:')

    expect(await seriousA11yViolations(container)).toEqual([])
  })
})
