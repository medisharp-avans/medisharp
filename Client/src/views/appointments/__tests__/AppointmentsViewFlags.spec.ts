import { beforeEach, describe, expect, it, vi } from 'vitest'
import { flushPromises, mount } from '@vue/test-utils'
import { createPinia, setActivePinia } from 'pinia'
import { Feature, features } from '@/features'

vi.mock('@/services/appointmentService', () => ({
  appointmentService: {
    getAppointments: vi.fn<() => Promise<unknown>>(async () => [
      {
        id: 1,
        startTime: '2027-01-04T09:00:00',
        endTime: '2027-01-04T09:30:00',
        patientName: 'Emma Testpersoon',
        specialistName: 'Dr. Jansen',
        specialism: 'Cardiologie',
        status: 'Ingepland',
        canCancel: true,
        canReschedule: true,
      },
    ]),
  },
}))

import AppointmentsView from '@/views/appointments/AppointmentsView.vue'

async function mountView() {
  const wrapper = mount(AppointmentsView)
  await flushPromises()
  return wrapper
}

describe('AppointmentsView feature flags', () => {
  beforeEach(() => setActivePinia(createPinia()))

  it.each([
    [Feature.AppointmentCancel, 'appointment-cancel-1', 'appointment-reschedule-1'],
    [Feature.AppointmentReschedule, 'appointment-reschedule-1', 'appointment-cancel-1'],
  ])('hides only its own button when %s is off', async (feature, hidden, shown) => {
    features[feature] = false
    const wrapper = await mountView()

    expect(wrapper.find(`[data-testid="${hidden}"]`).exists()).toBe(false)
    expect(wrapper.find(`[data-testid="${shown}"]`).exists()).toBe(true)
  })
})
