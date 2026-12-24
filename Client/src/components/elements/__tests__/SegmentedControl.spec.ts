import { describe, expect, it } from 'vitest'
import { mount } from '@vue/test-utils'
import SegmentedControl from '@/components/elements/SegmentedControl.vue'

const options = [
  { value: 'period', label: 'Volledige tabel', testid: 'mode-period' },
  { value: 'day', label: 'Dagtabel', testid: 'mode-day' },
]

describe('SegmentedControl', () => {
  it('marks the selected option as pressed', () => {
    const wrapper = mount(SegmentedControl, {
      props: { modelValue: 'day', options, label: 'Weergave' },
    })

    expect(wrapper.get('[data-testid="mode-day"]').attributes('aria-pressed')).toBe('true')
    expect(wrapper.get('[data-testid="mode-period"]').attributes('aria-pressed')).toBe('false')
    expect(wrapper.attributes('aria-label')).toBe('Weergave')
  })

  it('selects another option when it is clicked', async () => {
    const wrapper = mount(SegmentedControl, {
      props: { modelValue: 'period', options, label: 'Weergave' },
    })

    await wrapper.get('[data-testid="mode-day"]').trigger('click')

    expect(wrapper.emitted('update:modelValue')).toEqual([['day']])
  })
})
