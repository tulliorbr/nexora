import { type MutationCache, QueryClient, type QueryCache } from '@tanstack/react-query'

/** Remote state lives only in TanStack Query (specs/04-architecture §7.2). */
export function createQueryClient(
  caches: { queryCache?: QueryCache; mutationCache?: MutationCache } = {},
): QueryClient {
  return new QueryClient({
    ...caches,
    defaultOptions: {
      queries: { staleTime: 30_000, retry: 1, refetchOnWindowFocus: false },
      mutations: { retry: false },
    },
  })
}
