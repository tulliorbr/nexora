import { LoaderCircle } from 'lucide-react'
import type { ReactNode } from 'react'
import { Button } from './button'

/** UX-003: while submitting the button shows a spinner and progress text and stays `aria-disabled`. */
export function SubmitButton({
  pending,
  pendingText,
  children,
}: {
  pending: boolean
  pendingText: string
  children: ReactNode
}) {
  return (
    <Button
      type="submit"
      className="w-full"
      aria-disabled={pending}
      onClick={(event) => {
        if (pending) event.preventDefault()
      }}
    >
      {pending ? (
        <>
          <LoaderCircle aria-hidden="true" className="size-4 animate-spin" />
          {pendingText}
        </>
      ) : (
        children
      )}
    </Button>
  )
}
