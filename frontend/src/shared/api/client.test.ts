import { CSRF_HEADER, csrfMiddleware } from './client'

type OnRequest = NonNullable<typeof csrfMiddleware.onRequest>

async function run(method: string) {
  const request = new Request('https://localhost/api/v1/x', { method })
  const onRequest = csrfMiddleware.onRequest
  if (!onRequest) throw new Error('csrfMiddleware.onRequest is not defined')
  const result = await onRequest({ request } as Parameters<OnRequest>[0])
  return (result as Request).headers.get(CSRF_HEADER)
}

describe('csrfMiddleware', () => {
  it.each(['POST', 'PUT', 'PATCH', 'DELETE'])('adds the antiforgery header to %s', async (method) => {
    document.cookie = 'XSRF-TOKEN=abc%2B123; path=/'

    expect(await run(method)).toBe('abc+123')
  })

  it('does not add the header to safe methods', async () => {
    document.cookie = 'XSRF-TOKEN=abc; path=/'

    expect(await run('GET')).toBeNull()
  })

  it('does nothing when the cookie is absent', async () => {
    expect(await run('POST')).toBeNull()
  })
})
