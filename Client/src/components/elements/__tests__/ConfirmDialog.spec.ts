import { describe, it, expect, vi, beforeAll } from 'vitest'
import { mount } from '@vue/test-utils'
import { nextTick } from 'vue'
import ConfirmDialog from '@/components/elements/ConfirmDialog.vue'
import BaseButton from '@/components/elements/BaseButton.vue'

// jsdom kent showModal() en close() van <dialog> niet; deze versies zetten alleen het open-attribuut.
beforeAll(() => {
  HTMLDialogElement.prototype.showModal = vi.fn<(this: HTMLDialogElement) => void>(function (
    this: HTMLDialogElement,
  ) {
    this.setAttribute('open', '')
  })
  HTMLDialogElement.prototype.close = vi.fn<(this: HTMLDialogElement) => void>(function (
    this: HTMLDialogElement,
  ) {
    this.removeAttribute('open')
  })
})

function mountDialog(props: Record<string, unknown> = {}) {
  return mount(ConfirmDialog, {
    props: { open: true, title: 'Afspraak annuleren', ...props },
    slots: { default: '<p>Weet u het zeker?</p>' },
    attachTo: document.body,
  })
}

describe('ConfirmDialog', () => {
  it('opens as a modal with the title as accessible name', async () => {
    const wrapper = mountDialog()
    await nextTick()

    const dialog = wrapper.find('dialog')
    expect(dialog.attributes('open')).toBeDefined()
    const titleId = dialog.attributes('aria-labelledby')
    expect(wrapper.find(`#${titleId}`).text()).toBe('Afspraak annuleren')
    expect(wrapper.text()).toContain('Weet u het zeker?')
    wrapper.unmount()
  })

  it('closes when open becomes false', async () => {
    const wrapper = mountDialog()
    await nextTick()

    await wrapper.setProps({ open: false })
    await nextTick()

    expect(wrapper.find('dialog').attributes('open')).toBeUndefined()
    wrapper.unmount()
  })

  it('emits confirm and cancel from the buttons', async () => {
    const wrapper = mountDialog({ confirmLabel: 'Toch annuleren', cancelLabel: 'Terug' })

    await wrapper.find('[data-testid="confirm-dialog-confirm"]').trigger('click')
    await wrapper.find('[data-testid="confirm-dialog-cancel"]').trigger('click')

    expect(wrapper.find('[data-testid="confirm-dialog-confirm"]').text()).toBe('Toch annuleren')
    expect(wrapper.emitted('confirm')).toHaveLength(1)
    expect(wrapper.emitted('cancel')).toHaveLength(1)
    wrapper.unmount()
  })

  it('emits cancel when Escape closes the dialog', async () => {
    const wrapper = mountDialog()

    await wrapper.find('dialog').trigger('cancel')

    expect(wrapper.emitted('cancel')).toHaveLength(1)
    wrapper.unmount()
  })

  it('disables both buttons and does not cancel while loading', async () => {
    const wrapper = mountDialog({ loading: true })

    await wrapper.find('dialog').trigger('cancel')

    expect(
      wrapper.find('[data-testid="confirm-dialog-confirm"]').attributes('disabled'),
    ).toBeDefined()
    expect(
      wrapper.find('[data-testid="confirm-dialog-cancel"]').attributes('disabled'),
    ).toBeDefined()
    expect(wrapper.find('[data-testid="confirm-dialog-confirm"]').text()).toBe('Bezig...')
    expect(wrapper.emitted('cancel')).toBeUndefined()
    wrapper.unmount()
  })

  it('uses the shared BaseButton for both buttons', () => {
    const wrapper = mountDialog()

    const buttons = wrapper.findAllComponents(BaseButton)
    expect(buttons).toHaveLength(2)
    expect(buttons.map((b) => b.props('variant'))).toEqual(['secondary', 'primary'])
    wrapper.unmount()
  })

  it('uses the danger variant for a dangerous action', () => {
    const wrapper = mountDialog({ danger: true })

    const confirm = wrapper
      .findAllComponents(BaseButton)
      .find((b) => b.attributes('data-testid') === 'confirm-dialog-confirm')
    expect(confirm?.props('variant')).toBe('danger')
    wrapper.unmount()
  })
})
