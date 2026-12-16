/**
 * RFC 9457 problem details with the Nexora extensions (specs/12-api-contracts §4): `code`, `traceId`, `errors`.
 * The OpenAPI document does not describe the extensions yet, so they are typed here.
 */
export interface ApiProblem {
  type?: string | null
  title?: string | null
  status?: number | null
  detail?: string | null
  code?: string
  traceId?: string
  errors?: Record<string, string[]>
}

/** Error thrown by {@link call}: carries the HTTP status, the stable `code` and per-field messages. */
export class ApiError extends Error {
  readonly status: number
  readonly code: string
  readonly traceId: string | undefined
  readonly fieldErrors: Record<string, string[]>
  readonly retryAfterSeconds: number | undefined

  constructor(status: number, problem: ApiProblem, retryAfterSeconds?: number) {
    super(problem.detail ?? problem.title ?? `HTTP ${status}`)
    this.name = 'ApiError'
    this.status = status
    this.code = problem.code ?? (status === 0 ? 'network' : 'unknown')
    this.traceId = problem.traceId
    this.fieldErrors = problem.errors ?? {}
    this.retryAfterSeconds = retryAfterSeconds
  }
}

export function isApiError(error: unknown): error is ApiError {
  return error instanceof ApiError
}

interface FetchResult<T> {
  data?: T
  error?: unknown
  response: Response
}

function asProblem(body: unknown): ApiProblem {
  return typeof body === 'object' && body !== null ? body : {}
}

/**
 * Awaits an openapi-fetch call and returns its data, throwing {@link ApiError} for non-2xx responses and
 * network failures (status 0) so TanStack Query and forms handle errors uniformly.
 */
export async function call<T>(request: Promise<FetchResult<T>>): Promise<T> {
  let result: FetchResult<T>
  try {
    result = await request
  } catch (error) {
    if (error instanceof DOMException && error.name === 'AbortError') throw error
    throw new ApiError(0, { code: 'network' })
  }

  if (!result.response.ok) {
    const retryAfter = Number(result.response.headers.get('Retry-After'))
    throw new ApiError(
      result.response.status,
      asProblem(result.error),
      Number.isFinite(retryAfter) && retryAfter > 0 ? retryAfter : undefined,
    )
  }

  return result.data as T
}
