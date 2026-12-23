import { mount } from '@vue/test-utils'
import { describe, expect, it } from 'vitest'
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
