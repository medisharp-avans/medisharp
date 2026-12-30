import { chooseOption } from '@/components/forms/__tests__/chooseOption'
import { afterEach, beforeEach, expect, it, vi } from 'vitest'
import { flushPromises, mount, RouterLinkStub } from '@vue/test-utils'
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
  return mount(AppointmentsView, { global: { stubs: { RouterLink: RouterLinkStub } } })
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

it('zoekt, sorteert en wist de filters in het overzicht van de specialist', async () => {
  const appointment = (id: number, patientName: string) => ({
    id,
    startTime: `2027-01-0${id}T09:00:00`,
    endTime: `2027-01-0${id}T09:30:00`,
    patientName,
    specialistName: 'Dr. Jansen',
    specialism: 'Cardiologie',
    status: 'Ingepland',
  })
  request.mockResolvedValueOnce(
    Response.json([appointment(4, 'Emma Testpersoon'), appointment(5, 'Anna de Boer')]),
  )
  const wrapper = openAppointments('Specialist')
  await flushPromises()
  const names = () => wrapper.findAll('[data-label="Patiënt"]').map((cell) => cell.text())

  await wrapper.get('[data-testid="appointments-sort-patientName"]').trigger('click')
  expect(names()).toEqual(['Anna de Boer', 'Emma Testpersoon'])

  await wrapper.get('[data-testid="appointments-search"]').setValue('emma')
  expect(names()).toEqual(['Emma Testpersoon'])

  await wrapper.get('[data-testid="appointments-reset-filters"]').trigger('click')
  expect(names()).toEqual(['Emma Testpersoon', 'Anna de Boer'])
})

it('toont standaard alleen geplande afspraken en op verzoek alles', async () => {
  const appointment = (id: number, status: string) => ({
    id,
    startTime: `2027-01-0${id}T09:00:00`,
    endTime: `2027-01-0${id}T09:30:00`,
    patientName: 'Emma Testpersoon',
    specialistName: 'Dr. Jansen',
    specialism: 'Cardiologie',
    status,
  })
  request.mockResolvedValueOnce(
    Response.json([appointment(4, 'Voltooid'), appointment(5, 'Ingepland')]),
  )
  const wrapper = openAppointments('Specialist')
  await flushPromises()
  const rows = () => wrapper.findAll('tbody tr').map((row) => row.attributes('data-testid'))

  expect(rows()).toEqual(['appointment-row-5'])
  await chooseOption(wrapper, '[data-testid="appointments-status-filter"]', '')
  expect(rows()).toEqual(['appointment-row-5', 'appointment-row-4'])
})

it('zet bij alle statussen gepland bovenaan en afgerond onderaan', async () => {
  const appointment = (id: number, status: string) => ({
    id,
    startTime: `2027-01-0${id}T09:00:00`,
    endTime: `2027-01-0${id}T09:30:00`,
    patientName: 'Emma Testpersoon',
    specialistName: 'Dr. Jansen',
    specialism: 'Cardiologie',
    status,
  })
  request.mockResolvedValueOnce(
    Response.json([
      appointment(1, 'Voltooid'),
      appointment(2, 'TeLaatGeannuleerd'),
      appointment(3, 'Geannuleerd'),
      appointment(4, 'Ingepland'),
      appointment(5, 'Ingepland'),
    ]),
  )
  const wrapper = openAppointments('Specialist')
  await flushPromises()
  await chooseOption(wrapper, '[data-testid="appointments-status-filter"]', '')

  expect(wrapper.findAll('tbody tr').map((row) => row.attributes('data-testid'))).toEqual(
    [4, 5, 3, 2, 1].map((id) => `appointment-row-${id}`),
  )
})

it('laat het afsprakenoverzicht werken zonder termijnmeldingen als AFS-06 uitstaat', async () => {
  features[Feature.AppointmentAutoScheduling] = false
  request.mockResolvedValueOnce(Response.json([]))
  const wrapper = openAppointments('Ziekenhuismedewerker')

  await flushPromises()
  expect(wrapper.text()).not.toContain('Streeftermijn overschreden')
  expect(request.mock.calls.map(([url]) => url)).toEqual(['/api/appointments'])
})

it('opent de dagtabel op de dag van de eerstvolgende geplande afspraak', async () => {
  const appointment = (id: number, startTime: string, status: string) => ({
    id,
    startTime,
    endTime: startTime,
    patientName: 'Emma Testpersoon',
    specialistName: 'Dr. Jansen',
    specialism: 'Cardiologie',
    status,
  })
  request.mockResolvedValueOnce(
    Response.json([
      appointment(1, '2020-01-01T09:00:00', 'Ingepland'),
      appointment(2, '2099-03-05T10:00:00', 'Geannuleerd'),
      appointment(3, '2099-03-07T10:00:00', 'Ingepland'),
      appointment(4, '2099-03-09T10:00:00', 'Ingepland'),
    ]),
  )
  request.mockResolvedValue(Response.json([]))
  const wrapper = openAppointments('Specialist')
  await flushPromises()

  await wrapper.get('[data-testid="appointments-mode-day"]').trigger('click')
  await flushPromises()

  expect(wrapper.get('[data-testid="appointments-selected-date"]').attributes('datetime')).toBe(
    '2099-03-07',
  )
})

it.each(['Patient', 'Ziekenhuismedewerker'] as const)(
  'toont %s geen dagtabel-schakelaar, want alleen een specialist mag de dagtabel opvragen',
  async (role) => {
    request.mockResolvedValue(Response.json([]))
    const wrapper = openAppointments(role)
    await flushPromises()

    expect(wrapper.find('[data-testid="appointments-mode-period"]').exists()).toBe(false)
    expect(wrapper.find('[data-testid="appointments-mode-day"]').exists()).toBe(false)
  },
)

it('toont een specialist wel de schakelaar tussen volledige tabel en dagtabel', async () => {
  request.mockResolvedValue(Response.json([]))
  const wrapper = openAppointments('Specialist')
  await flushPromises()

  expect(wrapper.find('[data-testid="appointments-mode-period"]').exists()).toBe(true)
  expect(wrapper.find('[data-testid="appointments-mode-day"]').exists()).toBe(true)
})

it('zegt tegen een patiënt dat alle afspraken erin staan', async () => {
  request.mockResolvedValue(Response.json([]))
  const wrapper = openAppointments('Patient')
  await flushPromises()

  expect(wrapper.text()).toContain('Al uw afspraken')
  expect(wrapper.text()).not.toContain('30')
})
