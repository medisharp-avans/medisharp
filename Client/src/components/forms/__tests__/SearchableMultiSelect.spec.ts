import { describe, it, expect } from 'vitest'
import { mount } from '@vue/test-utils'
import SearchableMultiSelect from '../SearchableMultiSelect.vue'

function setup() {
  return mount(SearchableMultiSelect, {
    props: {
      id: 'medication',
      label: 'Medicatie',
      options: ['Paracetamol', 'Metformine'],
      noneLabel: 'Geen medicatie',
      unknownLabel: 'Onbekend',
      modelValue: '',
      'onUpdate:modelValue': (value: string) => wrapper.setProps({ modelValue: value }),
    },
  })
}
let wrapper: ReturnType<typeof setup>

const input = () => wrapper.get<HTMLInputElement>('#medication')
const choices = () => wrapper.findAll('[role="option"]').map((option) => option.text())

describe('SearchableMultiSelect', () => {
  it('adds the chosen suggestions as lines and lets the user remove one', async () => {
    wrapper = setup()
    await input().setValue('Paracetamol')
    await input().setValue('Metformine')
    expect(wrapper.props('modelValue')).toBe('Paracetamol\nMetformine')
    expect(input().element.value).toBe('')

    await wrapper.get('[aria-label="Verwijder Paracetamol"]').trigger('click')
    expect(wrapper.props('modelValue')).toBe('Metformine')
  })

  it('offers each suggestion once and no single answer next to items', async () => {
    wrapper = setup()
    expect(choices()).toEqual(['Geen medicatie', 'Onbekend', 'Paracetamol', 'Metformine'])
    await input().setValue('Paracetamol')
    expect(choices()).toEqual(['Metformine'])
  })

  it('a single answer replaces the items and adding an item replaces the single answer', async () => {
    wrapper = setup()
    await input().setValue('Geen medicatie')
    expect(wrapper.props('modelValue')).toBe('Geen medicatie')

    await input().setValue('Paracetamol')
    expect(wrapper.props('modelValue')).toBe('Paracetamol')
  })

  it('adds the own text with the button or Enter, and blocks saving with pending text', async () => {
    wrapper = setup()
    await input().setValue('Eigen middel')
    expect(input().element.checkValidity()).toBe(false)

    await input().trigger('keydown', { key: 'Enter' })
    expect(wrapper.props('modelValue')).toBe('Eigen middel')
    expect(input().element.checkValidity()).toBe(true)

    await input().setValue('Nog een middel')
    await wrapper.get('button:not([aria-label])').trigger('click')
    expect(wrapper.props('modelValue')).toBe('Eigen middel\nNog een middel')
  })
})
