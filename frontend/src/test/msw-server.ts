import { HttpResponse, http } from 'msw'
import { setupServer } from 'msw/node'
import { anonymousHandlers } from './auth-handlers'

export const healthyHandler = http.get('*/health/ready', () =>
  HttpResponse.json({ status: 'Healthy', checks: { postgres: 'Healthy', migrations: 'Healthy' } }),
)

export const server = setupServer(healthyHandler, ...anonymousHandlers)
