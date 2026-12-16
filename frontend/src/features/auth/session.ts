import { type QueryClient, queryOptions } from '@tanstack/react-query'
import { api } from '@/shared/api/client'
import { ApiError, call } from '@/shared/api/problem'
import type { components } from '@/shared/api/schema'

export type Me = components['schemas']['MeResponse']
export type LoginResponse = components['schemas']['LoginResponse']

export const authKeys = {
  all: ['auth'] as const,
  session: () => [...authKeys.all, 'session'] as const,
}

let csrfRequest: Promise<void> | undefined

/**
 * Issues/renews the antiforgery pair (AUTH README §2.4). Called once at boot and again after login/logout.
 * Only the JS-readable `XSRF-TOKEN` cookie is involved; session tokens stay HttpOnly (NFR-SEC-03).
 */
export function ensureCsrf(options: { renew?: boolean } = {}): Promise<void> {
  if (options.renew || !csrfRequest) {
    csrfRequest = call(api.GET('/api/v1/auth/csrf')).then(
      () => undefined,
      (error: unknown) => {
        csrfRequest = undefined
        throw error
      },
    )
  }
  return csrfRequest
}

/** Test hook: forget the memoised antiforgery request. */
export function resetCsrfForTests() {
  csrfRequest = undefined
}

/** Current user, or `null` when anonymous (AUTH-003.FR-11). Refresh arrives with T-2.3; until then 401 ⇒ anonymous. */
export async function fetchSession(signal?: AbortSignal): Promise<Me | null> {
  try {
    return await call(api.GET('/api/v1/auth/me', { signal: signal ?? null }))
  } catch (error) {
    if (error instanceof ApiError && error.status === 401) return null
    throw error
  }
}

export const sessionQuery = queryOptions({
  queryKey: authKeys.session(),
  queryFn: ({ signal }) => fetchSession(signal),
  staleTime: 60_000,
  retry: false,
})

/** Session boot (AUTH-003.FR-11): antiforgery pair and current user, before the first route renders. */
export async function bootSession(queryClient: QueryClient): Promise<Me | null> {
  const [, me] = await Promise.all([
    ensureCsrf(),
    queryClient.query({ ...sessionQuery, staleTime: 'static' }),
  ])
  return me
}

/** Drops every cached query (no data from the previous user may survive — AUTH-003.FR-12) and marks the session anonymous. */
export function clearSession(queryClient: QueryClient) {
  queryClient.clear()
  queryClient.setQueryData(authKeys.session(), null)
}
