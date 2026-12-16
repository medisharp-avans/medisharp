import { describe, it, expect } from 'vitest'
import { mount, RouterLinkStub } from '@vue/test-utils'
import AppointmentCreated from '@/components/appointments/AppointmentCreated.vue'

function mountCreated() {
  return mount(AppointmentCreated, {
    props: {
      patient: 'Jan Jansen',
      startTime: '2027-01-12T10:00:00',
      endTime: '2027-01-12T11:00:00',
      details: [{ label: 'Behandelcode', value: 'KNO002 – Consult' }],
    },
    global: { stubs: { RouterLink: RouterLinkStub } },
  })
}

describe('AppointmentCreated', () => {
  it('shows that the appointment was created, with its details', () => {
    const wrapper = mountCreated()

    expect(wrapper.get('[data-testid="message"]').attributes('role')).toBe('status')
    expect(wrapper.get('[data-testid="created-patient"]').text()).toBe('Jan Jansen')
    expect(wrapper.get('[data-testid="created-when"]').text()).toContain('10:00')
    expect(wrapper.text()).toContain('KNO002 – Consult')
  })

  it('links to the appointments overview', () => {
    const wrapper = mountCreated()

    expect(wrapper.getComponent(RouterLinkStub).props('to')).toEqual({ name: 'Appointments' })
  })

  it('emits plan-another when the user wants to plan another appointment', async () => {
    const wrapper = mountCreated()

    await wrapper.get('[data-testid="plan-another"]').trigger('click')

    expect(wrapper.emitted('plan-another')).toHaveLength(1)
  })
})
