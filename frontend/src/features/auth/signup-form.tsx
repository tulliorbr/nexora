import { zodResolver } from '@hookform/resolvers/zod'
import { Link } from '@tanstack/react-router'
import { useState } from 'react'
import { useForm } from 'react-hook-form'
import { Alert } from '@/shared/ui/alert'
import { ErrorSummary } from '@/shared/ui/error-summary'
import { FormField } from '@/shared/ui/form-field'
import { Input } from '@/shared/ui/input'
import { SubmitButton } from '@/shared/ui/submit-button'
import { useSignup } from './mutations'
import { PASSWORD_MIN, type SignupValues, signupSchema } from './schemas'
import { applyServerErrors, focusFirstInvalid } from './server-errors'

const fieldOrder = ['displayName', 'email', 'password', 'acceptTerms'] as const
const labels = { displayName: 'Nome', email: 'E-mail', password: 'Senha', acceptTerms: 'Termos' } as const

/** AUTH-001: sign-up form. Success never authenticates; the SPA shows "check your e-mail" (FR-07). */
export function SignupForm({ onSuccess }: { onSuccess: (email: string) => void }) {
  const form = useForm<SignupValues>({
    resolver: zodResolver(signupSchema),
    defaultValues: { displayName: '', email: '', password: '', acceptTerms: false },
    shouldFocusError: false,
  })
  const signup = useSignup()
  const [formError, setFormError] = useState<string>()
  const { errors } = form.formState

  const onSubmit = form.handleSubmit(
    async (values) => {
      setFormError(undefined)
      try {
        await signup.mutateAsync(values)
        onSuccess(values.email)
      } catch (error) {
        setFormError(applyServerErrors(form, error, fieldOrder))
      }
    },
    focusFirstInvalid(form, fieldOrder),
  )

  return (
    <div className="space-y-6">
      <form noValidate onSubmit={(event) => void onSubmit(event)} className="space-y-4">
        {formError ? <Alert variant="error">{formError}</Alert> : null}
        <ErrorSummary errors={errors} labels={labels} />
        <FormField name="displayName" label="Nome" error={errors.displayName}>
          {(control) => <Input {...control} autoComplete="name" {...form.register('displayName')} />}
        </FormField>
        <FormField name="email" label="E-mail" error={errors.email}>
          {(control) => (
            <Input
              {...control}
              type="email"
              autoComplete="email"
              inputMode="email"
              {...form.register('email')}
            />
          )}
        </FormField>
        <FormField
          name="password"
          label="Senha"
          error={errors.password}
          description={`Use pelo menos ${PASSWORD_MIN} caracteres. Uma frase longa é fácil de lembrar e difícil de adivinhar.`}
        >
          {(control) => (
            <Input {...control} type="password" autoComplete="new-password" {...form.register('password')} />
          )}
        </FormField>
        <div className="space-y-2">
          <div className="flex items-start gap-3">
            <input
              id="field-acceptTerms"
              type="checkbox"
              className="mt-1 size-5 accent-primary"
              aria-invalid={Boolean(errors.acceptTerms)}
              aria-describedby={errors.acceptTerms ? 'field-acceptTerms-error' : undefined}
              {...form.register('acceptTerms')}
            />
            <label htmlFor="field-acceptTerms" className="text-sm">
              Li e aceito os termos de uso e a política de privacidade.
            </label>
          </div>
          {errors.acceptTerms?.message ? (
            <p id="field-acceptTerms-error" className="text-sm text-destructive">
              {errors.acceptTerms.message}
            </p>
          ) : null}
        </div>
        <SubmitButton pending={signup.isPending} pendingText="Criando conta…">
          Criar conta
        </SubmitButton>
      </form>
      <p className="text-center text-sm text-muted-foreground">
        Já tem conta?{' '}
        <Link to="/login" className="font-medium text-foreground underline underline-offset-4">
          Entrar
        </Link>
      </p>
    </div>
  )
}
