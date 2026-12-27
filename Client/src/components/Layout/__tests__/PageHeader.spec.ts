import { describe, expect, it } from 'vitest'
import { mount } from '@vue/test-utils'
import PageHeader from '@/components/Layout/PageHeader.vue'

describe('PageHeader', () => {
  it('shows the title as the h1, with the id the section points at', () => {
    const wrapper = mount(PageHeader, {
      props: { title: 'Afspraken', titleId: 'appointments-title' },
    })

    const heading = wrapper.get('h1')
    expect(heading.text()).toBe('Afspraken')
    expect(heading.attributes('id')).toBe('appointments-title')
  })

  it('shows the description only when there is one', () => {
    const without = mount(PageHeader, { props: { title: 'Titel', titleId: 'title' } })
    const withText = mount(PageHeader, {
      props: { title: 'Titel', titleId: 'title', description: 'Uitleg.' },
    })

    expect(without.find('p').exists()).toBe(false)
    expect(withText.get('p').text()).toBe('Uitleg.')
  })

  it('puts the badge slot next to the title and the default slot below the description', () => {
    const wrapper = mount(PageHeader, {
      props: { title: 'Titel', titleId: 'title', description: 'Uitleg.' },
      slots: { badge: '<span data-testid="badge">Nieuw</span>', default: '<aside>Extra</aside>' },
    })

    expect(wrapper.get('[data-testid="badge"]').element.parentElement).toBe(
      wrapper.get('h1').element.parentElement,
    )
    expect(wrapper.get('aside').text()).toBe('Extra')
  })
})
