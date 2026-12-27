import { describe, it, expect } from 'vitest'
import { mount } from '@vue/test-utils'
import StatusBadge from '@/components/elements/StatusBadge.vue'

describe('StatusBadge', () => {
  it('shows the text from the slot in the given colours', () => {
    const wrapper = mount(StatusBadge, {
      props: { tone: 'bg-emerald-50 text-emerald-950' },
      slots: { default: 'Definitief' },
    })

    expect(wrapper.text()).toBe('Definitief')
    expect(wrapper.classes()).toContain('bg-emerald-50')
    expect(wrapper.classes()).toContain('whitespace-nowrap')
  })

  it('falls back to grey when no colours are given or they are unknown', () => {
    const wrapper = mount(StatusBadge, {
      props: { tone: undefined },
      slots: { default: 'Onbekend' },
    })

    expect(wrapper.classes()).toContain('bg-gray-100')
  })

  it('lets long text wrap when asked', () => {
    const wrapper = mount(StatusBadge, { props: { wrap: true }, slots: { default: 'Lange tekst' } })

    expect(wrapper.classes()).toContain('whitespace-normal')
    expect(wrapper.classes()).not.toContain('whitespace-nowrap')
  })

  it('passes attributes such as data-testid to the span', () => {
    const wrapper = mount(StatusBadge, {
      attrs: { 'data-testid': 'badge' },
      slots: { default: 'X' },
    })

    expect(wrapper.attributes('data-testid')).toBe('badge')
  })
})
