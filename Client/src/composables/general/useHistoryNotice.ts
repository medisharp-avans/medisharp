import { ref, watch, type Ref } from 'vue'
import { useRoute } from 'vue-router'

/**
 * A value a form passed along in the history state when it sent the user back to this page,
 * for example to show a confirmation. It is removed right away, so a refresh does not show it again.
 */
export function useHistoryNotice<T>(routeName: string, key: string): Ref<T | undefined> {
  const route = useRoute()
  const notice = ref<T>() as Ref<T | undefined>

  watch(
    () => route?.name,
    (name) => {
      notice.value = name === routeName ? window.history.state?.[key] : undefined
      if (notice.value !== undefined) {
        window.history.replaceState({ ...window.history.state, [key]: undefined }, '')
      }
    },
    { immediate: true },
  )

  return notice
}
