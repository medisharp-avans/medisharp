import { ref } from 'vue'

export type ExpandableKey = string | number

export function useExpandable(initialKeys: ExpandableKey[] = []) {
  const expandedKeys = ref<Set<ExpandableKey>>(new Set(initialKeys))

  function isExpanded(key: ExpandableKey): boolean {
    return expandedKeys.value.has(key)
  }

  function toggle(key: ExpandableKey): void {
    const next = new Set(expandedKeys.value)
    if (next.has(key)) {
      next.delete(key)
    } else {
      next.add(key)
    }
    expandedKeys.value = next
  }

  function expand(key: ExpandableKey): void {
    if (expandedKeys.value.has(key)) return
    const next = new Set(expandedKeys.value)
    next.add(key)
    expandedKeys.value = next
  }

  function collapse(key: ExpandableKey): void {
    if (!expandedKeys.value.has(key)) return
    const next = new Set(expandedKeys.value)
    next.delete(key)
    expandedKeys.value = next
  }

  function expandAll(keys: ExpandableKey[]): void {
    expandedKeys.value = new Set(keys)
  }

  function collapseAll(): void {
    expandedKeys.value = new Set()
  }

  return {
    expandedKeys,
    isExpanded,
    toggle,
    expand,
    collapse,
    expandAll,
    collapseAll,
  }
}
