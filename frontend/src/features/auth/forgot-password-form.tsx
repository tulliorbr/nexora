import { zodResolver } from '@hookform/resolvers/zod'
import { Link } from '@tanstack/react-router'
import { useState } from 'react'
import { useForm } from 'react-hook-form'
import { Alert } from '@/shared/ui/alert'
import { FormField } from '@/shared/ui/form-field'
import { Input } from '@/shared/ui/input'
import { SubmitButton } from '@/shared/ui/submit-button'
import { useForgotPassword } from './mutations'
import { type EmailOnlyValues, emailOnlySchema } from './schemas'
import { applyServerErrors } from './server-errors'

/** AUTH-004.FR-01: the confirmation is identical whether or not the e-mail has an account. */
export function ForgotPasswordForm() {
  const form = useForm<EmailOnlyValues>({
    resolver: zodResolver(emailOnlySchema),
    defaultValues: { email: '' },
  })
  const forgot = useForgotPassword()
  const [sent, setSent] = useState(false)
  const [formError, setFormError] = useState<string>()

  const onSubmit = form.handleSubmit(async (values) => {
    setFormError(undefined)
    try {
      await forgot.mutateAsync(values.email)
      setSent(true)
    } catch (error) {
      setFormError(applyServerErrors(form, error, ['email']))
    }
  })

  if (sent) {
    return (
      <div className="space-y-4">
        <Alert variant="success">
          Se existir uma conta para este e-mail, enviaremos um link para redefinir a senha. O link vale por 30
          minutos.
        </Alert>
        <p className="text-center text-sm">
          <Link to="/login" className="underline underline-offset-4">
            Voltar para o login
          </Link>
        </p>
      </div>
    )
  }

  return (
    <form noValidate onSubmit={(event) => void onSubmit(event)} className="space-y-4">
      {formError ? <Alert variant="error">{formError}</Alert> : null}
      <FormField name="email" label="E-mail" error={form.formState.errors.email}>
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
      <SubmitButton pending={forgot.isPending} pendingText="Enviando…">
        Enviar link
      </SubmitButton>
      <p className="text-center text-sm">
        <Link to="/login" className="underline underline-offset-4">
          Voltar para o login
        </Link>
      </p>
    </form>
  )
}
