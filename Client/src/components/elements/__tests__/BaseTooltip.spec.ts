import { describe, it, expect } from 'vitest'
import { mount } from '@vue/test-utils'
import BaseTooltip from '@/components/elements/BaseTooltip.vue'

describe('BaseTooltip', () => {
  it('shows the text as a tooltip and makes the wrapper focusable', () => {
    const wrapper = mount(BaseTooltip, {
      props: { id: 'hint', text: 'Declaratie 4 is nog niet klaar om te versturen.' },
      slots: { default: '<button disabled>Batch indienen</button>' },
    })

    const tooltip = wrapper.find('[data-testid="tooltip"]')
    expect(tooltip.text()).toBe('Declaratie 4 is nog niet klaar om te versturen.')
    expect(tooltip.attributes('role')).toBe('tooltip')
    expect(wrapper.attributes('tabindex')).toBe('0')
    expect(wrapper.attributes('aria-describedby')).toBe('hint')
  })

  it('only shows the content without a text', () => {
    const wrapper = mount(BaseTooltip, {
      props: { id: 'hint', text: null },
      slots: { default: '<button>Batch indienen</button>' },
    })

    expect(wrapper.find('[data-testid="tooltip"]').exists()).toBe(false)
    expect(wrapper.attributes('tabindex')).toBeUndefined()
    expect(wrapper.attributes('aria-describedby')).toBeUndefined()
  })
})
