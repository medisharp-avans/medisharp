import { watch, type WatchSource } from 'vue'
import type { ExternalToast } from 'vue-sonner'
import { dismissNotification, notifyError, notifySuccess } from '@/utils/notify'

/**
 * Shows a toast every time `source` gets a text, for state that a composable or view keeps in a ref.
 * An empty value (null, undefined or '') shows nothing and closes the toast of the previous text, so a message
 * of an earlier attempt does not stay on screen next to the result of the next one.
 *
 * @param source - The ref or getter that holds the message.
 * @param kind - Whether the text is an error or a confirmation.
 * @param options - Extra toast options, for example a `testId`.
 */
export function useToastOnChange(
  source: WatchSource<string | null | undefined>,
  kind: 'error' | 'success',
  options: ExternalToast = {},
) {
  let current: number | string | undefined
  watch(
    source,
    (text) => {
      if (current !== undefined) dismissNotification(current)
      current = undefined
      if (!text) return
      current = kind === 'error' ? notifyError(text, options) : notifySuccess(text, options)
    },
    { immediate: true },
  )
}
