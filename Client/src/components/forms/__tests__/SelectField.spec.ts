import { describe, it, expect } from 'vitest'
import { mount } from '@vue/test-utils'
import SelectField from '@/components/forms/SelectField.vue'

const options = [
  { value: 0, label: 'Nul' },
  { value: 1, label: 'Een' },
]

describe('SelectField', () => {
  it('starts with a selectable empty option when emptyLabel is set', () => {
    const wrapper = mount(SelectField, {
      props: { id: 'number', label: 'Nummer', options, modelValue: '', emptyLabel: 'Alle' },
    })
    const first = wrapper.findAll('option')[0]!

    expect(first.text()).toBe('Alle')
    expect(first.attributes('disabled')).toBeUndefined()
  })

  it('emits the chosen value with its type, and an empty string for the empty option', async () => {
    const wrapper = mount(SelectField, {
      props: { id: 'number', label: 'Nummer', options, modelValue: 1, emptyLabel: 'Alle' },
    })

    await wrapper.find('select').setValue(0)
    await wrapper.find('select').setValue('')

    expect(wrapper.emitted('update:modelValue')).toEqual([[0], ['']])
  })
})
