import { screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { seriousA11yViolations } from '@/test/a11y'
import { renderWithProviders as render } from '@/test/render'
import { AppShell } from './app-shell'

describe('AppShell', () => {
  it('exposes header, main and footer landmarks', () => {
    render(<AppShell>conteúdo</AppShell>)

    expect(screen.getByRole('banner')).toBeInTheDocument()
    expect(screen.getByRole('main')).toHaveTextContent('conteúdo')
    expect(screen.getByRole('contentinfo')).toBeInTheDocument()
  })

  it('offers a skip link as the first focusable element', async () => {
    const user = userEvent.setup()
    render(<AppShell>conteúdo</AppShell>)

    await user.tab()

    const skip = screen.getByRole('link', { name: 'Pular para o conteúdo' })
    expect(skip).toHaveFocus()
    expect(skip).toHaveAttribute('href', '#main')
  })

  it('has no serious accessibility violations', async () => {
    const { container } = render(<AppShell>conteúdo</AppShell>)

    expect(await seriousA11yViolations(container)).toEqual([])
  })
})
