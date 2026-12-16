import { HttpResponse, http } from 'msw'
import { server } from '@/test/msw-server'
import { api } from './client'
import { ApiError, call } from './problem'

describe('call', () => {
  it('returns data for 2xx responses', async () => {
    server.use(
      http.get('*/api/v1/auth/me', () =>
        HttpResponse.json({
          id: '1',
          displayName: 'A',
          email: 'a@b.com',
          loginMethods: [],
          lastActiveOrganizationId: null,
        }),
      ),
    )

    await expect(call(api.GET('/api/v1/auth/me'))).resolves.toMatchObject({ displayName: 'A' })
  })

  it('throws ApiError with code, traceId, field errors and Retry-After', async () => {
    server.use(
      http.post('*/api/v1/auth/login', () =>
        HttpResponse.json(
          { status: 429, code: 'rate_limited', traceId: 't-1', errors: { email: ['x'] } },
          { status: 429, headers: { 'Retry-After': '30' } },
        ),
      ),
    )

    const error = await call(
      api.POST('/api/v1/auth/login', { body: { email: 'a@b.com', password: 'x' } }),
    ).catch((e: unknown) => e)

    expect(error).toBeInstanceOf(ApiError)
    expect(error).toMatchObject({
      status: 429,
      code: 'rate_limited',
      traceId: 't-1',
      fieldErrors: { email: ['x'] },
      retryAfterSeconds: 30,
    })
  })

  it('maps network failures to status 0 / code network', async () => {
    server.use(http.get('*/api/v1/auth/me', () => HttpResponse.error()))

    await expect(call(api.GET('/api/v1/auth/me'))).rejects.toMatchObject({ status: 0, code: 'network' })
  })
})
