import { describe, expect, it } from 'vitest'
import { useExpandable } from '@/composables/general/useExpandable'

describe('useExpandable', () => {
  it('begint standaard leeg en met alles ingeklapt', () => {
    const { expandedKeys, isExpanded } = useExpandable()

    expect(expandedKeys.value.size).toBe(0)
    expect(isExpanded(1)).toBe(false)
    expect(isExpanded('item-a')).toBe(false)
  })

  it('ondersteunt initiële keys van het type number en string', () => {
    const { isExpanded, expandedKeys } = useExpandable([104, 'ref-2'])

    expect(expandedKeys.value.size).toBe(2)
    expect(isExpanded(104)).toBe(true)
    expect(isExpanded('ref-2')).toBe(true)
    expect(isExpanded(105)).toBe(false)
  })

  it('klapt een item in en uit met toggle', () => {
    const { isExpanded, toggle } = useExpandable()

    toggle(1)
    expect(isExpanded(1)).toBe(true)

    toggle(1)
    expect(isExpanded(1)).toBe(false)
  })

  it('klapt een specifiek item uit met expand en doet niets als het al open is', () => {
    const { expandedKeys, isExpanded, expand } = useExpandable([1])

    expand(1)
    expect(expandedKeys.value.size).toBe(1)
    expect(isExpanded(1)).toBe(true)

    expand(2)
    expect(expandedKeys.value.size).toBe(2)
    expect(isExpanded(2)).toBe(true)
  })

  it('klapt een specifiek item in met collapse en doet niets als het al dicht is', () => {
    const { expandedKeys, isExpanded, collapse } = useExpandable([1, 2])

    collapse(999)
    expect(expandedKeys.value.size).toBe(2)

    collapse(1)
    expect(isExpanded(1)).toBe(false)
    expect(isExpanded(2)).toBe(true)
    expect(expandedKeys.value.size).toBe(1)
  })

  it('klapt alle opgegeven keys uit met expandAll en vervangt eerdere selectie', () => {
    const { isExpanded, expandAll } = useExpandable(['oud'])

    expandAll([10, 20, 'nieuw'])

    expect(isExpanded('oud')).toBe(false)
    expect(isExpanded(10)).toBe(true)
    expect(isExpanded(20)).toBe(true)
    expect(isExpanded('nieuw')).toBe(true)
  })

  it('klapt alles weer in met collapseAll', () => {
    const { expandedKeys, isExpanded, collapseAll } = useExpandable([1, 2, 3])

    collapseAll()

    expect(expandedKeys.value.size).toBe(0)
    expect(isExpanded(1)).toBe(false)
    expect(isExpanded(2)).toBe(false)
    expect(isExpanded(3)).toBe(false)
  })

  it('houdt de state gescheiden tussen meerdere instanties van de composable', () => {
    const first = useExpandable([1])
    const second = useExpandable()

    first.toggle(2)

    expect(first.isExpanded(1)).toBe(true)
    expect(first.isExpanded(2)).toBe(true)
    expect(second.isExpanded(1)).toBe(false)
    expect(second.isExpanded(2)).toBe(false)
  })
})
