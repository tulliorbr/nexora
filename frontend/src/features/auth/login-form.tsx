import { zodResolver } from '@hookform/resolvers/zod'
import { Link } from '@tanstack/react-router'
import { useState } from 'react'
import { useForm } from 'react-hook-form'
import { isApiError } from '@/shared/api/problem'
import { Alert } from '@/shared/ui/alert'
import { FormField } from '@/shared/ui/form-field'
import { Input } from '@/shared/ui/input'
import { SubmitButton } from '@/shared/ui/submit-button'
import { useLogin } from './mutations'
import { ResendVerification } from './resend-verification'
import { type LoginValues, loginSchema } from './schemas'
import { applyServerErrors } from './server-errors'
import type { LoginResponse } from './session'

/** AUTH-003: generic failure message; unverified accounts get a resend option (FR-04). */
export function LoginForm({ onSuccess }: { onSuccess: (response: LoginResponse) => void }) {
  const form = useForm<LoginValues>({
    resolver: zodResolver(loginSchema),
    defaultValues: { email: '', password: '' },
  })
  const login = useLogin()
  const [formError, setFormError] = useState<string>()
  const [unverifiedEmail, setUnverifiedEmail] = useState<string>()
  const { errors } = form.formState

  const onSubmit = form.handleSubmit(async (values) => {
    setFormError(undefined)
    setUnverifiedEmail(undefined)
    try {
      onSuccess(await login.mutateAsync(values))
    } catch (error) {
      if (isApiError(error) && error.code === 'auth.email_not_verified') {
        setUnverifiedEmail(values.email)
      }
      setFormError(applyServerErrors(form, error, ['email', 'password']))
      form.resetField('password', { keepError: true })
    }
  })

  return (
    <div className="space-y-6">
      <form noValidate onSubmit={(event) => void onSubmit(event)} className="space-y-4">
        {formError ? <Alert variant="error">{formError}</Alert> : null}
        <FormField name="email" label="E-mail" error={errors.email}>
          {(control) => (
            <Input
              {...control}
              type="email"
              autoComplete="username"
              inputMode="email"
              {...form.register('email')}
            />
          )}
        </FormField>
        <FormField name="password" label="Senha" error={errors.password}>
          {(control) => (
            <Input
              {...control}
              type="password"
              autoComplete="current-password"
              {...form.register('password')}
            />
          )}
        </FormField>
        <div className="flex justify-end text-sm">
          <Link to="/forgot-password" className="underline underline-offset-4">
            Esqueci a senha
          </Link>
        </div>
        <SubmitButton pending={login.isPending} pendingText="Entrando…">
          Entrar
        </SubmitButton>
      </form>
      {unverifiedEmail ? <ResendVerification email={unverifiedEmail} /> : null}
      <p className="text-center text-sm text-muted-foreground">
        Ainda não tem conta?{' '}
        <Link to="/signup" className="font-medium text-foreground underline underline-offset-4">
          Criar conta
        </Link>
      </p>
    </div>
  )
}
