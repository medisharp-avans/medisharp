import { describe, it, expect } from 'vitest'
import { mount, type VueWrapper } from '@vue/test-utils'
import SelectField from '@/components/forms/SelectField.vue'
import { chooseOption } from './chooseOption'

const options = [
  { value: 0, label: 'Nul' },
  { value: 1, label: 'Een' },
  { value: 2, label: 'Twee' },
]

function setup(extra: Record<string, unknown> = {}) {
  const wrapper: VueWrapper = mount(SelectField, {
    attachTo: document.body,
    props: {
      id: 'number',
      label: 'Nummer',
      options,
      modelValue: 1,
      emptyLabel: 'Alle',
      ...extra,
      'onUpdate:modelValue': (value: string | number) =>
        void wrapper.setProps({ modelValue: value }),
    },
  })
  return wrapper
}

const labels = (wrapper: VueWrapper) =>
  wrapper.findAll('[role="option"]').map((option) => option.text())

describe('SelectField', () => {
  it('shows the chosen label and starts the list with the empty option when emptyLabel is set', () => {
    const wrapper = setup()
    expect(wrapper.get('#number').text()).toBe('Een')
    expect(labels(wrapper)).toEqual(['Alle', 'Nul', 'Een', 'Twee'])
    wrapper.unmount()
  })

  it('shows the placeholder while nothing is chosen', () => {
    const wrapper = setup({ modelValue: '', emptyLabel: undefined, placeholder: 'Kies een getal' })
    expect(wrapper.get('#number').text()).toBe('Kies een getal')
    wrapper.unmount()
  })

  it('emits the chosen value with its type, and an empty string for the empty option', async () => {
    const wrapper = setup()
    await chooseOption(wrapper, '#number', '0')
    await chooseOption(wrapper, '#number', '')
    expect(wrapper.emitted('update:modelValue')).toEqual([[0], ['']])
    wrapper.unmount()
  })

  it('can be used with the keyboard: arrows, Enter, Escape and type-ahead', async () => {
    const wrapper = setup()
    const button = wrapper.get('#number')
    expect(button.attributes('aria-expanded')).toBe('false')

    await button.trigger('keydown', { key: 'ArrowDown' })
    expect(button.attributes('aria-expanded')).toBe('true')
    await button.trigger('keydown', { key: 'ArrowDown' })
    await button.trigger('keydown', { key: 'Enter' })
    expect(wrapper.emitted('update:modelValue')?.at(-1)).toEqual([2])
    expect(button.attributes('aria-expanded')).toBe('false')

    await button.trigger('keydown', { key: 'Home' })
    await button.trigger('keydown', { key: 'ArrowUp' })
    await button.trigger('keydown', { key: 'Escape' })
    expect(button.attributes('aria-expanded')).toBe('false')

    await button.trigger('keydown', { key: 'n' })
    await button.trigger('keydown', { key: 'Enter' })
    expect(wrapper.emitted('update:modelValue')?.at(-1)).toEqual([0])
    wrapper.unmount()
  })

  it('does not open when disabled', async () => {
    const wrapper = setup({ disabled: true })
    await wrapper.get('#number').trigger('click')
    expect(wrapper.get('#number').attributes('aria-expanded')).toBe('false')
    wrapper.unmount()
  })
})
