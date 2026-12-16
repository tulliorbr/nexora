import { defineConfig, devices } from '@playwright/test'

// E2E against the real stack (specs/14-testing): Vite dev server (same-origin proxy) → API → PostgreSQL.
// The API must be running (locally: `dotnet run --project backend/src/Nexora.Api`; CI starts it before this step).
// NEXORA_WEB_PORT is shared with vite.config.ts; start the API with Email__PublicBaseUrl on the same port.
const baseURL = process.env.E2E_BASE_URL ?? `https://localhost:${process.env.NEXORA_WEB_PORT ?? '5173'}`
const isCI = Boolean(process.env.CI)

export default defineConfig({
  testDir: './e2e',
  testIgnore: '**/screenshots/**', // portfolio captures: npm run screenshots
  fullyParallel: true,
  forbidOnly: isCI,
  retries: isCI ? 1 : 0,
  reporter: isCI ? [['list'], ['html', { open: 'never' }]] : 'list',
  use: {
    baseURL,
    ignoreHTTPSErrors: true, // local dev certificate
    trace: 'retain-on-failure',
    locale: 'pt-BR',
  },
  projects: [
    { name: 'desktop-chromium', use: { ...devices['Desktop Chrome'] } },
    { name: 'mobile-chromium', use: { ...devices['Pixel 7'] } },
  ],
  webServer: process.env.E2E_BASE_URL
    ? undefined
    : {
        command: 'npm run dev',
        url: baseURL,
        reuseExistingServer: !isCI,
        ignoreHTTPSErrors: true,
        timeout: 60_000,
      },
})
