/** Reads a cookie readable by JS. Session tokens are HttpOnly and never reachable here (NFR-SEC-03). */
export function readCookie(name: string, source: string = document.cookie): string | undefined {
  const prefix = `${name}=`
  for (const part of source.split(';')) {
    const trimmed = part.trim()
    if (trimmed.startsWith(prefix)) return decodeURIComponent(trimmed.slice(prefix.length))
  }
  return undefined
}
