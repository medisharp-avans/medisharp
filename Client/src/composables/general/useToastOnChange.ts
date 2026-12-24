import { watch, type WatchSource } from 'vue'
import type { ExternalToast } from 'vue-sonner'
import { notifyError, notifySuccess } from '@/utils/notify'

/**
 * Shows a toast every time `source` gets a text, for state that a composable or view keeps in a ref.
 * An empty value (null, undefined or '') shows nothing.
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
  watch(
    source,
    (text) => {
      if (!text) return
      if (kind === 'error') notifyError(text, options)
      else notifySuccess(text, options)
    },
    { immediate: true },
  )
}
