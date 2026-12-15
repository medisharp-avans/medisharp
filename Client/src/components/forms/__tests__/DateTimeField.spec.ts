import { describe, it, expect } from 'vitest'
import { flushPromises, mount } from '@vue/test-utils'
import DateTimeField from '@/components/forms/DateTimeField.vue'

// Maandag 11 januari 2027 tot en met vrijdag 29 januari 2027.
const baseProps = {
  id: 'startTime',
  label: 'Startdatum en -tijd',
  modelValue: '',
  minDate: new Date(2027, 0, 11),
  maxDate: new Date(2027, 0, 29),
  minTime: { hours: 9, minutes: 0 },
  maxTime: { hours: 16, minutes: 0 },
  weekdaysOnly: true,
}

function mountField(props: Partial<typeof baseProps> & { hint?: string; error?: string } = {}) {
  return mount(DateTimeField, {
    props: { ...baseProps, ...props },
    attrs: { 'data-testid': 'start-time' },
    attachTo: document.body,
  })
}

async function typeAndConfirm(wrapper: ReturnType<typeof mountField>, text: string) {
  const input = wrapper.get('[data-testid="start-time"]')
  await input.trigger('focus')
  ;(input.element as HTMLInputElement).value = text
  await input.trigger('input')
  await input.trigger('keydown', { key: 'Enter' })
  await flushPromises()
}

describe('DateTimeField', () => {
  it('renders its own input with the label, hint and error linked to it', () => {
    const wrapper = mountField({ hint: 'Op een werkdag.', error: 'Dit tijdstip is bezet.' })
    const input = wrapper.get('[data-testid="start-time"]')

    expect(input.attributes('id')).toBe('startTime')
    expect(wrapper.get('label').attributes('for')).toBe('startTime')
    expect(input.attributes('aria-describedby')).toBe('startTime-hint startTime-error')
    expect(input.attributes('aria-invalid')).toBe('true')
    expect(wrapper.text()).toContain('Dit tijdstip is bezet.')
    wrapper.unmount()
  })

  it('shows the value as dd-MM-yyyy HH:mm', async () => {
    const wrapper = mountField({ modelValue: '2027-01-12T10:15' })
    await flushPromises()

    expect((wrapper.get('[data-testid="start-time"]').element as HTMLInputElement).value).toBe(
      '12-01-2027 10:15',
    )
    wrapper.unmount()
  })

  it('emits the typed value in the datetime-local format', async () => {
    const wrapper = mountField()

    await typeAndConfirm(wrapper, '12-01-2027 10:15')

    expect(wrapper.emitted('update:modelValue')?.at(-1)).toEqual(['2027-01-12T10:15'])
    wrapper.unmount()
  })

  it.each([
    ['a weekend day', '16-01-2027 10:00'],
    ['a day before the first allowed day', '08-01-2027 10:00'],
    ['a day after the last allowed day', '01-02-2027 10:00'],
    ['a time after the latest start time', '12-01-2027 16:30'],
    ['a time before the earliest start time', '12-01-2027 08:00'],
  ])('does not accept %s', async (_, text) => {
    const wrapper = mountField()

    await typeAndConfirm(wrapper, text)

    const emitted = wrapper.emitted('update:modelValue') ?? []
    expect(emitted.filter(([value]) => value !== '')).toEqual([])
    wrapper.unmount()
  })

  it('is disabled with a message when the treatment does not fit in a working day', () => {
    const wrapper = mountField({ maxTime: { hours: 8, minutes: 0 } })

    expect(wrapper.get('[data-testid="start-time"]').attributes('disabled')).toBeDefined()
    expect(wrapper.text()).toContain('past niet binnen een werkdag')
    wrapper.unmount()
  })
})
