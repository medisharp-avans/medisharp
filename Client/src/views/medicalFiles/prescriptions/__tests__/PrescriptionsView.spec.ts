import { describe, it, expect, vi, beforeEach, afterEach } from 'vitest'
import { flushPromises, mount, RouterLinkStub } from '@vue/test-utils'
import { nextTick } from 'vue'
import { toast } from 'vue-sonner'
import { chooseOption } from '@/components/forms/__tests__/chooseOption'
import type { Prescription } from '@/types/prescription'
import type { PagedResult } from '@/types/pagination'

vi.mock('@/services/prescriptionService', () => ({
  prescriptionService: { getMine: vi.fn<(...args: unknown[]) => unknown>() },
}))

import { prescriptionService } from '@/services/prescriptionService'
import PrescriptionsView from '@/views/medicalFiles/prescriptions/PrescriptionsView.vue'

const getMine = vi.mocked(prescriptionService.getMine)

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

const pageOf = (
  items: Prescription[],
  overrides: Partial<PagedResult<Prescription>> = {},
): PagedResult<Prescription> => ({
  items,
  page: 1,
  pageSize: 20,
  totalCount: items.length,
  totalPages: items.length > 0 ? 1 : 0,
  ...overrides,
})

/** De query van het laatste verzoek. */
const params = () => getMine.mock.lastCall![0]

async function mountView() {
  const wrapper = mount(PrescriptionsView, { global: { stubs: { RouterLink: RouterLinkStub } } })
  await flushPromises()
  return wrapper
}

