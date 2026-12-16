import { useEffect, useRef } from 'react'

/**
 * UX-004.FR-03: on navigation the document title is updated and focus moves to the page heading, so screen
 * readers announce the new page. Returns the ref for the `h1` (rendered with `tabIndex={-1}`).
 */
export function usePageTitle(title: string) {
  const headingRef = useRef<HTMLHeadingElement>(null)
  useEffect(() => {
    document.title = `${title} — Nexora`
    headingRef.current?.focus()
  }, [title])
  return headingRef
}
