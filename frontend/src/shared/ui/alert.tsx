import type { ComponentProps } from 'react'
import { cn } from '@/shared/lib/utils'

interface AlertProps extends ComponentProps<'div'> {
  variant?: 'info' | 'error' | 'success'
}

/**
 * Inline alert (UX-003). Errors use `role="alert"` so they are announced; info/success use `role="status"`.
 * State is conveyed by text, never by colour alone (UX-004.FR-08).
 */
export function Alert({ variant = 'info', className, ...props }: AlertProps) {
  return (
    <div
      role={variant === 'error' ? 'alert' : 'status'}
      className={cn(
        'rounded-md border px-4 py-3 text-sm',
        variant === 'error' && 'border-destructive text-destructive',
        variant === 'success' && 'border-success text-success',
        variant === 'info' && 'border-border bg-muted',
        className,
      )}
      {...props}
    />
  )
}
