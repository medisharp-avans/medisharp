import { expect, it } from 'vitest'
import { mount } from '@vue/test-utils'
import SearchableSelect from '../SearchableSelect.vue'

const options = [
  { key: 'KNO001', value: 'KNO001', description: 'Gehooronderzoek' },
  { key: 'KNO002', value: 'KNO002', description: 'Consult' },
]

function setup(modelValue = '') {
  const wrapper = mount(SearchableSelect, {
    props: {
      id: 'code',
      label: 'Behandelcode',
      options,
      modelValue,
      'onUpdate:modelValue': (value: string) => wrapper.setProps({ modelValue: value }),
    },
  })
  return wrapper
}
const values = (wrapper: ReturnType<typeof setup>) =>
  wrapper.findAll('[role="option"]').map((option) => option.attributes('data-value'))

it('filtert op de omschrijving en kiest met een klik', async () => {
  const wrapper = setup()

  await wrapper.get('input').setValue('consult')
  expect(values(wrapper)).toEqual(['KNO002'])

  await wrapper.get('[role="option"]').trigger('click')
  expect(wrapper.get('input').element.value).toBe('KNO002')
  expect(wrapper.get('input').attributes('aria-expanded')).toBe('false')
  // Opening again shows every option, not only the chosen one.
  await wrapper.get('input').trigger('click')
  expect(values(wrapper)).toEqual(['KNO001', 'KNO002'])
})

it('kiest met de pijltjestoetsen en Enter', async () => {
  const wrapper = setup()

  await wrapper.get('input').trigger('keydown', { key: 'ArrowDown' })
  await wrapper.get('input').trigger('keydown', { key: 'Enter' })

  expect(wrapper.get('input').element.value).toBe('KNO001')
})
