import { describe, it, expect, vi } from 'vitest'
import { defineComponent, h } from 'vue'
import { mount } from '@vue/test-utils'
import {
  registeredShortcuts,
  shortcutLabel,
  usePageShortcuts,
  type PageShortcut,
} from '@/composables/general/usePageShortcuts'

function mountWith(shortcuts: PageShortcut[]) {
  return mount(
    defineComponent({
      setup() {
        usePageShortcuts(shortcuts)
        return () => h('input', { id: 'field' })
      },
    }),
    { attachTo: document.body },
  )
}

function press(key: string, init: KeyboardEventInit = { ctrlKey: true }, target?: Element) {
  const event = new KeyboardEvent('keydown', { key, bubbles: true, cancelable: true, ...init })
  ;(target ?? window).dispatchEvent(event)
  return event
}

describe('usePageShortcuts', () => {
  it('runs the shortcut on Ctrl + key and blocks the browser default', () => {
    const run = vi.fn<() => void>()
    const wrapper = mountWith([{ key: 'a', description: 'Test', run }])

    const event = press('A')

    expect(run).toHaveBeenCalledTimes(1)
    expect(event.defaultPrevented).toBe(true)
    wrapper.unmount()
  })

  it('ignores the key without Ctrl or with extra modifiers', () => {
    const run = vi.fn<() => void>()
    const wrapper = mountWith([{ key: 'a', description: 'Test', run }])

    press('a', {})
    press('a', { ctrlKey: true, shiftKey: true })
    press('a', { ctrlKey: true, altKey: true })

    expect(run).not.toHaveBeenCalled()
    wrapper.unmount()
  })

  it('does not fire while typing in a field, unless the shortcut allows it', () => {
    const plain = vi.fn<() => void>()
    const inField = vi.fn<() => void>()
    const wrapper = mountWith([
      { key: 'a', description: 'Plain', run: plain },
      { key: 'k', description: 'In field', run: inField, allowInInput: true },
    ])
    const field = wrapper.find('#field').element

    press('a', { ctrlKey: true }, field)
    press('k', { ctrlKey: true }, field)

    expect(plain).not.toHaveBeenCalled()
    expect(inField).toHaveBeenCalledTimes(1)
    wrapper.unmount()
  })

  it('lists the shortcuts while mounted and stops listening after unmount', () => {
    const run = vi.fn<() => void>()
    const wrapper = mountWith([{ key: 'd', description: 'Wissen', run }])
    expect(registeredShortcuts.value.map((s) => s.description)).toContain('Wissen')

    wrapper.unmount()

    expect(registeredShortcuts.value.map((s) => s.description)).not.toContain('Wissen')
    press('d')
    expect(run).not.toHaveBeenCalled()
  })

  it('lists each shortcut once, also after the page is opened again', () => {
    const shortcuts: PageShortcut[] = [{ key: 'd', description: 'Eenmalig', run: () => {} }]
    mountWith(shortcuts).unmount()
    const wrapper = mountWith(shortcuts)

    expect(registeredShortcuts.value.filter((s) => s.description === 'Eenmalig')).toHaveLength(1)
    wrapper.unmount()
  })

  it('writes the key the way the user presses it', () => {
    expect(shortcutLabel({ key: 'a' })).toBe('Ctrl + A')
    expect(shortcutLabel({ key: 'Enter' })).toBe('Ctrl + Enter')
    expect(shortcutLabel({ key: 'ArrowRight' })).toBe('Ctrl + →')
  })
})
