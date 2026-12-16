import { z } from 'zod'

/** Mirrors the server policy (AUTH-001.BR-01) for immediate feedback; the server remains the authority (common list, e-mail). */
export const PASSWORD_MIN = 10
export const PASSWORD_MAX = 128

const segmenter = new Intl.Segmenter('pt-BR', { granularity: 'grapheme' })

/** Counts user-perceived characters, as the server does (text elements), so emoji count once. */
export function passwordLength(value: string): number {
  return [...segmenter.segment(value)].length
}

export const newPasswordSchema = z
  .string()
  .refine(
    (value) => passwordLength(value) >= PASSWORD_MIN,
    `A senha deve ter pelo menos ${PASSWORD_MIN} caracteres.`,
  )
  .refine(
    (value) => passwordLength(value) <= PASSWORD_MAX,
    `A senha deve ter no máximo ${PASSWORD_MAX} caracteres.`,
  )

export const emailSchema = z
  .string()
  .trim()
  .min(1, 'Informe seu e-mail.')
  .max(254, 'E-mail longo demais.')
  .pipe(z.email('Informe um e-mail válido.'))

export const loginSchema = z.object({
  email: emailSchema,
  password: z.string().min(1, 'Informe sua senha.'),
})
export type LoginValues = z.infer<typeof loginSchema>

export const signupSchema = z
  .object({
    displayName: z.string().trim().min(1, 'Informe seu nome.').max(100, 'Use no máximo 100 caracteres.'),
    email: emailSchema,
    password: newPasswordSchema,
    acceptTerms: z
      .boolean()
      .refine((value) => value, 'Aceite os termos de uso e a política de privacidade para continuar.'),
  })
  .superRefine((values, ctx) => {
    const email = values.email.trim().toLowerCase()
    if (email && values.password.toLowerCase().includes(email)) {
      ctx.addIssue({ code: 'custom', path: ['password'], message: 'A senha não pode conter o seu e-mail.' })
    }
  })
export type SignupValues = z.infer<typeof signupSchema>

export const emailOnlySchema = z.object({ email: emailSchema })
export type EmailOnlyValues = z.infer<typeof emailOnlySchema>

export const resetPasswordSchema = z
  .object({
    newPassword: newPasswordSchema,
    confirmPassword: z.string(),
  })
  .refine((values) => values.newPassword === values.confirmPassword, {
    path: ['confirmPassword'],
    error: 'As senhas não conferem.',
  })
export type ResetPasswordValues = z.infer<typeof resetPasswordSchema>

/** Version of the terms shown at sign-up (AUTH-001.FR-03); must match `Identity:Terms:CurrentVersion`. */
export const TERMS_VERSION = '2026-12'
