import type { FieldErrors, FieldValues } from 'react-hook-form'

interface ErrorSummaryProps<T extends FieldValues> {
  errors: FieldErrors<T>
  labels: Partial<Record<keyof T & string, string>>
}

/** UX-003: summary with links to the fields when a form has two or more errors (UX-004.FR-04). */
export function ErrorSummary<T extends FieldValues>({ errors, labels }: ErrorSummaryProps<T>) {
  const entries = Object.entries(errors).filter(
    (entry): entry is [keyof T & string, { message?: string }] => typeof entry[1]?.message === 'string',
  )
  if (entries.length < 2) return null

  return (
    <div role="alert" className="rounded-md border border-destructive px-4 py-3 text-sm text-destructive">
      <p className="font-medium">Corrija {entries.length} campos:</p>
      <ul className="mt-1 list-disc pl-5">
        {entries.map(([name, error]) => (
          <li key={name}>
            <a className="underline" href={`#field-${name}`}>
              {labels[name] ?? name}: {error.message}
            </a>
          </li>
        ))}
      </ul>
    </div>
  )
}