describe('PrescriptionsView', () => {
  beforeEach(() => {
    getMine.mockReset().mockResolvedValue(pageOf([]))
  })

  afterEach(() => {
    vi.useRealTimers()
  })

  // AC-PAT-02a_1 – Nieuwste bovenaan
  it('shows the prescriptions in the order of the server, newest first', async () => {
    getMine.mockResolvedValue(
      pageOf([
        prescription({ id: 3, medication: 'Omeprazol', startDate: '2025-06-10' }),
        prescription({ id: 2, medication: 'Ibuprofen', startDate: '2022-11-20' }),
        prescription({ id: 1, medication: 'Paracetamol', startDate: '2014-03-01' }),
      ]),
    )

    const wrapper = await mountView()

    expect(params().sortBy).toBeUndefined()
    expect(
      wrapper.findAll('[data-testid="prescription-medication"]').map((cell) => cell.text()),
    ).toEqual(['Omeprazol', 'Ibuprofen', 'Paracetamol'])
  })

  it('shows every detail in its own column, also when the dosage is missing', async () => {
    getMine.mockResolvedValue(
      pageOf([prescription(), prescription({ id: 2, dosage: null, instructions: null })]),
    )

    const wrapper = await mountView()

    const [first, second] = wrapper.findAll('[data-testid="prescription-row"]')
    const cells = (row: typeof first) => row!.findAll('td').map((td) => td.text())
    expect(cells(first)).toHaveLength(cells(second).length)
    expect(first!.find('[data-testid="prescription-dosage"]').text()).toBe('500 mg')
    expect(first!.find('[data-testid="prescription-frequency"]').text()).toBe('3x per dag')
    expect(first!.find('[data-testid="prescription-period"]').text()).toBe('1-2-2024 t/m 7-2-2024')
    expect(first!.find('[data-testid="prescription-specialist"]').text()).toBe('Dr. De Vries')
    expect(first!.text()).toContain('Innemen met eten')
    expect(second!.find('[data-testid="prescription-frequency"]').text()).toBe('3x per dag')
  })

  it('shows which prescriptions are still running and which have ended', async () => {
    vi.useFakeTimers({ toFake: ['Date'] })
    vi.setSystemTime(new Date('2026-12-21T12:00:00'))
    getMine.mockResolvedValue(
      pageOf([
        prescription({ id: 3, startDate: '2026-11-01', endDate: null }),
        prescription({ id: 2, startDate: '2026-12-01', endDate: '2027-01-10' }),
        prescription({ id: 1, startDate: '2014-03-01', endDate: '2014-03-08' }),
      ]),
    )

    const wrapper = await mountView()

    expect(
      wrapper.findAll('[data-testid="prescription-status"]').map((cell) => cell.text()),
    ).toEqual(['Lopend', 'Lopend', 'Afgelopen'])
  })

  it('searches after the user stops typing and starts at page 1 again', async () => {
    vi.useFakeTimers()
    getMine.mockResolvedValue(pageOf([prescription()], { totalPages: 2 }))
    const wrapper = await mountView()
    await wrapper.find('[data-testid="pagination-next"]').trigger('click')
    await flushPromises()
    expect(params().page).toBe(2)

    await wrapper.find('[data-testid="prescriptions-search"]').setValue('amox')
    vi.advanceTimersByTime(300)
    await nextTick()

    expect(params()).toMatchObject({ search: 'amox', page: 1 })
  })

  it('sorts on a column and toggles the direction', async () => {
    getMine.mockResolvedValue(pageOf([prescription()]))
    const wrapper = await mountView()

    await wrapper.find('[data-testid="prescriptions-sort-Medication"]').trigger('click')
    expect(params()).toMatchObject({ sortBy: 'Medication', sortDescending: false })

    await wrapper.find('[data-testid="prescriptions-sort-Medication"]').trigger('click')
    expect(params()).toMatchObject({ sortBy: 'Medication', sortDescending: true })
  })

  it('sorts on every column, also on the status', async () => {
    getMine.mockResolvedValue(pageOf([prescription()]))
    const wrapper = await mountView()

    for (const field of ['Status', 'Dosage', 'Frequency', 'NumberOfDoses', 'StartDate']) {
      await wrapper.find(`[data-testid="prescriptions-sort-${field}"]`).trigger('click')
      expect(params()).toMatchObject({ sortBy: field, sortDescending: false })
    }
  })

  it('filters on status and starts at page 1 again', async () => {
    getMine.mockResolvedValue(pageOf([prescription()], { totalPages: 2 }))
    const wrapper = await mountView()
    await wrapper.find('[data-testid="pagination-next"]').trigger('click')
    await flushPromises()
    expect(params().page).toBe(2)

    await chooseOption(wrapper, '[data-testid="prescriptions-status-filter"]', 'Running')
    await flushPromises()

    expect(params()).toMatchObject({ status: 'Running', page: 1 })
  })

  it('clears the search, status filter and sorting with the reset button', async () => {
    getMine.mockResolvedValue(pageOf([prescription()]))
    const wrapper = await mountView()
    const reset = wrapper.find('[data-testid="prescriptions-reset-filters"]')
    expect(reset.attributes('disabled')).toBeDefined()

    await wrapper.find('[data-testid="prescriptions-sort-Medication"]').trigger('click')
    expect(reset.attributes('disabled')).toBeUndefined()
    await reset.trigger('click')
    await flushPromises()

    expect(params().sortBy).toBeUndefined()
    expect(params().status).toBeUndefined()
    expect(reset.attributes('disabled')).toBeDefined()
  })

  it('says so when there are no prescriptions', async () => {
    const wrapper = await mountView()

    expect(wrapper.find('[data-testid="prescriptions-empty"]').text()).toBe(
      'U heeft nog geen voorschrijvingen.',
    )
  })

  it('shows an error toast when loading fails', async () => {
    getMine.mockRejectedValue(new Error('Network Error'))

    const wrapper = await mountView()

    expect(toast.error).toHaveBeenCalledWith(
      expect.stringContaining('konden niet worden geladen'),
      expect.objectContaining({ testId: 'prescriptions-error' }),
    )
    expect(wrapper.find('[data-testid="prescription-row"]').exists()).toBe(false)
  })
})
