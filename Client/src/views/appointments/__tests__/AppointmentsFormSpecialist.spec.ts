import { expect, it, vi } from 'vitest'
import { flushPromises, mount, RouterLinkStub } from '@vue/test-utils'
import { createPinia } from 'pinia'
import SearchableSelect from '@/components/forms/SearchableSelect.vue'
import DateTimeField from '@/components/forms/DateTimeField.vue'
import StepForm from '@/components/forms/StepForm.vue'
import TextAreaField from '@/components/forms/TextAreaField.vue'
import AppointmentsFormSpecialist from '../AppointmentsFormSpecialist.vue'

const push = vi.fn<(to: unknown) => Promise<void>>()
vi.mock('vue-router', async (importOriginal) => ({
  ...(await importOriginal<typeof import('vue-router')>()),
  useRouter: () => ({ push }),
}))

vi.mock('@/services/appointmentService', () => ({
  appointmentService: {
    getPatients: vi.fn<() => Promise<unknown>>(async () => [
      { patientId: 1, patientFullName: 'Jan Testpersoon' },
    ]),
    getTreatmentCodes: vi.fn<() => Promise<unknown>>(async () => [
      { code: 'KNO002', description: 'Consult', durationInQuarters: 2 },
    ]),
    createManualAppointment: vi.fn<() => Promise<unknown>>(async () => ({
      startTime: '2027-01-12T10:00:00',
      endTime: '2027-01-12T10:30:00',
    })),
  },
}))

it('gaat na het aanmaken terug naar de afsprakenpagina met een melding', async () => {
  const wrapper = mount(AppointmentsFormSpecialist, {
    global: { plugins: [createPinia()], stubs: { RouterLink: RouterLinkStub } },
  })
  await flushPromises()
  const [patient] = wrapper.findAllComponents(SearchableSelect)
  const patientOption = patient!.props('options')[0]!
  patient!.vm.$emit('update:modelValue', patientOption.value)
  wrapper.getComponent(StepForm).vm.$emit('update:modelValue', 1)
  await flushPromises()
  wrapper.getComponent(SearchableSelect).vm.$emit('update:modelValue', 'KNO002')
  wrapper.getComponent(StepForm).vm.$emit('update:modelValue', 2)
  await flushPromises()
  wrapper.getComponent(DateTimeField).vm.$emit('update:modelValue', '2027-01-12T10:00:00')
  wrapper.getComponent(TextAreaField).vm.$emit('update:modelValue', 'Controle')
  wrapper.getComponent(StepForm).vm.$emit('submit')
  await flushPromises()

  expect(push).toHaveBeenCalledWith({
    name: 'Appointments',
    state: { appointmentCreated: expect.stringContaining('Jan') },
  })
})
