import AxeBuilder from '@axe-core/playwright'
import { expect, test } from '@playwright/test'

test.describe('smoke', () => {
  test('anonymous visit lands on login and reaches the API through the same-origin proxy', async ({
    page,
  }) => {
    await page.goto('/')

    await expect(page).toHaveURL(/\/login$/)
    await expect(page.getByRole('heading', { level: 1, name: 'Entrar' })).toBeVisible()
    await expect(page.getByRole('contentinfo').getByRole('status')).toHaveText('API operacional')
  })

  test('skip link moves focus to the main content', async ({ page, isMobile }) => {
    test.skip(isMobile, 'keyboard navigation is verified on desktop')
    await page.goto('/login')
    await expect(page.getByRole('heading', { level: 1, name: 'Entrar' })).toBeFocused()

    // Focus starts on the page heading (UX-004.FR-03); the skip link is the only focusable element before it.
    await page.keyboard.press('Shift+Tab')
    const skip = page.getByRole('link', { name: 'Pular para o conteúdo' })
    await expect(skip).toBeFocused()
    await page.keyboard.press('Enter')
    await expect(page.getByRole('main')).toBeFocused()
  })

  test('has no serious or critical accessibility violations', async ({ page }) => {
    await page.goto('/login')
    await expect(page.getByRole('contentinfo').getByRole('status')).toHaveText('API operacional')

    const results = await new AxeBuilder({ page })
      .withTags(['wcag2a', 'wcag2aa', 'wcag21aa', 'wcag22aa'])
      .analyze()
    const serious = results.violations.filter((v) => v.impact === 'serious' || v.impact === 'critical')

    expect(serious.map((v) => v.id)).toEqual([])
  })

  test('unknown API routes return problem details, not the SPA', async ({ request }) => {
    const response = await request.get('/api/v1/does-not-exist')

    expect(response.status()).toBe(404)
    expect(await response.json()).toMatchObject({ code: 'resource.not_found' })
  })
})
