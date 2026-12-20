import { afterEach, beforeEach, expect, it, vi } from 'vitest'
import { flushPromises, mount } from '@vue/test-utils'
import { createPinia, setActivePinia } from 'pinia'
import { resetApiTransport, useApiTransport } from '@/services/__tests__/mockApiTransport'
import { useAuthStore } from '@/stores/auth'
import { Feature, features } from '@/features'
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
  features[Feature.AppointmentAutoScheduling] = true
  setActivePinia(createPinia())
  request.mockReset()
  useApiTransport(request)
})

afterEach(() => {
  delete features[Feature.AppointmentAutoScheduling]
  resetApiTransport()
})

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
      page: 1,
      pageSize: 20,
      totalCount: 21,
      totalPages: 2,
    }),
  )
  request.mockResolvedValueOnce(
    Response.json({
      items: [
        {
          referralId: 44,
          patientName: 'Noor Testpersoon',
          specialism: 'KNO',
          startTime: '2027-01-23T11:00:00',
        },
      ],
      page: 2,
      pageSize: 20,
      totalCount: 21,
      totalPages: 2,
    }),
  )
  const wrapper = openAppointments('Ziekenhuismedewerker')

  await flushPromises()
  expect(wrapper.text()).toContain('Streeftermijn overschreden')
  expect(wrapper.findAll('tbody tr').map((row) => row.get('td').text())).toEqual([
    'Emma Testpersoon',
    'Anna de Boer',
  ])
  expect(wrapper.get('[data-testid="pagination-status"]').text()).toBe('Pagina 1 van 2')
  await wrapper.get('[data-testid="pagination-next"]').trigger('click')
  await flushPromises()
  expect(wrapper.get('[data-testid="pagination-status"]').text()).toBe('Pagina 2 van 2')
  expect(wrapper.get('tbody').text()).toContain('Noor Testpersoon')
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

it('laat het afsprakenoverzicht werken zonder termijnmeldingen als AFS-06 uitstaat', async () => {
  features[Feature.AppointmentAutoScheduling] = false
  request.mockResolvedValueOnce(Response.json([]))
  const wrapper = openAppointments('Ziekenhuismedewerker')

  await flushPromises()
  expect(wrapper.text()).not.toContain('Streeftermijn overschreden')
  expect(request.mock.calls.map(([url]) => url)).toEqual(['/api/appointments'])
})

it('toont een belmelding met telefoonnummer en verwijdert die na afhandelen', async () => {
  features[Feature.AppointmentAutoScheduling] = false
  request.mockResolvedValueOnce(Response.json([]))
  request.mockResolvedValueOnce(
    Response.json([
      {
        id: 12,
        appointmentId: 7,
        patientName: 'Jan Jansen',
        phoneNumber: '0612345678',
        originalStartTime: '2027-01-11T14:00:00',
      },
    ]),
  )
  request.mockResolvedValueOnce(Response.json({}))
  const wrapper = openAppointments('Ziekenhuismedewerker')

  await flushPromises()
  expect(request.mock.calls.map(([url]) => url)).toEqual([
    '/api/appointments',
    '/api/appointments/call-notices',
  ])
  expect(wrapper.text()).toContain('Jan Jansen')
  expect(wrapper.text()).toContain('0612345678')

  await wrapper.get('[data-testid="call-notice-dismiss-12"]').trigger('click')
  await flushPromises()

  expect(request.mock.calls[2][0]).toBe('/api/appointments/call-notices/12/dismiss')
  expect(request.mock.calls[2][1].method).toBe('POST')
  expect(wrapper.find('[data-testid="call-notice-12"]').exists()).toBe(false)
})
