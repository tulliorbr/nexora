import { zodResolver } from '@hookform/resolvers/zod'
import { Link } from '@tanstack/react-router'
import { useState } from 'react'
import { useForm } from 'react-hook-form'
import { isApiError } from '@/shared/api/problem'
import { Alert } from '@/shared/ui/alert'
import { ErrorSummary } from '@/shared/ui/error-summary'
import { FormField } from '@/shared/ui/form-field'
import { Input } from '@/shared/ui/input'
import { SubmitButton } from '@/shared/ui/submit-button'
import { useResetPassword } from './mutations'
import { PASSWORD_MIN, type ResetPasswordValues, resetPasswordSchema } from './schemas'
import { applyServerErrors, focusFirstInvalid } from './server-errors'

const labels = { newPassword: 'Nova senha', confirmPassword: 'Confirmação' } as const

/** AUTH-004: sets a new password with the token from the link; success leads to login (FR-06). */
export function ResetPasswordForm({
  token,
  onSuccess,
}: {
  token: string | undefined
  onSuccess: () => void
}) {
  const form = useForm<ResetPasswordValues>({
    resolver: zodResolver(resetPasswordSchema),
    defaultValues: { newPassword: '', confirmPassword: '' },
    shouldFocusError: false,
  })
  const reset = useResetPassword()
  const [formError, setFormError] = useState<string>()
  const [tokenInvalid, setTokenInvalid] = useState(token === undefined)
  const { errors } = form.formState

  const onSubmit = form.handleSubmit(
    async (values) => {
      if (!token) return
      setFormError(undefined)
      try {
        await reset.mutateAsync({ token, newPassword: values.newPassword })
        onSuccess()
      } catch (error) {
        if (isApiError(error) && error.code === 'auth.token_invalid') {
          setTokenInvalid(true)
          return
        }
        setFormError(applyServerErrors(form, error, ['newPassword']))
      }
    },
    focusFirstInvalid(form, ['newPassword', 'confirmPassword']),
  )

  if (tokenInvalid) {
    return (
      <div className="space-y-4">
        <Alert variant="error">Este link é inválido ou expirou. Solicite um novo.</Alert>
        <p className="text-center text-sm">
          <Link to="/forgot-password" className="underline underline-offset-4">
            Pedir novo link
          </Link>
        </p>
      </div>
    )
  }

  return (
    <form noValidate onSubmit={(event) => void onSubmit(event)} className="space-y-4">
      {formError ? <Alert variant="error">{formError}</Alert> : null}
      <ErrorSummary errors={errors} labels={labels} />
      <FormField
        name="newPassword"
        label="Nova senha"
        error={errors.newPassword}
        description={`Use pelo menos ${PASSWORD_MIN} caracteres.`}
      >
        {(control) => (
          <Input {...control} type="password" autoComplete="new-password" {...form.register('newPassword')} />
        )}
      </FormField>
      <FormField name="confirmPassword" label="Confirme a nova senha" error={errors.confirmPassword}>
        {(control) => (
          <Input
            {...control}
            type="password"
            autoComplete="new-password"
            {...form.register('confirmPassword')}
          />
        )}
      </FormField>
      <SubmitButton pending={reset.isPending} pendingText="Salvando…">
        Redefinir senha
      </SubmitButton>
    </form>
  )
}
