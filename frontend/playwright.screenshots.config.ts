import { defineConfig } from '@playwright/test'

// Portfolio screenshots (`npm run screenshots`): reuses the running dev server; writes to docs/screenshots.
const baseURL = process.env.E2E_BASE_URL ?? `https://localhost:${process.env.NEXORA_WEB_PORT ?? '5173'}`

export default defineConfig({
  testDir: './e2e/screenshots',
  workers: 1,
  timeout: 120_000,
  reporter: 'list',
  use: {
    baseURL,
    ignoreHTTPSErrors: true,
    locale: 'pt-BR',
    viewport: { width: 1440, height: 900 },
    deviceScaleFactor: 2,
  },
})
