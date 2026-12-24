import { describe, it, expect } from 'vitest'
import { mount } from '@vue/test-utils'
import ResetFiltersButton from '@/components/elements/ResetFiltersButton.vue'

describe('ResetFiltersButton', () => {
  it('uses the label as tooltip and accessible name', () => {
    const wrapper = mount(ResetFiltersButton, { props: { label: 'Filters wissen' } })

    expect(wrapper.attributes('title')).toBe('Filters wissen')
    expect(wrapper.attributes('aria-label')).toBe('Filters wissen')
  })

  it('emits a click when enabled', async () => {
    const wrapper = mount(ResetFiltersButton)

    await wrapper.trigger('click')

    expect(wrapper.emitted('click')).toHaveLength(1)
  })

  it('does nothing while disabled', async () => {
    const wrapper = mount(ResetFiltersButton, { props: { disabled: true } })

    await wrapper.trigger('click')

    expect(wrapper.attributes('disabled')).toBeDefined()
    expect(wrapper.emitted('click')).toBeUndefined()
  })
})
