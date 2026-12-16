import { QueryClient } from '@tanstack/react-query'

/** Remote state lives only in TanStack Query (specs/04-architecture §7.2). */
export function createQueryClient(): QueryClient {
  return new QueryClient({
    defaultOptions: {
      queries: { staleTime: 30_000, retry: 1, refetchOnWindowFocus: false },
      mutations: { retry: false },
    },
  })
}
