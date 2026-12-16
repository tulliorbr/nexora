import { screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { HttpResponse, http } from 'msw'
import { seriousA11yViolations } from '@/test/a11y'
import { server } from '@/test/msw-server'
import { renderWithProviders } from '@/test/render'
import { ApiStatus } from './api-status'

describe('ApiStatus', () => {
  it('shows loading then healthy state', async () => {
    renderWithProviders(<ApiStatus />)

    expect(screen.getByRole('status')).toHaveTextContent('Verificando')
    expect(await screen.findByText('API operacional')).toBeInTheDocument()
  })

  it('shows an actionable error when the API is down', async () => {
    server.use(
      http.get('*/health/ready', () =>
        HttpResponse.json({ status: 'Unhealthy', checks: {} }, { status: 503 }),
      ),
    )
    renderWithProviders(<ApiStatus />)

    expect(await screen.findByText('API com problemas')).toBeInTheDocument()
  })

  it('shows unavailable when the response is not a health report', async () => {
    server.use(
      http.get('*/health/ready', () => new HttpResponse('<html>bad gateway</html>', { status: 502 })),
    )
    renderWithProviders(<ApiStatus />)

    expect(await screen.findByText(/API indisponível/)).toBeInTheDocument()
  })

  it('re-checks on demand with the keyboard', async () => {
    const user = userEvent.setup()
    let calls = 0
    server.use(
      http.get('*/health/ready', () => {
        calls++
        return HttpResponse.json({ status: 'Healthy', checks: {} })
      }),
    )
    renderWithProviders(<ApiStatus />)
    await screen.findByText('API operacional')

    await user.tab()
    await user.keyboard('{Enter}')

    await vi.waitFor(() => {
      expect(calls).toBe(2)
    })
  })

  it('has no serious accessibility violations', async () => {
    const { container } = renderWithProviders(<ApiStatus />)
    await screen.findByText('API operacional')

    expect(await seriousA11yViolations(container)).toEqual([])
  })
})
