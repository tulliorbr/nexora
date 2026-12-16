import type { ReactNode } from 'react'
import type { FieldError } from 'react-hook-form'
import { Label } from './label'

interface FormFieldProps {
  /** Field name; the control id is `field-<name>` so the error summary can link to it. */
  name: string
  label: string
  error?: FieldError | undefined
  description?: string
  /** Renders the control with the ids it must use for label/description/error association (UX-004.FR-04). */
  children: (control: {
    id: string
    'aria-invalid': boolean
    'aria-describedby': string | undefined
  }) => ReactNode
}

export function FormField({ name, label, error, description, children }: FormFieldProps) {
  const id = `field-${name}`
  const descriptionId = description ? `${id}-description` : undefined
  const errorId = error ? `${id}-error` : undefined
  const describedBy = [descriptionId, errorId].filter(Boolean).join(' ') || undefined

  return (
    <div className="space-y-2">
      <Label htmlFor={id}>{label}</Label>
      {children({ id, 'aria-invalid': Boolean(error), 'aria-describedby': describedBy })}
      {description ? (
        <p id={descriptionId} className="text-sm text-muted-foreground">
          {description}
        </p>
      ) : null}
      {error?.message ? (
        <p id={errorId} className="text-sm text-destructive">
          {error.message}
        </p>
      ) : null}
    </div>
  )
}
