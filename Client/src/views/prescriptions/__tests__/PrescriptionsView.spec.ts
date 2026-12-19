import { describe, it, expect, vi, beforeEach } from 'vitest'
import { flushPromises, mount } from '@vue/test-utils'
import api from '@/services/api'
import PrescriptionsView from '@/views/prescriptions/PrescriptionsView.vue'
import type { Prescription } from '@/types/prescription'

vi.mock('@/services/api', () => ({
  default: { get: vi.fn<() => void>() },
}))

const get = vi.mocked(api.get)

function prescription(overrides: Partial<Prescription> = {}): Prescription {
  return {
    id: 1,
    medication: 'Amoxicilline',
    dosage: '500 mg',
    frequency: '3x per dag',
    numberOfDoses: 21,
    startDate: '2024-02-01',
    endDate: '2024-02-07',
    instructions: 'Innemen met eten',
    specialistName: 'Dr. De Vries',
    ...overrides,
  }
}

describe('PrescriptionsView', () => {
  beforeEach(() => {
    get.mockReset()
  })

  // AC-PAT-02a_1 – Nieuwste bovenaan
  it('shows all prescriptions in the order of the server, newest first', async () => {
    get.mockResolvedValue({
      data: [
        prescription({ id: 3, medication: 'Omeprazol', startDate: '2025-06-10' }),
        prescription({ id: 2, medication: 'Ibuprofen', startDate: '2022-11-20' }),
        prescription({ id: 1, medication: 'Paracetamol', startDate: '2014-03-01' }),
      ],
    })

    const wrapper = mount(PrescriptionsView)
    await flushPromises()

    const rows = wrapper.findAll('[data-testid="prescription-row"]')
    expect(rows.map((row) => row.find('[data-testid="prescription-medication"]').text())).toEqual([
      'Omeprazol',
      'Ibuprofen',
      'Paracetamol',
    ])
  })

  it('shows the dosage, how often, the period and who prescribed it', async () => {
    get.mockResolvedValue({ data: [prescription()] })

    const wrapper = mount(PrescriptionsView)
    await flushPromises()

    const row = wrapper.find('[data-testid="prescription-row"]')
    expect(row.text()).toContain('500 mg')
    expect(row.text()).toContain('3x per dag')
    expect(row.text()).toContain('1-2-2024')
    expect(row.text()).toContain('7-2-2024')
    expect(row.text()).toContain('Innemen met eten')
    expect(row.text()).toContain('Dr. De Vries')
  })

  it('says so when there are no prescriptions', async () => {
    get.mockResolvedValue({ data: [] })

    const wrapper = mount(PrescriptionsView)
    await flushPromises()

    expect(wrapper.find('[data-testid="prescriptions-empty"]').exists()).toBe(true)
  })

  it('shows an error when loading fails', async () => {
    get.mockRejectedValue(new Error('Network Error'))

    const wrapper = mount(PrescriptionsView)
    await flushPromises()

    expect(wrapper.find('[data-testid="prescriptions-error"]').exists()).toBe(true)
  })
})
