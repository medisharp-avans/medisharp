import { describe, expect, it } from 'vitest'
import { mount, RouterLinkStub } from '@vue/test-utils'
import ActionCard from '@/components/elements/ActionCard.vue'

function card() {
  return mount(ActionCard, {
    props: { to: { name: 'Somewhere' }, title: 'Open afspraken', description: 'Uw afspraken.' },
    global: { stubs: { RouterLink: RouterLinkStub } },
  })
}

describe('ActionCard', () => {
  it('links to the page with a short title and describes it', () => {
    const wrapper = card()

    const link = wrapper.getComponent(RouterLinkStub)
    expect(link.text()).toBe('Open afspraken')
    expect(link.props('to')).toEqual({ name: 'Somewhere' })
    expect(link.attributes('aria-describedby')).toBe(wrapper.find('p').attributes('id'))
  })

  it('takes the full row when it is the only card in a two-column grid', () => {
    expect(card().classes()).toContain('sm:only:col-span-2')
  })
})
