import { useQuery } from '@tanstack/react-query'
import { Button } from '@/shared/ui/button'
import { useLogout } from './mutations'
import { sessionQuery } from './session'

/** Header user area: name and "Sair" (AUTH-003.FR-09). The full avatar menu arrives with the account pages. */
export function UserMenu({ onLoggedOut }: { onLoggedOut: () => void }) {
  const { data: me } = useQuery(sessionQuery)
  const logout = useLogout()
  if (!me) return null

  return (
    <div className="flex items-center gap-3">
      <span className="hidden text-sm sm:inline" title={me.email}>
        {me.displayName}
      </span>
      <Button
        variant="outline"
        size="sm"
        aria-disabled={logout.isPending}
        onClick={() => {
          if (logout.isPending) return
          logout.mutate(undefined, { onSettled: onLoggedOut })
        }}
      >
        {logout.isPending ? 'Saindo…' : 'Sair'}
      </Button>
    </div>
  )
}
