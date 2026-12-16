import { QueryClient } from '@tanstack/react-query'
import { ApiError } from '@/shared/api/problem'
import { broadcastAuth } from './broadcast'
import { authKeys } from './session'
import { createSessionAwareCaches, syncSessionAcrossTabs } from './session-sync'

describe('session sync', () => {
  it('drops the session on 401 from an authenticated query, but not from the session query itself', async () => {
    const onSessionLost = vi.fn()
    const queryClient = new QueryClient({
      ...createSessionAwareCaches(onSessionLost),
      defaultOptions: { queries: { retry: false } },
    })

    await queryClient
      .query({
        queryKey: authKeys.session(),
        queryFn: () => Promise.reject(new ApiError(401, { code: 'auth.unauthenticated' })),
      })
      .catch(() => undefined)
    expect(onSessionLost).not.toHaveBeenCalled()

    await queryClient
      .query({
        queryKey: ['orgs'],
        queryFn: () => Promise.reject(new ApiError(401, { code: 'auth.token_expired' })),
      })
      .catch(() => undefined)
    expect(onSessionLost).toHaveBeenCalledTimes(1)

    await queryClient
      .query({
        queryKey: ['other'],
        queryFn: () => Promise.reject(new ApiError(403, { code: 'authz.forbidden' })),
      })
      .catch(() => undefined)
    expect(onSessionLost).toHaveBeenCalledTimes(1)
  })

  it('a logout broadcast from another tab clears every cached query (AUTH-003.FR-12)', async () => {
    const queryClient = new QueryClient()
    queryClient.setQueryData(['orgs', 'acme', 'members'], [{ name: 'Bruno' }])
    queryClient.setQueryData(authKeys.session(), { displayName: 'Ana' })
    const onLoggedOut = vi.fn()
    const unsubscribe = syncSessionAcrossTabs(queryClient, onLoggedOut)

    broadcastAuth({ type: 'logout' })

    await vi.waitFor(() => {
      expect(onLoggedOut).toHaveBeenCalled()
    })
    expect(queryClient.getQueryData(['orgs', 'acme', 'members'])).toBeUndefined()
    expect(queryClient.getQueryData(authKeys.session())).toBeNull()
    unsubscribe()
  })
})
