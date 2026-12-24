import { beforeEach, expect, it, vi } from 'vitest'
import { flushPromises, mount } from '@vue/test-utils'
import { toast } from 'vue-sonner'
import api from '@/services/api'
import CalendarSyncView from '../CalendarSyncView.vue'

vi.mock('@/services/api', () => ({
  default: {
    get: vi.fn<() => unknown>(),
    post: vi.fn<() => unknown>(),
    delete: vi.fn<() => unknown>(),
  },
}))

const get = vi.mocked(api.get)
const post = vi.mocked(api.post)

async function setup(connected = false) {
  get.mockResolvedValue({ data: { connected } })
  const wrapper = mount(CalendarSyncView)
  await flushPromises()
  return wrapper
}

beforeEach(() => {
  get.mockReset()
  post.mockReset()
})

it('toont direct een fout bij het veld als de link geen adres is, en verstuurt niets', async () => {
  const wrapper = await setup()
  const input = wrapper.get('#ical-url')
  await input.setValue('geen link')
  await input.trigger('focusout')
  expect(wrapper.get('#ical-url-error').text()).toContain('Vul een geldige link in')
  expect(input.attributes('aria-invalid')).toBe('true')

  await wrapper.get('form').trigger('submit')
  expect(post).not.toHaveBeenCalled()
  wrapper.unmount()
})

it('haalt de fout weg zodra de link goed is', async () => {
  const wrapper = await setup()
  const input = wrapper.get('#ical-url')
  await input.setValue('geen link')
  await input.trigger('focusout')
  await input.setValue('https://calendar.example.com/private/basic.ics')
  expect(wrapper.find('#ical-url-error').exists()).toBe(false)
  wrapper.unmount()
})

it('accepteert een webcal-link', async () => {
  post.mockResolvedValue({ data: { message: 'Gekoppeld.' } })
  const wrapper = await setup()
  await wrapper.get('#ical-url').setValue('webcal://calendar.example.com/private/basic.ics')
  await wrapper.get('form').trigger('submit')
  await flushPromises()
  expect(post).toHaveBeenCalledOnce()
  expect(toast.success).toHaveBeenCalled()
  expect(wrapper.find('[data-testid="ical-connected"]').exists()).toBe(true)
  wrapper.unmount()
})

it('toont het antwoord van de server bij het veld, en haalt het weg bij nieuwe invoer', async () => {
  post.mockRejectedValue({
    isAxiosError: true,
    response: { status: 400, data: { message: 'De agenda kon niet worden opgehaald.' } },
  })
  const wrapper = await setup()
  const input = wrapper.get('#ical-url')
  await input.setValue('https://calendar.example.com/private/basic.ics')
  await wrapper.get('form').trigger('submit')
  await flushPromises()
  expect(wrapper.find('#ical-url-error').exists()).toBe(true)
  expect(toast.error).not.toHaveBeenCalled()

  await input.setValue('https://calendar.example.com/private/other.ics')
  expect(wrapper.find('#ical-url-error').exists()).toBe(false)
  wrapper.unmount()
})
