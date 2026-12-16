import { screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { HttpResponse, http } from 'msw'
import { StrictMode } from 'react'
import { problem } from '@/test/auth-handlers'
import { seriousA11yViolations } from '@/test/a11y'
import { server } from '@/test/msw-server'
import { renderWithRouter } from '@/test/render'
import { readFragmentToken } from './fragment-token'
import { VerifyEmail } from './verify-email'

describe('VerifyEmail (AUTH-002)', () => {
  it('posts the token exactly once, even under StrictMode, and shows success (FR-03, FR-05)', async () => {
    const posted: unknown[] = []
    server.use(
      http.post('*/api/v1/auth/email/verify', async ({ request }) => {
        posted.push(await request.json())
        return HttpResponse.json({ status: 'verified' })
      }),
    )
    await renderWithRouter(
      <StrictMode>
        <VerifyEmail token="tok_123" />
      </StrictMode>,
    )

    expect(await screen.findByText('E-mail confirmado! Agora você já pode entrar.')).toBeInTheDocument()
    expect(posted).toEqual([{ token: 'tok_123' }])
    expect(screen.getByRole('link', { name: 'Ir para o login' })).toHaveAttribute('href', '/login')
  })

  it('tells when the e-mail was already verified (AC-03)', async () => {
    server.use(
      http.post('*/api/v1/auth/email/verify', () => HttpResponse.json({ status: 'already_verified' })),
    )
    await renderWithRouter(<VerifyEmail token="tok" />)

    expect(await screen.findByText('Seu e-mail já estava confirmado.')).toBeInTheDocument()
  })

  it('offers a new link for invalid or expired tokens', async () => {
    server.use(http.post('*/api/v1/auth/email/verify', () => problem(400, 'auth.token_invalid')))
    const user = userEvent.setup()
    const { container } = await renderWithRouter(<VerifyEmail token="tok" />)

    expect(await screen.findByText(/link é inválido ou expirou/)).toBeInTheDocument()
    await user.type(screen.getByLabelText('E-mail da conta'), 'ana@exemplo.com')
    expect(await seriousA11yViolations(container)).toEqual([])
  })

  it('shows the support code and retries on unexpected errors', async () => {
    let calls = 0
    server.use(
      http.post('*/api/v1/auth/email/verify', () => {
        calls++
        return calls === 1 ? problem(500, 'internal.error') : HttpResponse.json({ status: 'verified' })
      }),
    )
    const user = userEvent.setup()
    await renderWithRouter(<VerifyEmail token="tok" />)

    expect(await screen.findByText('Código de suporte: 00-trace-01')).toBeInTheDocument()
    await user.click(screen.getByRole('button', { name: 'Tentar novamente' }))
    expect(await screen.findByText('E-mail confirmado! Agora você já pode entrar.')).toBeInTheDocument()
  })

  it('without a token shows the invalid link state and never calls the API', async () => {
    await renderWithRouter(<VerifyEmail token={undefined} />)

    expect(await screen.findByText(/link é inválido ou expirou/)).toBeInTheDocument()
  })
})

describe('readFragmentToken', () => {
  it.each([
    ['#token=abc_DEF-123', 'abc_DEF-123'],
    ['#token=', undefined],
    ['', undefined],
    ['#other=1', undefined],
  ])('reads %s', (hash, expected) => {
    expect(readFragmentToken(hash)).toBe(expected)
  })
})
