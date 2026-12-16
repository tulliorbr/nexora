import { useEffect, useState } from 'react'

/** Reads `#token=…` without side effects (safe for StrictMode double initialisation). */
export function readFragmentToken(hash: string = window.location.hash): string | undefined {
  const token = new URLSearchParams(hash.replace(/^#/, '')).get('token')
  return token && token.length > 0 ? token : undefined
}

/**
 * AUTH-002.FR-03 / AUTH-004.FR-04: the link carries the token in the URL fragment (never sent to servers); the page
 * keeps it in memory and removes it from the address bar and history with `history.replaceState`.
 */
export function useFragmentToken(): string | undefined {
  const [token] = useState(() => readFragmentToken())
  useEffect(() => {
    if (window.location.hash) {
      window.history.replaceState(
        window.history.state,
        '',
        `${window.location.pathname}${window.location.search}`,
      )
    }
  }, [])
  return token
}
