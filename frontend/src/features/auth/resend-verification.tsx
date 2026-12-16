import { zodResolver } from '@hookform/resolvers/zod'
import { useState } from 'react'
import { useForm } from 'react-hook-form'
import { Alert } from '@/shared/ui/alert'
import { Button } from '@/shared/ui/button'
import { FormField } from '@/shared/ui/form-field'
import { Input } from '@/shared/ui/input'
import { useResendVerification } from './mutations'
import { type EmailOnlyValues, emailOnlySchema } from './schemas'
import { applyServerErrors } from './server-errors'

/**
 * AUTH-002.FR-06: resend the verification link. The answer is the same whether or not the account exists, so
 * the confirmation text is generic. Without a known e-mail (e.g. after a reload) the field is editable.
 */
export function ResendVerification({ email }: { email?: string | undefined }) {
  const form = useForm<EmailOnlyValues>({
    resolver: zodResolver(emailOnlySchema),
    defaultValues: { email: email ?? '' },
  })
  const resend = useResendVerification()
  const [message, setMessage] = useState<{ kind: 'success' | 'error'; text: string }>()

  const onSubmit = form.handleSubmit(async (values) => {
    setMessage(undefined)
    try {
      await resend.mutateAsync(values.email)
      setMessage({
        kind: 'success',
        text: 'Se houver uma conta pendente para este e-mail, enviaremos um novo link em instantes.',
      })
    } catch (error) {
      const text = applyServerErrors(form, error, ['email'])
      if (text) setMessage({ kind: 'error', text })
    }
  })

  return (
    <form
      noValidate
      onSubmit={(event) => void onSubmit(event)}
      className="space-y-3"
      aria-label="Reenviar link de confirmação"
    >
      {email ? (
        <input type="hidden" {...form.register('email')} />
      ) : (
        <FormField name="resend-email" label="E-mail da conta" error={form.formState.errors.email}>
          {(control) => <Input {...control} type="email" autoComplete="email" {...form.register('email')} />}
        </FormField>
      )}
      <Button type="submit" variant="outline" className="w-full" aria-disabled={resend.isPending}>
        {resend.isPending ? 'Enviando…' : 'Reenviar link de confirmação'}
      </Button>
      {message ? <Alert variant={message.kind}>{message.text}</Alert> : null}
    </form>
  )
}
