import { ref } from 'vue'

/** Shares the state of the mobile drawer between the header and the application layout. */
const isOpen = ref(false)

export function useMobileNavigation() {
  const close = () => (isOpen.value = false)
  const toggle = () => (isOpen.value = !isOpen.value)

  return { isOpen, close, toggle }
}
