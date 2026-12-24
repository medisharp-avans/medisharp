import { describe, expect, it } from 'vitest'
import { mount, RouterLinkStub } from '@vue/test-utils'
import BackLink from '@/components/elements/BackLink.vue'

describe('BackLink', () => {
  it('links to the parent page with the text from the slot', () => {
    const wrapper = mount(BackLink, {
      props: { to: { name: 'Appointments' } },
      slots: { default: 'Terug naar afspraken' },
      global: { stubs: { RouterLink: RouterLinkStub } },
    })

    const link = wrapper.getComponent(RouterLinkStub)
    expect(link.props('to')).toEqual({ name: 'Appointments' })
    expect(link.text()).toBe('Terug naar afspraken')
    expect(link.find('svg').exists()).toBe(true)
  })
})
