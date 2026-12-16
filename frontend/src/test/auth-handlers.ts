import { HttpResponse, http } from 'msw'

export const me = {
  id: '0193f1a0-0000-7000-8000-000000000001',
  displayName: 'Ana Souza',
  email: 'ana@exemplo.com',
  loginMethods: ['password'],
  lastActiveOrganizationId: null,
}

export function problem(status: number, code: string, extra: Record<string, unknown> = {}) {
  return HttpResponse.json(
    { type: 'about:blank', title: code, status, code, traceId: '00-trace-01', ...extra },
    { status, headers: { 'Content-Type': 'application/problem+json' } },
  )
}

/** Anonymous session by default: /csrf sets the JS-readable cookie, /me answers 401. */
const csrfHandler = http.get('*/api/v1/auth/csrf', () => {
  document.cookie = 'XSRF-TOKEN=test-csrf; path=/'
  return new HttpResponse(null, { status: 204 })
})

export const anonymousHandlers = [
  csrfHandler,
  http.get('*/api/v1/auth/me', () => problem(401, 'auth.unauthenticated')),
]

export const authenticatedHandlers = [csrfHandler, http.get('*/api/v1/auth/me', () => HttpResponse.json(me))]
