import { errorMessages, messageFor, messageForCode } from './messages'
import { ApiError } from './problem'

// UX.AC-09: every API error code the SPA consumes has a pt-BR message (AUTH README §4, API-000 §4).
const consumedCodes = [
  'auth.invalid_credentials',
  'auth.email_not_verified',
  'auth.token_invalid',
  'auth.password_policy',
  'auth.current_password_invalid',
  'auth.password_not_set',
  'auth.unauthenticated',
  'auth.token_expired',
  'auth.session_invalid',
  'csrf.invalid',
  'validation.failed',
  'rate_limited',
  'resource.not_found',
]

describe('error messages', () => {
  it.each(consumedCodes)('has a message for %s', (code) => {
    expect(Object.keys(errorMessages)).toContain(code)
    expect(messageForCode(code)).not.toBe(errorMessages.unknown)
  })

  it('never shows server text for unknown codes', () => {
    expect(messageFor(new ApiError(500, { code: 'internal.boom', detail: 'stack trace…' }))).toBe(
      errorMessages.unknown,
    )
  })

  it('includes Retry-After in the rate limit message', () => {
    expect(messageFor(new ApiError(429, { code: 'rate_limited' }, 42))).toBe(
      'Muitas tentativas. Tente novamente em 42 segundos.',
    )
  })
})
