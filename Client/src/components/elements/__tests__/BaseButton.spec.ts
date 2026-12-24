import { describe, expect, it } from 'vitest'
import { mount } from '@vue/test-utils'
import BaseButton from '@/components/elements/BaseButton.vue'

describe('BaseButton', () => {
  it('is a normal size secondary or primary button by default', () => {
    const wrapper = mount(BaseButton, { slots: { default: 'Opslaan' } })

    expect(wrapper.classes()).toContain('px-5')
    expect(wrapper.classes()).toContain('bg-blue-600')
    expect(wrapper.attributes('type')).toBe('button')
  })

  it('has a compact size for buttons inside lists and cards', () => {
    const wrapper = mount(BaseButton, { props: { size: 'sm' }, slots: { default: 'Downloaden' } })

    expect(wrapper.classes()).toContain('px-3')
    expect(wrapper.classes()).not.toContain('px-5')
  })

  it('shows the danger variant as a soft red button', () => {
    const wrapper = mount(BaseButton, {
      props: { variant: 'danger' },
      slots: { default: 'Annuleren' },
    })

    expect(wrapper.classes()).toContain('bg-red-50')
    expect(wrapper.classes()).toContain('text-red-800')
  })

  it('does not click while disabled', async () => {
    const wrapper = mount(BaseButton, { props: { disabled: true } })

    await wrapper.trigger('click')

    expect(wrapper.emitted('click')).toBeUndefined()
  })
})
