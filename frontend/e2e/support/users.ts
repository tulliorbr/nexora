import { type Page, expect } from '@playwright/test'
import { linkWithToken, waitForEmail } from './mailpit'

export const PASSWORD = 'correct horse battery staple'

export function uniqueEmail(prefix: string) {
  return `${prefix}-${Date.now()}-${Math.random().toString(36).slice(2, 8)}@exemplo.test`
}

/** Full sign-up through the UI, confirming the e-mail via Mailpit. */
export async function signUpAndVerify(page: Page, email: string, name = 'Pessoa de Teste') {
  await page.goto('/signup')
  await page.getByLabel('Nome').fill(name)
  await page.getByLabel('E-mail').fill(email)
  await page.getByLabel('Senha').fill(PASSWORD)
  await page.getByLabel(/Li e aceito/).check()
  await page.getByRole('button', { name: 'Criar conta' }).click()
  await expect(page.getByRole('heading', { level: 1, name: 'Verifique seu e-mail' })).toBeVisible()

  const body = await waitForEmail(email, 'Confirme seu e-mail')
  await page.goto(linkWithToken(body, '/verify-email'))
  await expect(page.getByText('E-mail confirmado! Agora você já pode entrar.')).toBeVisible()
}

export async function logIn(page: Page, email: string, password = PASSWORD) {
  await page.goto('/login')
  await page.getByLabel('E-mail').fill(email)
  await page.getByLabel('Senha').fill(password)
  await page.getByRole('button', { name: 'Entrar' }).click()
}
