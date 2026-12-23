import { mount } from '@vue/test-utils'
import { describe, expect, it } from 'vitest'
import DayAppointmentsTable from '../DayAppointmentsTable.vue'
import { AppointmentStatus, type Appointment } from '@/types/appointment'

function makeAppointment(overrides: Partial<Appointment> = {}): Appointment {
  return {
    id: 1,
    patientId: 42,
    patientFullName: 'Jan Jansen',
    startTime: '2026-12-14T09:05:00',
    endTime: '2026-12-14T09:35:00',
    status: AppointmentStatus.Ingepland,
    ...overrides,
  } as Appointment
}

describe('DayAppointmentsTable', () => {
  it('renders empty state when there are no appointments', () => {
    const wrapper = mount(DayAppointmentsTable, {
      props: { appointments: [] },
    })

    const empty = wrapper.find('[data-testid="appointments-empty"]')
    expect(empty.exists()).toBe(true)
    expect(empty.text()).toContain('Er zijn geen afspraken gevonden op deze datum.')
    expect(wrapper.find('table').exists()).toBe(false)
  })

  it('renders appointment rows with patientFullName, formatted times, and Dutch status label', () => {
    const wrapper = mount(DayAppointmentsTable, {
      props: {
        appointments: [
          makeAppointment({
            id: 10,
            patientFullName: 'Sanne de Vries',
            patientId: 99,
            startTime: '2026-12-14T08:03:00',
            endTime: '2026-12-14T08:33:00',
            status: AppointmentStatus.Ingepland,
          }),
        ],
      },
    })

    const row = wrapper.find('[data-testid="appointment-row-10"]')
    expect(row.exists()).toBe(true)
    expect(row.text()).toContain('10')
    expect(row.find('[data-testid="appointment-patient"]').text()).toBe('Sanne de Vries')
    expect(row.find('[data-testid="appointment-time"]').text()).toBe('08:03')
    expect(row.find('[data-testid="appointment-status"]').text()).toBe('Ingepland')
  })

  it('falls back to patientId when patientFullName is missing', () => {
    const wrapper = mount(DayAppointmentsTable, {
      props: {
        appointments: [
          makeAppointment({
            id: 12,
            patientId: 77,
            patientFullName: undefined,
          }),
        ],
      },
    })

    expect(wrapper.find('[data-testid="appointment-patient"]').text()).toBe('77')
  })

  it('enables complete button only for Ingepland appointments and emits complete event on click', async () => {
    const wrapper = mount(DayAppointmentsTable, {
      props: {
        appointments: [makeAppointment({ id: 5, status: AppointmentStatus.Ingepland })],
      },
    })

    const button = wrapper.find('[data-testid="appointment-complete-5"]')
    expect(button.attributes('disabled')).toBeUndefined()
    expect(button.text()).toBe('Afhandelen')

    await button.trigger('click')

    expect(wrapper.emitted('complete')).toEqual([[5]])
  })

  it('disables complete button and shows Afgehandeld for Voltooid appointments', () => {
    const wrapper = mount(DayAppointmentsTable, {
      props: {
        appointments: [makeAppointment({ id: 6, status: AppointmentStatus.Voltooid })],
      },
    })

    const button = wrapper.find('[data-testid="appointment-complete-6"]')
    expect(button.attributes('disabled')).toBeDefined()
    expect(button.text()).toBe('Afgehandeld')
    expect(wrapper.find('[data-testid="appointment-status"]').text()).toBe('Voltooid')
  })

  it('disables complete button and shows Geannuleerd for Geannuleerd appointments', () => {
    const wrapper = mount(DayAppointmentsTable, {
      props: {
        appointments: [makeAppointment({ id: 7, status: AppointmentStatus.Geannuleerd })],
      },
    })

    const button = wrapper.find('[data-testid="appointment-complete-7"]')
    expect(button.attributes('disabled')).toBeDefined()
    expect(button.text()).toBe('Geannuleerd')
    expect(wrapper.find('[data-testid="appointment-status"]').text()).toBe('Geannuleerd')
  })
})
