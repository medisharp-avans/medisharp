import { describe, expect, it } from 'vitest'
import { mount } from '@vue/test-utils'
import DayNavigator from '@/components/appointments/DayNavigator.vue'

describe('DayNavigator', () => {
  it('shows the selected date', () => {
    const wrapper = mount(DayNavigator, { props: { modelValue: '2026-12-14' } })

    expect(wrapper.get('[data-testid="appointments-selected-date"]').attributes('datetime')).toBe(
      '2026-12-14',
    )
  })

  it('asks for the previous and the next day', async () => {
    const wrapper = mount(DayNavigator, { props: { modelValue: '2026-12-14' } })

    await wrapper.get('[data-testid="appointments-previous-day"]').trigger('click')
    await wrapper.get('[data-testid="appointments-next-day"]').trigger('click')

    expect(wrapper.emitted('previous')).toHaveLength(1)
    expect(wrapper.emitted('next')).toHaveLength(1)
  })
})
