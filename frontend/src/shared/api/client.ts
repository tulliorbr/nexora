import createClient, { type Middleware } from 'openapi-fetch'
import { readCookie } from '@/shared/lib/cookies'
import type { paths } from './schema'

const UNSAFE_METHODS = new Set(['POST', 'PUT', 'PATCH', 'DELETE'])
export const CSRF_COOKIE = 'XSRF-TOKEN'
export const CSRF_HEADER = 'X-XSRF-TOKEN'

/** Adds the antiforgery header to state-changing requests (AUTH README §2.4). Never touches session tokens. */
export const csrfMiddleware: Middleware = {
  onRequest({ request }) {
    if (UNSAFE_METHODS.has(request.method.toUpperCase())) {
      const token = readCookie(CSRF_COOKIE)
      if (token) request.headers.set(CSRF_HEADER, token)
    }
    return request
  },
}

/** Typed client generated from contracts/openapi.json (ADR-010). Same origin: cookies are sent automatically. */
export const api = createClient<paths>({
  baseUrl: globalThis.location.origin,
  credentials: 'same-origin',
  // Resolve fetch per call (not at import time) so instrumentation and test interceptors are honoured.
  fetch: (request) => globalThis.fetch(request),
})
api.use(csrfMiddleware)
