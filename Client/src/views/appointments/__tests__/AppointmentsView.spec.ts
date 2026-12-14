import { afterEach, beforeEach, expect, it, vi } from 'vitest'
import { flushPromises, mount } from '@vue/test-utils'
import { createPinia, setActivePinia } from 'pinia'
import { resetApiTransport, useApiTransport } from '@/services/__tests__/mockApiTransport'
import { useAuthStore } from '@/stores/auth'
import type { UserRole } from '@/types/authentication'
import AppointmentsView from '../AppointmentsView.vue'

const request = vi.fn<(url: string, options: RequestInit) => Promise<Response>>()

function openAppointments(role: UserRole) {
  const auth = useAuthStore()
  auth.user = { id: 1, fullName: 'Fictieve gebruiker', email: 'fictief@example.test', role }
  auth.token = 'test-token'
  auth.expiresAt = new Date(Date.now() + 120_000).toISOString()
  return mount(AppointmentsView)
}

beforeEach(() => {
  sessionStorage.clear()
  setActivePinia(createPinia())
  request.mockReset()
  useApiTransport(request)
})

afterEach(resetApiTransport)

it('toont termijnmeldingen aan de administratie en vraagt de volgende pagina op', async () => {
  request.mockResolvedValueOnce(Response.json([]))
  request.mockResolvedValueOnce(
    Response.json({
      items: [
        {
          referralId: 42,
          patientName: 'Emma Testpersoon',
          specialism: 'KNO',
          startTime: '2027-01-21T11:00:00',
        },
        {
          referralId: 43,
          patientName: 'Anna de Boer',
          specialism: 'Cardiologie',
          startTime: '2027-01-22T11:00:00',
        },
      ],
      hasNextPage: true,
    }),
  )
  request.mockResolvedValueOnce(Response.json({ items: [], hasNextPage: false }))
  const wrapper = openAppointments('Ziekenhuismedewerker')

  await flushPromises()
  expect(wrapper.text()).toContain('Streeftermijn overschreden')
  expect(wrapper.findAll('tbody tr').map((row) => row.get('td').text())).toEqual([
    'Emma Testpersoon',
    'Anna de Boer',
  ])
  await wrapper.get('button').trigger('click')
  await flushPromises()
  expect(wrapper.text()).toContain('Geen termijnmeldingen')
  expect(request.mock.calls.map(([url]) => url)).toEqual([
    '/api/appointments',
    '/api/appointments/overdue-referrals?page=1',
    '/api/appointments/overdue-referrals?page=2',
  ])
})

it.each(['Patient', 'Specialist'] as const)(
  'vraagt geen termijnmeldingen op voor %s',
  async (role) => {
    request.mockResolvedValueOnce(Response.json([]))
    const wrapper = openAppointments(role)

    await flushPromises()
    expect(wrapper.text()).not.toContain('Streeftermijn overschreden')
    expect(request.mock.calls.map(([url]) => url)).toEqual(['/api/appointments'])
  },
)
