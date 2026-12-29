import { mount } from '@vue/test-utils'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { chooseOption } from '@/components/forms/__tests__/chooseOption'
import PeriodAppointmentsTable from '../PeriodAppointmentsTable.vue'
import type { AppointmentOverviewItem } from '@/types/appointmentOverview'

function makeItem(overrides: Partial<AppointmentOverviewItem> = {}): AppointmentOverviewItem {
  return {
    id: 1,
    startTime: '2026-12-15T09:00:00',
    endTime: '2026-12-15T09:30:00',
    patientName: 'Jan Jansen',
    specialistName: 'Dr. Bakker',
    specialism: 'Cardiologie',
    location: 'Teststraat 1, Teststad',
    status: 'Ingepland',
    canCancel: false,
    canReschedule: false,
    cancellationIsLate: false,
    ...overrides,
  } as AppointmentOverviewItem
}

describe('PeriodAppointmentsTable', () => {
  it('renders empty state when there are no appointments', () => {
    const wrapper = mount(PeriodAppointmentsTable, {
      props: { appointments: [] },
    })

    const empty = wrapper.find('[data-testid="appointments-empty"]')
    expect(empty.exists()).toBe(true)
    expect(empty.text()).toContain('Er zijn geen afspraken in deze periode.')
    expect(wrapper.find('[data-testid="appointments-table"]').exists()).toBe(false)
  })

  it('renders appointment row and status badge', () => {
    const item = makeItem({
      id: 4,
      patientName: 'Sanne de Vries',
      specialistName: 'Dr. Smits',
      specialism: 'Dermatologie',
      status: 'Ingepland',
    })

    const wrapper = mount(PeriodAppointmentsTable, {
      props: {
        appointments: [item],
        role: 'Ziekenhuismedewerker',
      },
    })

    const row = wrapper.find('[data-testid="appointment-row-4"]')
    expect(row.exists()).toBe(true)
    expect(row.text()).toContain('Sanne de Vries')
    expect(row.text()).toContain('Dr. Smits')
    expect(row.text()).toContain('Dermatologie')
    expect(wrapper.find('[data-testid="appointment-status-4"]').exists()).toBe(true)
  })

  it('shows patient column for Specialist and hides specialist column', () => {
    const wrapper = mount(PeriodAppointmentsTable, {
      props: {
        appointments: [
          makeItem({ id: 2, patientName: 'Patiënt A', specialistName: 'Specialist B' }),
        ],
        role: 'Specialist',
      },
    })

    const headers = wrapper.findAll('thead th').map((th) => th.text().trim())
    expect(headers).toContain('Patiënt')
    expect(headers).not.toContain('Specialist')
    expect(wrapper.find('[data-testid="appointment-row-2"]').text()).toContain('Patiënt A')
  })

  it('shows specialist column for Patient and hides patient column', () => {
    const wrapper = mount(PeriodAppointmentsTable, {
      props: {
        appointments: [
          makeItem({ id: 3, patientName: 'Patiënt A', specialistName: 'Specialist B' }),
        ],
        role: 'Patient',
      },
    })

    const headers = wrapper.findAll('thead th').map((th) => th.text().trim())
    expect(headers).toContain('Specialist')
    expect(headers).not.toContain('Patiënt')
    expect(wrapper.find('[data-testid="appointment-row-3"]').text()).toContain('Specialist B')
  })

  it('renders cancel and reschedule buttons when allowed and emits events on click', async () => {
    const item = makeItem({
      id: 8,
      canCancel: true,
      canReschedule: true,
    })

    const wrapper = mount(PeriodAppointmentsTable, {
      props: { appointments: [item] },
    })

    const cancelBtn = wrapper.find('[data-testid="appointment-cancel-8"]')
    const rescheduleBtn = wrapper.find('[data-testid="appointment-reschedule-8"]')

    expect(cancelBtn.exists()).toBe(true)
    expect(rescheduleBtn.exists()).toBe(true)

    await cancelBtn.trigger('click')
    await rescheduleBtn.trigger('click')

    expect(wrapper.emitted('cancel')).toEqual([[item]])
    expect(wrapper.emitted('reschedule')).toEqual([[item]])
  })

  it('hides action buttons and shows screen-reader fallback when neither canCancel nor canReschedule is true', () => {
    const wrapper = mount(PeriodAppointmentsTable, {
      props: {
        appointments: [makeItem({ id: 9, canCancel: false, canReschedule: false })],
      },
    })

    expect(wrapper.find('[data-testid="appointment-cancel-9"]').exists()).toBe(false)
    expect(wrapper.find('[data-testid="appointment-reschedule-9"]').exists()).toBe(false)
    expect(wrapper.find('[data-testid="appointment-row-9"]').text()).toContain(
      'Geen acties mogelijk',
    )
  })
})

