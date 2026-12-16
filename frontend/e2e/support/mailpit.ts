import { type APIRequestContext, expect, request } from '@playwright/test'

// Mailpit (local SMTP sink, infra/compose.yaml) — no real e-mail provider in the suite (specs/14-testing).
const mailpitUrl = process.env.MAILPIT_URL ?? 'http://localhost:8025'

interface MailpitSearch {
  messages: { ID: string; Subject: string; Created: string }[]
}

let context: APIRequestContext | undefined

async function mailpit() {
  context ??= await request.newContext({ baseURL: mailpitUrl })
  return context
}

/** Waits for the newest e-mail to `to` whose subject contains `subject` and returns its plain-text body. */
export async function waitForEmail(
  to: string,
  subject: string,
  options: { after?: Date } = {},
): Promise<string> {
  const api = await mailpit()
  let body = ''
  await expect
    .poll(
      async () => {
        const search = await api.get('/api/v1/search', {
          params: { query: `to:"${to}" subject:"${subject}"` },
        })
        if (!search.ok()) return false
        const { messages } = (await search.json()) as MailpitSearch
        const latest = messages.find((m) => !options.after || new Date(m.Created) >= options.after)
        if (!latest) return false
        const message = await api.get(`/api/v1/message/${latest.ID}`)
        body = ((await message.json()) as { Text: string }).Text
        return true
      },
      { timeout: 20_000, intervals: [250, 500, 1000] },
    )
    .toBe(true)
  return body
}

/** Extracts the SPA link carrying `#token=` (AUTH-002.FR-03). */
export function linkWithToken(body: string, path: '/verify-email' | '/reset-password'): string {
  const match = new RegExp(`https?://\\S+${path}#token=[A-Za-z0-9_-]+`).exec(body)
  if (!match) throw new Error(`No ${path} link in e-mail body`)
  return match[0]
}
