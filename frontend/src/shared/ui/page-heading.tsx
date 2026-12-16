import { usePageTitle } from '@/shared/lib/use-page-title'
import { cn } from '@/shared/lib/utils'

/** Page `h1` that sets the document title and receives focus on navigation (UX-004.FR-03, UX.AC-04). */
export function PageHeading({
  title,
  description,
  className,
}: {
  title: string
  description?: string
  className?: string
}) {
  const ref = usePageTitle(title)
  return (
    <div className={cn('space-y-1', className)}>
      <h1 ref={ref} tabIndex={-1} className="text-2xl font-semibold tracking-tight focus:outline-none">
        {title}
      </h1>
      {description ? <p className="text-sm text-muted-foreground">{description}</p> : null}
    </div>
  )
}
