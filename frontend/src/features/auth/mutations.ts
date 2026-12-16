import { useMutation, useQueryClient } from '@tanstack/react-query'
import { api } from '@/shared/api/client'
import { call } from '@/shared/api/problem'
import { broadcastAuth } from './broadcast'
import { TERMS_VERSION, type LoginValues, type SignupValues } from './schemas'
import { authKeys, clearSession, ensureCsrf, sessionQuery } from './session'

export function useLogin() {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: async (values: LoginValues) => {
      const response = await call(api.POST('/api/v1/auth/login', { body: values }))
      // New session: drop anything cached for the anonymous state, renew the antiforgery pair, load /me.
      queryClient.removeQueries({ queryKey: authKeys.session() })
      await ensureCsrf({ renew: true })
      await queryClient.query(sessionQuery)
      broadcastAuth({ type: 'login' })
      return response
    },
  })
}

export function useLogout() {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: async () => {
      try {
        await call(api.POST('/api/v1/auth/logout'))
      } finally {
        // Even if the request fails the local state is cleared; the server logout is idempotent (AUTH-003.FR-10).
        clearSession(queryClient)
        broadcastAuth({ type: 'logout' })
        await ensureCsrf({ renew: true }).catch(() => undefined)
      }
    },
  })
}

export function useSignup() {
  return useMutation({
    mutationFn: (values: SignupValues) =>
      call(
        api.POST('/api/v1/auth/signup', {
          body: {
            displayName: values.displayName.trim(),
            email: values.email,
            password: values.password,
            acceptTerms: values.acceptTerms,
            termsVersion: TERMS_VERSION,
          },
        }),
      ),
  })
}

export function useResendVerification() {
  return useMutation({
    mutationFn: (email: string) => call(api.POST('/api/v1/auth/email/resend', { body: { email } })),
  })
}

export function useVerifyEmail() {
  return useMutation({
    mutationFn: (token: string) => call(api.POST('/api/v1/auth/email/verify', { body: { token } })),
  })
}

export function useForgotPassword() {
  return useMutation({
    mutationFn: (email: string) => call(api.POST('/api/v1/auth/password/forgot', { body: { email } })),
  })
}

export function useResetPassword() {
  return useMutation({
    mutationFn: (input: { token: string; newPassword: string }) =>
      call(api.POST('/api/v1/auth/password/reset', { body: input })),
  })
}
