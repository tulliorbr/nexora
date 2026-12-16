import { Link } from '@tanstack/react-router'
import { useEffect, useRef } from 'react'
import { isApiError } from '@/shared/api/problem'
import { messageFor } from '@/shared/api/messages'
import { Alert } from '@/shared/ui/alert'
import { Button } from '@/shared/ui/button'
import { useVerifyEmail } from './mutations'
import { ResendVerification } from './resend-verification'

/**
 * AUTH-002: confirms the e-mail by POST (never on GET, FR-03) as soon as the page opens; on success leads to login
 * (FR-05); on an invalid/expired/used token offers a new link.
 */
export function VerifyEmail({ token }: { token: string | undefined }) {
  const verify = useVerifyEmail()
  const started = useRef(false)

  useEffect(() => {
    if (!token || started.current) return
    started.current = true // StrictMode runs effects twice; the token must be posted once
    verify.mutate(token)
  }, [token, verify])

  if (!token || (verify.isError && isApiError(verify.error) && verify.error.code === 'auth.token_invalid')) {
    return (
      <div className="space-y-4">
        <Alert variant="error">Este link é inválido ou expirou. Solicite um novo abaixo.</Alert>
        <ResendVerification />
      </div>
    )
  }

  if (verify.isError) {
    return (
      <div className="space-y-4">
        <Alert variant="error">
          {isApiError(verify.error) ? messageFor(verify.error) : 'Algo deu errado. Tente novamente.'}
          {isApiError(verify.error) && verify.error.traceId ? (
            <span className="mt-1 block text-xs">Código de suporte: {verify.error.traceId}</span>
          ) : null}
        </Alert>
        <Button
          variant="outline"
          className="w-full"
          onClick={() => {
            verify.mutate(token)
          }}
        >
          Tentar novamente
        </Button>
      </div>
    )
  }

  if (verify.isSuccess) {
    return (
      <div className="space-y-4">
        <Alert variant="success">
          {verify.data.status === 'already_verified'
            ? 'Seu e-mail já estava confirmado.'
            : 'E-mail confirmado! Agora você já pode entrar.'}
        </Alert>
        <Button asChild className="w-full">
          <Link to="/login">Ir para o login</Link>
        </Button>
      </div>
    )
  }

  return (
    <p role="status" className="text-sm text-muted-foreground">
      Confirmando seu e-mail…
    </p>
  )
}
