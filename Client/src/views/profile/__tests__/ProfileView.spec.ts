import { beforeEach, expect, it, vi } from 'vitest'
import { flushPromises, mount } from '@vue/test-utils'
import { createPinia, setActivePinia } from 'pinia'
import api from '@/services/api'
import { features } from '@/features'
import { useAuthStore } from '@/stores/auth'
import ProfileView from '../ProfileView.vue'

vi.mock('@/services/api', () => ({
  default: {
    get: vi.fn<() => unknown>(),
    post: vi.fn<() => unknown>(),
    delete: vi.fn<() => unknown>(),
  },
}))

beforeEach(() => {
  setActivePinia(createPinia())
  vi.mocked(api.get).mockResolvedValue({ data: { connected: false } })
  features.calendarSync = true
})

function mountAs(role: string) {
  const auth = useAuthStore()
  auth.user = { fullName: 'Sam Dalen', email: 'sam@example.test', role } as typeof auth.user
  return mount(ProfileView)
}

it('toont de accountgegevens met de rol in gewone woorden', () => {
  const wrapper = mountAs('Patient')
  expect(wrapper.get('h1').text()).toBe('Profiel')
  expect(wrapper.get('[data-testid="profile-full-name"]').text()).toBe('Sam Dalen')
  expect(wrapper.get('[data-testid="profile-email"]').text()).toBe('sam@example.test')
  expect(wrapper.get('[data-testid="profile-role"]').text()).toBe('Patiënt')
  expect(wrapper.find('[data-testid="ical-section"]').exists()).toBe(false)
  wrapper.unmount()
})

it('toont de agendakoppeling alleen aan een specialist', async () => {
  const wrapper = mountAs('Specialist')
  await flushPromises()
  expect(wrapper.find('[data-testid="ical-section"]').exists()).toBe(true)
  expect(wrapper.get('#profile-calendar-title').text()).toBe('Agenda koppelen')
  wrapper.unmount()
})
