import { queryOptions } from '@tanstack/react-query'
import { z } from 'zod'

const healthSchema = z.object({
  status: z.enum(['Healthy', 'Degraded', 'Unhealthy']),
  checks: z.record(z.string(), z.string()),
})

export type Health = z.infer<typeof healthSchema>

export const systemKeys = {
  all: ['system'] as const,
  health: () => [...systemKeys.all, 'health'] as const,
}

/** /health/ready is an operational endpoint outside the versioned API contract (OBS-002). */
export async function fetchHealth(signal?: AbortSignal): Promise<Health> {
  const response = await fetch('/health/ready', {
    signal: signal ?? null,
    headers: { Accept: 'application/json' },
  })
  const body: unknown = await response.json().catch(() => null)
  const parsed = healthSchema.safeParse(body)
  if (!parsed.success) throw new Error(`Resposta inesperada do servidor (HTTP ${response.status})`)
  return parsed.data
}

export const healthQuery = queryOptions({
  queryKey: systemKeys.health(),
  queryFn: ({ signal }) => fetchHealth(signal),
  retry: false,
})
