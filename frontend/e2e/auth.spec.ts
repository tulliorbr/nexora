import AxeBuilder from '@axe-core/playwright'
import { expect, test } from '@playwright/test'
import { linkWithToken, waitForEmail } from './support/mailpit'
import { PASSWORD, logIn, signUpAndVerify, uniqueEmail } from './support/users'

// T-1.10 — AUTH-001..004 end to end on the real stack (SPA → API → PostgreSQL → outbox → Mailpit).
test.describe('authentication', () => {
  test('sign-up → e-mail verification → login → logout', async ({ page }) => {
    const email = uniqueEmail('signup')

    await signUpAndVerify(page, email, 'Ana Souza')
    // The token was removed from the address bar and history (AUTH-002.FR-03).
    await expect(page).toHaveURL(/\/verify-email$/)

    await page.getByRole('link', { name: 'Ir para o login' }).click()
    await logIn(page, email)
    await expect(page.getByRole('heading', { level: 1, name: 'Olá, Ana Souza' })).toBeVisible()
    await expect(page).toHaveURL(/\/onboarding$/)

    // No session tokens reachable by JavaScript (NFR-SEC-03): HttpOnly cookies, never in Web Storage.
    const cookies = await page.context().cookies()
    const access = cookies.find((c) => c.name === '__Host-nx_at')
    const refresh = cookies.find((c) => c.name === '__Secure-nx_rt')
    expect(access).toMatchObject({ httpOnly: true, secure: true, sameSite: 'Strict', path: '/' })
    expect(refresh).toMatchObject({ httpOnly: true, secure: true, sameSite: 'Strict', path: '/api/v1/auth' })
    const exposed = await page.evaluate(() => ({
      cookies: document.cookie,
      storage: [...Object.entries(localStorage), ...Object.entries(sessionStorage)].flat().join('\n'),
    }))
    expect(exposed.cookies).not.toMatch(/nx_at|nx_rt/)
    for (const secret of [access?.value, refresh?.value]) {
      expect(secret).toBeTruthy()
      expect(exposed.storage).not.toContain(secret)
    }
    expect(exposed.storage).not.toMatch(/eyJ[A-Za-z0-9_-]+\.[A-Za-z0-9_-]+\./) // no JWT of any kind

    await page.getByRole('button', { name: 'Sair' }).click()
    await expect(page.getByText('Você saiu da sua conta.')).toBeVisible()
    await page.goto('/onboarding')
    await expect(page).toHaveURL(/\/login\?returnUrl=%2Fonboarding/)
  })

  test('login with an unverified account offers a new link; wrong password is generic', async ({ page }) => {
    const email = uniqueEmail('pending')
    await page.goto('/signup')
    await page.getByLabel('Nome').fill('Bia Lima')
    await page.getByLabel('E-mail').fill(email)
    await page.getByLabel('Senha').fill(PASSWORD)
    await page.getByLabel(/Li e aceito/).check()
    await page.getByRole('button', { name: 'Criar conta' }).click()
    await expect(page.getByRole('heading', { level: 1, name: 'Verifique seu e-mail' })).toBeVisible()

    await logIn(page, email, 'senha errada mas longa')
    await expect(page.getByRole('alert')).toHaveText('E-mail ou senha inválidos.')

    await logIn(page, email)
    await expect(page.getByRole('alert')).toHaveText(
      'Confirme seu e-mail para entrar. Podemos reenviar o link.',
    )
    await expect(page.getByRole('button', { name: 'Reenviar link de confirmação' })).toBeVisible()
  })

  test('password recovery → reset → login with the new password', async ({ page }) => {
    const email = uniqueEmail('reset')
    const newPassword = 'uma frase longa e segura 42'
    await signUpAndVerify(page, email)

    const requestedAt = new Date(Date.now() - 1000)
    await page.goto('/forgot-password')
    await page.getByLabel('E-mail').fill(email)
    await page.getByRole('button', { name: 'Enviar link' }).click()
    await expect(page.getByText(/Se existir uma conta para este e-mail/)).toBeVisible()

    const body = await waitForEmail(email, 'Redefinição de senha', { after: requestedAt })
    await page.goto(linkWithToken(body, '/reset-password'))
    await expect(page).toHaveURL(/\/reset-password$/) // token removed from the address bar
    await page.getByLabel('Nova senha', { exact: true }).fill(newPassword)
    await page.getByLabel('Confirme a nova senha').fill(newPassword)
    await page.getByRole('button', { name: 'Redefinir senha' }).click()
    await expect(page.getByText('Senha redefinida. Entre com a nova senha.')).toBeVisible()

    await logIn(page, email, PASSWORD)
    await expect(page.getByRole('alert')).toHaveText('E-mail ou senha inválidos.')
    await logIn(page, email, newPassword)
    await expect(page).toHaveURL(/\/onboarding$/)
  })

  test('logout in one tab sends the other tab to login (AUTH-003.AC-11)', async ({ page, context }) => {
    const email = uniqueEmail('tabs')
    await signUpAndVerify(page, email, 'Caio Reis')
    await logIn(page, email)
    await expect(page.getByRole('heading', { level: 1, name: 'Olá, Caio Reis' })).toBeVisible()
    const other = await context.newPage()
    await other.goto('/onboarding')
    await expect(other.getByRole('heading', { level: 1, name: 'Olá, Caio Reis' })).toBeVisible()

    await page.getByRole('button', { name: 'Sair' }).click()

    await expect(other).toHaveURL(/\/login/)
    await expect(other.getByText('Olá, Caio Reis')).toHaveCount(0)
  })

  for (const path of ['/login', '/signup', '/forgot-password', '/verify-email', '/reset-password']) {
    test(`${path} has no serious or critical accessibility violations`, async ({ page }) => {
      await page.goto(path)
      await expect(page.getByRole('heading', { level: 1 })).toBeVisible()

      const results = await new AxeBuilder({ page })
        .withTags(['wcag2a', 'wcag2aa', 'wcag21aa', 'wcag22aa'])
        .analyze()
      expect(
        results.violations.filter((v) => v.impact === 'serious' || v.impact === 'critical').map((v) => v.id),
      ).toEqual([])

      const overflow = await page.evaluate(() => document.documentElement.scrollWidth > window.innerWidth)
      expect(overflow).toBe(false)
    })
  }
})
