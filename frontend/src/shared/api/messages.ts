import type { ApiError } from './problem'

/**
 * pt-BR messages for every API error `code` the SPA consumes (UX.AC-09, specs/12-api-contracts §4).
 * Authentication messages stay generic on purpose (AUTH-007: no account enumeration).
 */
export const errorMessages = {
  'auth.invalid_credentials': 'E-mail ou senha inválidos.',
  'auth.email_not_verified': 'Confirme seu e-mail para entrar. Podemos reenviar o link.',
  'auth.token_invalid': 'Este link é inválido ou expirou. Solicite um novo.',
  'auth.password_policy': 'A senha não atende à política.',
  'auth.current_password_invalid': 'A senha atual está incorreta.',
  'auth.password_not_set': 'Sua conta não tem senha. Use "Esqueci a senha" para definir uma.',
  'auth.unauthenticated': 'Entre para continuar.',
  'auth.token_expired': 'Sua sessão expirou. Entre novamente.',
  'auth.session_invalid': 'Sua sessão foi encerrada. Entre novamente.',
  'csrf.invalid': 'Sua página ficou desatualizada por segurança. Recarregue e tente de novo.',
  'validation.failed': 'Verifique os campos destacados.',
  rate_limited: 'Muitas tentativas. Aguarde um pouco e tente novamente.',
  'resource.not_found': 'Não encontramos o que você procurava.',
  network: 'Não foi possível falar com o servidor. Verifique sua conexão.',
  unknown: 'Algo deu errado. Tente novamente.',
} as const satisfies Record<string, string>

export type KnownErrorCode = keyof typeof errorMessages

export function messageForCode(code: string): string {
  return code in errorMessages ? errorMessages[code as KnownErrorCode] : errorMessages.unknown
}

/** Message for an error shown to the user; the server text is never shown for unknown codes. */
export function messageFor(error: ApiError): string {
  if (error.code === 'rate_limited' && error.retryAfterSeconds !== undefined) {
    return `Muitas tentativas. Tente novamente em ${error.retryAfterSeconds} segundos.`
  }
  return messageForCode(error.code)
}
