import { type QueryClient, QueryCache, MutationCache } from '@tanstack/react-query'
import { isApiError } from '@/shared/api/problem'
import { subscribeAuth } from './broadcast'
import { authKeys, clearSession } from './session'

const SESSION_CODES = new Set(['auth.token_expired', 'auth.session_invalid', 'auth.unauthenticated'])

/**
 * AUTH-003 §8 / UX-003 "Sessão expirada": a 401 from any authenticated call drops the local session and sends the
 * user to login with `returnUrl`. (Silent refresh before giving up arrives with T-2.3.)
 */
export function createSessionAwareCaches(onSessionLost: () => void) {
  const handle = (error: unknown, queryKey?: readonly unknown[]) => {
    if (!isApiError(error) || error.status !== 401 || !SESSION_CODES.has(error.code)) return
    if (queryKey?.[0] === authKeys.all[0]) return // the session query itself maps 401 to "anonymous"
    onSessionLost()
  }
  return {
    queryCache: new QueryCache({
      onError: (error, query) => {
        handle(error, query.queryKey)
      },
    }),
    mutationCache: new MutationCache({
      onError: (error) => {
        handle(error)
      },
    }),
  }
}

/** AUTH-003.FR-12: logout/login in another tab updates this tab. Returns the unsubscribe function. */
export function syncSessionAcrossTabs(queryClient: QueryClient, onLoggedOutElsewhere: () => void) {
  return subscribeAuth((message) => {
    if (message.type === 'logout') {
      clearSession(queryClient)
      onLoggedOutElsewhere()
    } else {
      void queryClient.invalidateQueries({ queryKey: authKeys.session() })
    }
  })
}
