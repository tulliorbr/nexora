import type { FieldErrors, FieldValues, Path, UseFormReturn } from 'react-hook-form'
import { messageFor, messageForCode } from '@/shared/api/messages'
import { isApiError } from '@/shared/api/problem'

/**
 * Maps a server error onto a form (UX-003): per-field messages go to the matching fields (first one focused);
 * the rest becomes a form-level message. Returns the form-level message, if any.
 */
export function applyServerErrors<T extends FieldValues>(
  form: UseFormReturn<T>,
  error: unknown,
  fields: readonly Path<T>[],
): string | undefined {
  if (!isApiError(error)) return messageForCode('unknown')

  let focused = false
  let mapped = 0
  for (const [name, messages] of Object.entries(error.fieldErrors)) {
    const field = fields.find((candidate) => candidate === name)
    const message = messages[0]
    if (!field || !message) continue
    form.setError(field, { type: 'server', message: messages.join(' ') }, { shouldFocus: !focused })
    focused = true
    mapped++
  }

  if (
    mapped > 0 &&
    (error.code === 'validation.failed' ||
      error.code === 'auth.password_policy' ||
      error.code === 'auth.current_password_invalid')
  ) {
    return undefined
  }
  return messageFor(error)
}

/** UX-003: after client validation fails, focus the first invalid field in visual order (not error order). */
export function focusFirstInvalid<T extends FieldValues>(form: UseFormReturn<T>, order: readonly Path<T>[]) {
  return (errors: FieldErrors<T>) => {
    const first = order.find((name) => name in errors)
    if (first) form.setFocus(first)
  }
}
