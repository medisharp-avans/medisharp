import { computed, onBeforeUnmount, onMounted, shallowRef } from 'vue'

/** A Ctrl + key shortcut that only works on the page that registers it. */
export interface PageShortcut {
  /** Value of `KeyboardEvent.key`, compared case-insensitively, e.g. "a", "Enter" or "ArrowRight". */
  key: string
  /** What the shortcut does, in Dutch; shown in the help tooltip in the header. */
  description: string
  run: () => void
  /** Also works while a text field has focus. Off by default, so typing and the browser's own shortcuts there keep working. */
  allowInInput?: boolean
}

// The shortcuts of the page that is open now; the help icon in the header lists them.
// A shallow ref, so the objects stay the same ones and can be found again when the page is left.
const registered = shallowRef<PageShortcut[]>([])

/** The shortcuts of the current page, for the help icon in the header. */
export const registeredShortcuts = computed(() => registered.value)

const keyLabels: Record<string, string> = { ArrowLeft: '←', ArrowRight: '→', Enter: 'Enter' }

/** The key as it is shown to the user, e.g. "Ctrl + A". */
export function shortcutLabel(shortcut: Pick<PageShortcut, 'key'>): string {
  return `Ctrl + ${keyLabels[shortcut.key] ?? shortcut.key.toUpperCase()}`
}

function isTyping(target: EventTarget | null): boolean {
  if (!(target instanceof HTMLElement)) return false
  return target.isContentEditable || ['INPUT', 'TEXTAREA', 'SELECT'].includes(target.tagName)
}

/**
 * Registers Ctrl + key shortcuts while the calling component is mounted and shows them in the
 * help icon in the header. Designed to be called inside a `<script setup>` block.
 */
export function usePageShortcuts(shortcuts: PageShortcut[]): void {
  function onKeydown(event: KeyboardEvent) {
    if (!event.ctrlKey || event.altKey || event.metaKey || event.shiftKey) return

    const shortcut = shortcuts.find((s) => s.key.toLowerCase() === event.key.toLowerCase())
    if (!shortcut) return
    if (isTyping(event.target) && !shortcut.allowInInput) return

    // Replaces the browser's own meaning of the combination, e.g. "select all" or "bookmark".
    event.preventDefault()
    shortcut.run()
  }

  onMounted(() => {
    registered.value = [...registered.value, ...shortcuts]
    window.addEventListener('keydown', onKeydown)
  })
  onBeforeUnmount(() => {
    window.removeEventListener('keydown', onKeydown)
    registered.value = registered.value.filter((s) => !shortcuts.includes(s))
  })
}
