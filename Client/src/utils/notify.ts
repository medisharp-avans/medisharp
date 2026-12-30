import { toast, type ExternalToast } from 'vue-sonner'
import { getApiErrorMessage } from '@/utils/apiError'

// Page-wide notifications (a saved form, a failed request) are shown as a toast. Messages that belong
// to one input stay next to that input. Errors stay a bit longer, because they are harder to read at a glance.
const SUCCESS_DURATION_MS = 6000
const ERROR_DURATION_MS = 10000

/** Shows a confirmation toast. Pass `testId` to give the toast a stable `data-testid` for tests. */
export function notifySuccess(text: string, options: ExternalToast = {}) {
  return toast.success(text, { duration: SUCCESS_DURATION_MS, ...options })
}

/** Shows an error toast. Pass `testId` to give the toast a stable `data-testid` for tests. */
export function notifyError(text: string, options: ExternalToast = {}) {
  return toast.error(text, { duration: ERROR_DURATION_MS, ...options })
}

/**
 * Shows an error toast for a failed request, with the text the server gave (plain text, ProblemDetails or
 * validation errors) or, without one, the fallback text.
 */
export function notifyFail(err: unknown, fallback: string, options: ExternalToast = {}) {
  return notifyError(getApiErrorMessage(err) ?? fallback, options)
}

/** Closes a toast, or all toasts without an id. */
export function dismissNotification(id?: number | string) {
  toast.dismiss(id)
}
