import { mount } from '@vue/test-utils'
import { describe, expect, it, vi } from 'vitest'
import AppToaster from '@/components/Layout/AppToaster.vue'

describe('AppToaster', () => {
  it('keeps the toasts in a popover, so a modal dialog does not hide them', () => {
    const wrapper = mount(AppToaster, { attachTo: document.body })

    expect(wrapper.get('.app-toaster').attributes('popover')).toBe('manual')
    wrapper.unmount()
  })

  it('shows the popover when it is mounted, where the browser supports it', () => {
    const showPopover = vi.fn<() => void>()
    HTMLElement.prototype.showPopover = showPopover
    try {
      const wrapper = mount(AppToaster, { attachTo: document.body })

      expect(showPopover).toHaveBeenCalled()
      wrapper.unmount()
    } finally {
      // @ts-expect-error jsdom has no popover support; remove the stub again.
      delete HTMLElement.prototype.showPopover
    }
  })
})
