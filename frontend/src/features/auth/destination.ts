import { safeReturnUrl } from '@/shared/lib/return-url'

interface DestinationInput {
  returnUrl?: unknown
  organizations: readonly { id: string; slug: string }[]
  lastActiveOrganizationId: string | null | undefined
}

/**
 * AUTH-003.FR-08 — post-login destination, decided by the SPA from data the API returns:
 * valid local `returnUrl` → last used org (if still an active membership) → selector (2+ orgs) → the only org → onboarding.
 */
export function postLoginDestination({
  returnUrl,
  organizations,
  lastActiveOrganizationId,
}: DestinationInput): string {
  const local = safeReturnUrl(returnUrl)
  if (local) return local

  const last = organizations.find((org) => org.id === lastActiveOrganizationId)
  if (last) return `/o/${encodeURIComponent(last.slug)}`
  if (organizations.length >= 2) return '/orgs'
  const only = organizations[0]
  if (only) return `/o/${encodeURIComponent(only.slug)}`
  return '/onboarding'
}
