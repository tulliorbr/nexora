/**
 * AUTH-003 §5: `returnUrl` is accepted only as a relative SPA path — starts with a single `/`, no scheme, no
 * protocol-relative `//` and no backslash tricks. Anything else is ignored (open redirect protection, AC-07).
 */
export function safeReturnUrl(value: unknown): string | undefined {
  if (typeof value !== 'string' || value.length === 0 || value.length > 2048) return undefined
  if (!value.startsWith('/') || value.startsWith('//') || value.startsWith('/\\')) return undefined
  for (const char of value) {
    const code = char.charCodeAt(0)
    if (code < 0x20 || code === 0x7f || char === '\\') return undefined
  }
  try {
    const parsed = new URL(value, 'https://nexora.invalid')
    if (parsed.origin !== 'https://nexora.invalid') return undefined
    return `${parsed.pathname}${parsed.search}${parsed.hash}`
  } catch {
    return undefined
  }
}