describe('PeriodAppointmentsTable voor een patiënt (PAT-02b)', () => {
  const appointments = [
    makeItem({ id: 1, startTime: '2024-03-01T09:00:00', status: 'Voltooid' }),
    makeItem({ id: 2, startTime: '2026-11-02T09:00:00', status: 'TeLaatGeannuleerd' }),
    makeItem({ id: 3, startTime: '2026-12-01T09:00:00', status: 'Ingepland' }),
    makeItem({ id: 4, startTime: '2027-01-10T09:00:00', status: 'Ingepland' }),
    makeItem({ id: 5, startTime: '2027-02-01T09:00:00', status: 'Geannuleerd' }),
    makeItem({ id: 6, startTime: '2027-06-15T09:00:00', status: 'Ingepland' }),
  ]

  function mountFor(role: 'Patient' | 'Specialist', items = appointments) {
    return mount(PeriodAppointmentsTable, { props: { appointments: items, role } })
  }
  const ids = (wrapper: ReturnType<typeof mountFor>) =>
    wrapper
      .findAll('tbody tr')
      .map((row) => Number(row.attributes('data-testid')?.replace('appointment-row-', '')))

  beforeEach(() => {
    vi.useFakeTimers({ now: new Date('2026-12-27T12:00:00'), toFake: ['Date'] })
  })
  afterEach(() => {
    vi.useRealTimers()
  })

  it('toont alles: eerst wat nog komt, daarna de rest met de nieuwste bovenaan', () => {
    expect(ids(mountFor('Patient'))).toEqual([4, 6, 5, 3, 2, 1])
  })

  it('zet alleen bij komende afspraken "Komt nog"', () => {
    const wrapper = mountFor('Patient')
    const upcoming = appointments
      .map((item) => item.id)
      .filter((id) => wrapper.find(`[data-testid="appointment-upcoming-${id}"]`).exists())
    expect(upcoming).toEqual([4, 6])
  })

  it('toont de locatie bij de patiënt, niet bij de specialist', () => {
    expect(mountFor('Patient').get('[data-label="Locatie"]').text()).toBe('Teststraat 1, Teststad')
    expect(mountFor('Specialist').find('[data-label="Locatie"]').exists()).toBe(false)
  })

  it.each([
    ['Ingepland', [4, 6, 3]],
    ['Voltooid', [1]],
    ['Geannuleerd', [5, 2]],
  ])('filtert op %s', async (status, expected) => {
    const wrapper = mountFor('Patient')
    await chooseOption(wrapper, '[data-testid="appointments-status-filter"]', status)
    expect(ids(wrapper)).toEqual(expected)
  })

  it('zet de filters terug op alle statussen', async () => {
    const wrapper = mountFor('Patient')
    await chooseOption(wrapper, '[data-testid="appointments-status-filter"]', 'Voltooid')
    await wrapper.get('[data-testid="appointments-reset-filters"]').trigger('click')
    expect(ids(wrapper)).toHaveLength(6)
  })

  it('zegt dat er nog geen afspraken zijn', () => {
    expect(mountFor('Patient', []).get('[data-testid="appointments-empty"]').text()).toBe(
      'U heeft nog geen afspraken.',
    )
  })
})
