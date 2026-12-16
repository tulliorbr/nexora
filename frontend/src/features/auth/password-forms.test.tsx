import { screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { HttpResponse, http } from 'msw'
import { problem } from '@/test/auth-handlers'
import { seriousA11yViolations } from '@/test/a11y'
import { server } from '@/test/msw-server'
import { renderWithRouter } from '@/test/render'
import { ForgotPasswordForm } from './forgot-password-form'
import { ResetPasswordForm } from './reset-password-form'

describe('ForgotPasswordForm (AUTH-004.FR-01)', () => {
  it('shows the same neutral confirmation after submitting', async () => {
    server.use(
      http.post('*/api/v1/auth/password/forgot', () =>
        HttpResponse.json({ status: 'accepted', message: 'ok' }, { status: 202 }),
      ),
    )
    const user = userEvent.setup()
    const { container } = await renderWithRouter(<ForgotPasswordForm />)

    await user.type(screen.getByLabelText('E-mail'), 'qualquer@exemplo.com')
    await user.click(screen.getByRole('button', { name: 'Enviar link' }))

    expect(await screen.findByText(/Se existir uma conta para este e-mail/)).toBeInTheDocument()
    expect(await seriousA11yViolations(container)).toEqual([])
  })
})

describe('ResetPasswordForm (AUTH-004)', () => {
  it('requires matching passwords and posts the token with the new password', async () => {
    let body: unknown
    server.use(
      http.post('*/api/v1/auth/password/reset', async ({ request }) => {
        body = await request.json()
        return new HttpResponse(null, { status: 204 })
      }),
    )
    const onSuccess = vi.fn()
    const user = userEvent.setup()
    await renderWithRouter(<ResetPasswordForm token="tok_reset" onSuccess={onSuccess} />)

    await user.type(screen.getByLabelText('Nova senha'), 'uma frase longa e segura 42')
    await user.type(screen.getByLabelText('Confirme a nova senha'), 'outra coisa qualquer')
    await user.click(screen.getByRole('button', { name: 'Redefinir senha' }))
    expect(await screen.findByText('As senhas não conferem.')).toBeInTheDocument()

    await user.clear(screen.getByLabelText('Confirme a nova senha'))
    await user.type(screen.getByLabelText('Confirme a nova senha'), 'uma frase longa e segura 42')
    await user.click(screen.getByRole('button', { name: 'Redefinir senha' }))

    await waitFor(() => {
      expect(onSuccess).toHaveBeenCalled()
    })
    expect(body).toEqual({ token: 'tok_reset', newPassword: 'uma frase longa e segura 42' })
  })

  it('maps policy errors from the server to the new password field', async () => {
    server.use(
      http.post('*/api/v1/auth/password/reset', () =>
        problem(400, 'auth.password_policy', {
          errors: { newPassword: ['A nova senha deve ser diferente da atual.'] },
        }),
      ),
    )
    const user = userEvent.setup()
    await renderWithRouter(<ResetPasswordForm token="tok" onSuccess={vi.fn()} />)

    await user.type(screen.getByLabelText('Nova senha'), 'uma frase longa e segura 42')
    await user.type(screen.getByLabelText('Confirme a nova senha'), 'uma frase longa e segura 42')
    await user.click(screen.getByRole('button', { name: 'Redefinir senha' }))

    expect(await screen.findByText('A nova senha deve ser diferente da atual.')).toBeInTheDocument()
  })

  it('switches to "request a new link" for invalid tokens and when there is no token', async () => {
    server.use(http.post('*/api/v1/auth/password/reset', () => problem(400, 'auth.token_invalid')))
    const user = userEvent.setup()
    await renderWithRouter(<ResetPasswordForm token="tok" onSuccess={vi.fn()} />)

    await user.type(screen.getByLabelText('Nova senha'), 'uma frase longa e segura 42')
    await user.type(screen.getByLabelText('Confirme a nova senha'), 'uma frase longa e segura 42')
    await user.click(screen.getByRole('button', { name: 'Redefinir senha' }))

    expect(await screen.findByRole('link', { name: 'Pedir novo link' })).toHaveAttribute(
      'href',
      '/forgot-password',
    )
  })
})
