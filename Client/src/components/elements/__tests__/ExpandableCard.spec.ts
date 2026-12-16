import { mount } from '@vue/test-utils'
import { describe, expect, it } from 'vitest'
import ExpandableCard from '@/components/elements/ExpandableCard.vue'

describe('ExpandableCard', () => {
  const baseButtonStub = {
    name: 'BaseButton',
    template: `
      <button
        type="button"
        v-bind="$attrs"
      >
        <slot />
      </button>
    `,
  }

  function mountCard(props: {
    itemKey: string | number
    expanded: boolean
    expandLabel?: string
    collapseLabel?: string
  }) {
    return mount(ExpandableCard, {
      props,
      slots: {
        summary: '<p class="summary-slot">Samenvatting voor {{ params?.expanded }}</p>',
        badge: '<span class="badge-slot">Status</span>',
        details: '<div class="details-slot">Uitgebreide details</div>',
      },
      global: {
        stubs: {
          BaseButton: baseButtonStub,
        },
      },
    })
  }

  it('toont standaard de expandLabel en verbergt het detailpaneel als expanded false is', () => {
    const wrapper = mountCard({ itemKey: 104, expanded: false })

    const button = wrapper.find('button')
    const panel = wrapper.find('[role="region"]')

    expect(button.text()).toContain('Details tonen')
    expect(button.attributes('aria-expanded')).toBe('false')
    expect(button.attributes('aria-controls')).toBe('expandable-panel-104')
    expect(panel.attributes('id')).toBe('expandable-panel-104')
    expect(panel.attributes('aria-labelledby')).toBe('expandable-trigger-104')
    expect(panel.isVisible()).toBe(false)
  })

  it('toont de collapseLabel en maakt het detailpaneel zichtbaar als expanded true is', () => {
    const wrapper = mountCard({ itemKey: 'res-1', expanded: true })

    const button = wrapper.find('button')
    const panel = wrapper.find('[role="region"]')

    expect(button.text()).toContain('Details verbergen')
    expect(button.attributes('aria-expanded')).toBe('true')
    expect(button.attributes('aria-controls')).toBe('expandable-panel-res-1')
    expect(panel.isVisible()).toBe(true)
  })

  it('gebruikt aangepaste expandLabel en collapseLabel props', () => {
    const collapsedWrapper = mountCard({
      itemKey: 1,
      expanded: false,
      expandLabel: 'Bekijk uitslag',
      collapseLabel: 'Verberg uitslag',
    })
    expect(collapsedWrapper.find('button').text()).toContain('Bekijk uitslag')

    const expandedWrapper = mountCard({
      itemKey: 1,
      expanded: true,
      expandLabel: 'Bekijk uitslag',
      collapseLabel: 'Verberg uitslag',
    })
    expect(expandedWrapper.find('button').text()).toContain('Verberg uitslag')
  })

  it('emit het toggle-event met de itemKey wanneer op de knop wordt geklikt', async () => {
    const wrapper = mountCard({ itemKey: 42, expanded: false })

    await wrapper.find('button').trigger('click')

    expect(wrapper.emitted('toggle')).toEqual([[42]])
  })

  it('rendert de summary-, badge- en details-slots', () => {
    const wrapper = mountCard({ itemKey: 7, expanded: true })

    expect(wrapper.find('.summary-slot').exists()).toBe(true)
    expect(wrapper.find('.badge-slot').text()).toBe('Status')
    expect(wrapper.find('.details-slot').text()).toBe('Uitgebreide details')
  })
})
