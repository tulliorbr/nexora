import { useQuery } from '@tanstack/react-query'
import { Button } from '@/shared/ui/button'
import { healthQuery } from './health'

/** Shows API readiness with loading, success and error states (UX-003). */
export function ApiStatus() {
  const { data, isPending, isError, refetch, isFetching } = useQuery(healthQuery)

  return (
    <section aria-labelledby="api-status-title" className="rounded-md border border-border p-4">
      <h2 id="api-status-title" className="text-lg font-medium">
        Status da API
      </h2>
      <div role="status" aria-live="polite" className="mt-2 text-sm">
        {isPending ? (
          <p className="text-muted-foreground">Verificando…</p>
        ) : isError ? (
          <p className="text-destructive">API indisponível. Verifique se o backend está em execução.</p>
        ) : (
          <p className={data.status === 'Healthy' ? 'text-success' : 'text-destructive'}>
            {data.status === 'Healthy' ? 'API operacional' : 'API com problemas'}
          </p>
        )}
      </div>
      <Button
        className="mt-3"
        variant="outline"
        size="sm"
        onClick={() => void refetch()}
        disabled={isFetching}
      >
        Verificar novamente
      </Button>
    </section>
  )
}

/** Compact readiness line for layout footers. */
export function ApiStatusLine() {
  const { data, isPending, isError } = useQuery(healthQuery)
  const text = isPending
    ? 'Verificando API…'
    : isError
      ? 'API indisponível'
      : data.status === 'Healthy'
        ? 'API operacional'
        : 'API com problemas'
  return (
    <span role="status" aria-live="polite" className="text-xs">
      {text}
    </span>
  )
}
