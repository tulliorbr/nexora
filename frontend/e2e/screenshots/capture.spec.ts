import fs from 'node:fs'
import path from 'node:path'
import { type Page, expect, request, test } from '@playwright/test'
import { linkWithToken, waitForEmail } from '../support/mailpit'
import { PASSWORD } from '../support/users'

// Portfolio screenshots (not part of the E2E suite): `npm run screenshots` with the API, Postgres and Mailpit running.
// Populates a fictional demo account and writes PNGs to docs/screenshots. Re-runnable: an existing account is reused.
const outDir = path.resolve(import.meta.dirname, '../../../docs/screenshots')
const mailpitUrl = process.env.MAILPIT_URL ?? 'http://localhost:8025'
const DEMO = { name: 'Ana Souza', email: 'ana.souza@exemplo.com' }

test.describe.configure({ mode: 'serial' })
test.beforeAll(async () => {
  fs.mkdirSync(outDir, { recursive: true })
  // Keep the Mailpit inbox showing only the demo account: drop the E2E suite's throwaway messages (@exemplo.test).
  const api = await request.newContext({ baseURL: mailpitUrl })
  await api.delete('/api/v1/search', { params: { query: 'to:"@exemplo.test"' } })
  await api.dispose()
})

async function shot(page: Page, name: string, { fullPage = true } = {}) {
  // App pages: wait for the footer health check so it reads "API operacional", not "Verificando API…".
  if (new URL(page.url()).origin === new URL(test.info().project.use.baseURL ?? '').origin) {
    await expect(page.getByText('API operacional')).toBeVisible()
  }
  await page.evaluate(() => document.fonts.ready)
  // Hide the focus ring PageHeading puts on the h1 and the blinking caret, so the images look like a resting page.
  await page.addStyleTag({
    content: '*:focus{outline:none !important} *{caret-color:transparent !important}',
  })
  await page.screenshot({ path: path.join(outDir, `${name}.png`), fullPage })
}

async function fillSignup(page: Page, password = PASSWORD) {
  await page.getByLabel('Nome').fill(DEMO.name)
  await page.getByLabel('E-mail').fill(DEMO.email)
  await page.getByLabel('Senha').fill(password)
  await page.getByLabel(/Li e aceito/).check()
}

async function logIn(page: Page, password = PASSWORD) {
  await page.goto('/login')
  await page.getByLabel('E-mail').fill(DEMO.email)
  await page.getByLabel('Senha').fill(password)
  await page.getByRole('button', { name: 'Entrar' }).click()
}

test('desktop', async ({ page }) => {
  // Login and sign-up screens.
  await page.goto('/login')
  await expect(page.getByRole('heading', { level: 1 })).toBeVisible()
  await shot(page, '01-login')

  await page.goto('/signup')
  await page.getByRole('button', { name: 'Criar conta' }).click()
  await expect(page.getByRole('alert').first()).toBeVisible()
  await shot(page, '02-cadastro-validacao')

  await page.goto('/signup')
  await fillSignup(page)
  await shot(page, '03-cadastro-preenchido')

  const startedAt = new Date(Date.now() - 1000)
  await page.getByRole('button', { name: 'Criar conta' }).click()
  await expect(page.getByRole('heading', { level: 1, name: 'Verifique seu e-mail' })).toBeVisible()
  await shot(page, '04-verifique-seu-email')

  // Verification e-mail in Mailpit. Sign-up answers uniformly, so an existing account gets no new e-mail: reuse it.
  let verifyBody: string | undefined
  try {
    verifyBody = await waitForEmail(DEMO.email, 'Confirme seu e-mail', { after: startedAt })
  } catch {
    verifyBody = undefined
  }
  await showLatestEmailInMailpit(page, 'Confirme seu e-mail')
  await shot(page, '05-email-de-confirmacao')
  if (verifyBody) {
    await page.goto(linkWithToken(verifyBody, '/verify-email'))
    await expect(page.getByText('E-mail confirmado! Agora você já pode entrar.')).toBeVisible()
    await shot(page, '06-email-confirmado')
  }

  // Generic error on a wrong password (does not reveal whether the account exists).
  await logIn(page, 'senha incorreta de exemplo')
  await expect(page.getByRole('alert')).toHaveText('E-mail ou senha inválidos.')
  await shot(page, '07-login-erro')

  // Authenticated area.
  await logIn(page)
  await expect(page.getByRole('heading', { level: 1, name: `Olá, ${DEMO.name}` })).toBeVisible()
  await shot(page, '08-area-logada')

  // Password recovery (the reset form is shown filled, not submitted, so the demo password stays the same).
  await page.getByRole('button', { name: 'Sair' }).click()
  await expect(page.getByText('Você saiu da sua conta.')).toBeVisible()
  await shot(page, '09-logout')

  await page.goto('/forgot-password')
  await page.getByLabel('E-mail').fill(DEMO.email)
  await shot(page, '10-esqueci-a-senha')
  const resetAt = new Date(Date.now() - 1000)
  await page.getByRole('button', { name: /Enviar/ }).click()
  await expect(page.getByRole('status').or(page.getByRole('alert')).first()).toBeVisible()
  await shot(page, '11-esqueci-a-senha-enviado')

  const resetBody = await waitForEmail(DEMO.email, 'Redefinição de senha', { after: resetAt })
  await showLatestEmailInMailpit(page, 'Redefinição de senha')
  await shot(page, '12-email-de-redefinicao')
  await page.goto(linkWithToken(resetBody, '/reset-password'))
  await page.getByLabel('Nova senha', { exact: true }).fill('uma nova senha bem longa')
  await page.getByLabel('Confirme a nova senha').fill('uma nova senha bem longa')
  await shot(page, '13-redefinir-senha')

  // API reference (Scalar, Development only).
  await page.goto('https://localhost:5001/scalar')
  await page.waitForLoadState('networkidle')
  await shot(page, '14-documentacao-da-api', { fullPage: false }) // sections render lazily on scroll
})

test('mobile', async ({ browser }) => {
  const context = await browser.newContext({
    viewport: { width: 390, height: 844 },
    deviceScaleFactor: 3,
    isMobile: true,
    hasTouch: true,
    locale: 'pt-BR',
    ignoreHTTPSErrors: true,
    baseURL: test.info().project.use.baseURL,
  })
  const page = await context.newPage()

  await page.goto('/login')
  await expect(page.getByRole('heading', { level: 1 })).toBeVisible()
  await shot(page, '15-mobile-login')

  await page.goto('/signup')
  await fillSignup(page)
  await shot(page, '16-mobile-cadastro')

  await logIn(page)
  await expect(page.getByRole('heading', { level: 1, name: `Olá, ${DEMO.name}` })).toBeVisible()
  await shot(page, '17-mobile-area-logada')
  await context.close()
})

/** Opens the newest e-mail for the demo account in the Mailpit web UI. */
async function showLatestEmailInMailpit(page: Page, subject: string) {
  const api = await request.newContext({ baseURL: mailpitUrl })
  const search = await api.get('/api/v1/search', {
    params: { query: `to:"${DEMO.email}" subject:"${subject}"` },
  })
  const { messages } = (await search.json()) as { messages: { ID: string }[] }
  await api.dispose()
  const latest = messages.at(0)
  if (!latest) throw new Error(`No "${subject}" e-mail in Mailpit`)
  await page.goto(`${mailpitUrl}/view/${latest.ID}`)
  await page.waitForLoadState('networkidle')
}
