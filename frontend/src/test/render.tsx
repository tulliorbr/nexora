import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import {
  Outlet,
  RouterProvider,
  createMemoryHistory,
  createRootRoute,
  createRoute,
  createRouter,
  useRouterState,
} from '@tanstack/react-router'
import { type RenderOptions, render } from '@testing-library/react'
import type { ReactElement } from 'react'
import type { createAppRouter } from '@/app/router'

export function createTestQueryClient() {
  return new QueryClient({ defaultOptions: { queries: { retry: false }, mutations: { retry: false } } })
}

/** Renders with a fresh QueryClient (no retries) so tests are isolated and deterministic. */
export function renderWithProviders(ui: ReactElement, options?: RenderOptions) {
  const queryClient = createTestQueryClient()
  return render(<QueryClientProvider client={queryClient}>{ui}</QueryClientProvider>, options)
}

/**
 * Renders a component inside a minimal router (for components with `Link`s), at `/__test`.
 * Navigations land on a catch-all route that shows the target path, so tests can assert them.
 */
export async function renderWithRouter(ui: ReactElement) {
  const queryClient = createTestQueryClient()
  const rootRoute = createRootRoute({ component: Outlet })
  const testRoute = createRoute({ getParentRoute: () => rootRoute, path: '/__test', component: () => ui })
  const anyRoute = createRoute({
    getParentRoute: () => rootRoute,
    path: '$',
    component: function Navigated() {
      const href = useRouterState({ select: (state) => state.location.href })
      return <p data-testid="navigated">{href}</p>
    },
  })
  const router = createRouter({
    routeTree: rootRoute.addChildren([testRoute, anyRoute]),
    history: createMemoryHistory({ initialEntries: ['/__test'] }),
  })
  const result = render(
    <QueryClientProvider client={queryClient}>
      <RouterProvider router={router as unknown as ReturnType<typeof createAppRouter>} />
    </QueryClientProvider>,
  )
  await router.load()
  return { ...result, router, queryClient }
}
