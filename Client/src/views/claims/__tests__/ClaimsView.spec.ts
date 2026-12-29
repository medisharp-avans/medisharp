import { chooseOption } from '@/components/forms/__tests__/chooseOption'
import { describe, it, expect, vi, beforeEach, afterEach } from 'vitest'
import { flushPromises, mount } from '@vue/test-utils'
import { nextTick } from 'vue'
import { Feature, features } from '@/features'
import { ClaimStatus, type ClaimBatchResult, type ClaimOverview } from '@/types/claim'
import type { PagedResult } from '@/types/pagination'

vi.mock('@/services/claimService', () => ({
  claimService: {
    getOverview: vi.fn<(...args: unknown[]) => unknown>(),
    getToReviewCount: vi.fn<(...args: unknown[]) => unknown>(),
    getMaxBatchSize: vi.fn<(...args: unknown[]) => unknown>(),
    submitBatch: vi.fn<(...args: unknown[]) => unknown>(),
  },
}))

import { claimService } from '@/services/claimService'
import ClaimsView from '@/views/claims/ClaimsView.vue'
import { toast } from 'vue-sonner'

const claim = (
  id: number,
  status: ClaimStatus,
  overrides: Partial<ClaimOverview> = {},
): ClaimOverview => ({
  id,
  patientId: 1,
  patientName: 'Jan Jansen',
  policyNumber: 'ABC123456',
  status,
  lineCount: 1,
  totalAmount: 75,
  outcome: null,
  reviewedByName: null,
  createdAt: '2026-11-20T09:00:00Z',
  submittedAt: null,
  lastModifiedAt: '2026-11-21T09:00:00Z',
  submitBlock: null,
  ...overrides,
})

const pageOf = (
  items: ClaimOverview[],
  overrides: Partial<PagedResult<ClaimOverview>> = {},
): PagedResult<ClaimOverview> => ({
  items,
  page: 1,
  pageSize: 20,
  totalCount: items.length,
  totalPages: items.length > 0 ? 1 : 0,
  ...overrides,
})

const getOverview = vi.mocked(claimService.getOverview)
const getToReviewCount = vi.mocked(claimService.getToReviewCount)
const getMaxBatchSize = vi.mocked(claimService.getMaxBatchSize)
const submitBatch = vi.mocked(claimService.submitBatch)

/** The query of the most recent overview request. */
const params = () => getOverview.mock.lastCall![0]

/** Mounts the page and waits until the first requests are answered. */
async function mountView() {
  const wrapper = mount(ClaimsView)
  await flushPromises()
  return wrapper
}

describe('ClaimsView', () => {
  beforeEach(() => {
    getOverview.mockReset().mockResolvedValue(pageOf([]))
    getToReviewCount.mockReset().mockResolvedValue(0)
    getMaxBatchSize.mockReset().mockResolvedValue(10)
    submitBatch.mockReset()
  })

  afterEach(() => {
    vi.useRealTimers()
  })

  it('hides selecting and submitting when the DEC-01 flag is off', async () => {
    features[Feature.ClaimsSubmit] = false
    getOverview.mockResolvedValue(pageOf([claim(1, ClaimStatus.ReadyToSend)]))
    const wrapper = await mountView()

    expect(wrapper.find('[data-testid="claim-row-1"]').exists()).toBe(true)
    expect(wrapper.find('[data-testid="claims-selection"]').exists()).toBe(false)
    expect(wrapper.find('[data-testid="claim-select-1"]').exists()).toBe(false)
    expect(wrapper.find('[data-testid="claims-select-page"]').exists()).toBe(false)
    expect(getMaxBatchSize).not.toHaveBeenCalled()
  })

  it('marks claims that still need to be reviewed', async () => {
    getOverview.mockResolvedValue(
      pageOf([claim(1, ClaimStatus.ToReview), claim(2, ClaimStatus.Processed)]),
    )
    getToReviewCount.mockResolvedValue(1)
    const wrapper = await mountView()

    expect(wrapper.find('[data-testid="claim-row-1"]').classes()).toContain('bg-amber-50')
    expect(wrapper.find('[data-testid="claim-row-2"]').classes()).not.toContain('bg-amber-50')
    expect(wrapper.find('[data-testid="claim-status-1"]').text()).toBe('Te controleren')
    expect(wrapper.find('[data-testid="claims-to-review-count"]').text()).toContain(
      '1 declaratie moet nog gecontroleerd worden',
    )
  })

  it('shows the number right-aligned and the reviewer, empty when not reviewed', async () => {
    getOverview.mockResolvedValue(
      pageOf([
        claim(1, ClaimStatus.ReadyToSend, { reviewedByName: 'Sanne Medewerker' }),
        claim(2, ClaimStatus.ToReview),
      ]),
    )
    const wrapper = await mountView()

    expect(wrapper.find('[data-testid="claim-number-1"]').classes()).toContain('text-right')
    expect(wrapper.find('[data-testid="claim-reviewed-by-1"]').text()).toBe('Sanne Medewerker')
    expect(wrapper.find('[data-testid="claim-reviewed-by-2"]').text()).toBe('')
  })

  it('shows when a claim was submitted, with the weekday and time, and nothing when it was not', async () => {
    getOverview.mockResolvedValue(
      pageOf([
        claim(1, ClaimStatus.Processed, { submittedAt: '2026-12-03T10:15:00Z' }),
        claim(2, ClaimStatus.ToReview),
      ]),
    )
    const wrapper = await mountView()

    const submitted = wrapper.find('[data-testid="claim-submitted-at-1"]').text()
    expect(submitted).toMatch(/3 dec\.? 2026/)
    expect(submitted).toMatch(/^do\.? /)
    expect(submitted).toMatch(/\d{2}:\d{2}$/)
    expect(wrapper.find('[data-testid="claim-submitted-at-2"]').text()).toBe('')
  })

  it('formats the total amount in euros', async () => {
    getOverview.mockResolvedValue(pageOf([claim(1, ClaimStatus.ToReview, { totalAmount: 420 })]))
    const wrapper = await mountView()

    expect(wrapper.find('[data-testid="claim-total-1"]').text().replace(/\s/g, ' ')).toBe(
      '€ 420,00',
    )
  })

  it('selects one claim, all claims on the page, and clears the selection', async () => {
    getOverview.mockResolvedValue(
      pageOf([
        claim(1, ClaimStatus.ReadyToSend),
        claim(2, ClaimStatus.Processed),
        claim(3, ClaimStatus.ToReview),
        claim(4, ClaimStatus.HandledManually),
      ]),
    )
    const wrapper = await mountView()
    const count = () => wrapper.find('[data-testid="selection-count"]').text()

    await wrapper.find('[data-testid="claim-select-1"]').trigger('change')
    expect(count()).toContain('declaratie geselecteerd')

    // Claim 1 is the only one that can be selected, so "select all" now clears it again.
    await wrapper.find('[data-testid="claims-select-page"]').trigger('change')
    expect(count()).toBe('Selecteer declaraties met de vakjes in de tabel')

    await wrapper.find('[data-testid="claims-select-page"]').trigger('change')
    // Processed, to-review and manually handled claims have no checkbox, so "select all" skips them.
    expect(wrapper.find('[data-testid="claim-select-2"]').exists()).toBe(false)
    expect(wrapper.find('[data-testid="claim-select-3"]').exists()).toBe(false)
    expect(wrapper.find('[data-testid="claim-select-4"]').exists()).toBe(false)
    expect(count()).toContain('1 declaratie geselecteerd')
    expect(wrapper.find('[data-testid="selection-badge"]').text()).toBe('1')

    await wrapper.find('[data-testid="claims-clear-selection"]').trigger('click')
    expect(count()).toBe('Selecteer declaraties met de vakjes in de tabel')
  })

  it('enables the submit button only when the selected claims are ready to send', async () => {
    getOverview.mockResolvedValue(pageOf([claim(1, ClaimStatus.ReadyToSend)]))
    const wrapper = await mountView()
    const button = () => wrapper.find('[data-testid="claims-submit-batch"]')

    expect(button().text()).toBe('Batch indienen')
    expect(button().attributes('disabled')).toBeDefined()
    await wrapper.find('[data-testid="claim-select-1"]').trigger('change')
    expect(button().attributes('disabled')).toBeUndefined()
    expect(wrapper.find('[data-testid="tooltip"]').exists()).toBe(false)
  })

  it('disables the submit button and explains why when the server says a selected claim may not be sent', async () => {
    getOverview.mockResolvedValue(
      pageOf([
        claim(1, ClaimStatus.ReadyToSend),
        claim(4, ClaimStatus.ReadyToSend, {
          submittedAt: '2026-12-08T10:00:00Z',
          submitBlock: 'AlreadySubmitted',
        }),
        claim(5, ClaimStatus.ReadyToSend, { submitBlock: 'TreatmentWithoutCode' }),
      ]),
    )
    const wrapper = await mountView()

    for (const id of [1, 4, 5])
      await wrapper.find(`[data-testid="claim-select-${id}"]`).trigger('change')

    expect(wrapper.find('[data-testid="claims-submit-batch"]').attributes('disabled')).toBeDefined()
    expect(wrapper.find('[data-testid="tooltip"]').text()).toBe(
      'Declaratie 4 is al ingediend. Declaratie 5 heeft een behandeling zonder behandelcode.',
    )
    expect(
      wrapper.find('[data-testid="claims-clear-selection"]').attributes('disabled'),
    ).toBeUndefined()

    await wrapper.find('[data-testid="claim-select-4"]').trigger('change')
    await wrapper.find('[data-testid="claim-select-5"]').trigger('change')
    expect(
      wrapper.find('[data-testid="claims-submit-batch"]').attributes('disabled'),
    ).toBeUndefined()
  })

  it('selects no more claims than the server allows in one batch', async () => {
    getMaxBatchSize.mockResolvedValue(2)
    getOverview.mockResolvedValue(
      pageOf([
        claim(1, ClaimStatus.ReadyToSend),
        claim(2, ClaimStatus.ReadyToSend),
        claim(3, ClaimStatus.ReadyToSend),
      ]),
    )
    const wrapper = await mountView()
    const checkbox = (id: number) =>
      wrapper.find<HTMLInputElement>(`[data-testid="claim-select-${id}"]`)

    // Select all stops at the maximum, from the top of the page.
    await wrapper.find('[data-testid="claims-select-page"]').trigger('change')
    expect(checkbox(1).element.checked).toBe(true)
    expect(checkbox(2).element.checked).toBe(true)
    expect(checkbox(3).element.checked).toBe(false)
    expect(checkbox(3).attributes('disabled')).toBeDefined()
    expect(checkbox(1).attributes('disabled')).toBeUndefined()
    expect(
      wrapper.find<HTMLInputElement>('[data-testid="claims-select-page"]').element.checked,
    ).toBe(true)
    expect(
      wrapper.find('[data-testid="claims-submit-batch"]').attributes('disabled'),
    ).toBeUndefined()

    // A place opens up when one is unselected.
    await checkbox(1).trigger('change')
    expect(checkbox(3).attributes('disabled')).toBeUndefined()
    await checkbox(3).trigger('change')
    expect(checkbox(3).element.checked).toBe(true)

    // Clicking select all again clears the selection of this page.
    await wrapper.find('[data-testid="claims-select-page"]').trigger('change')
    expect(checkbox(2).element.checked).toBe(false)
    expect(checkbox(3).element.checked).toBe(false)
  })

  it('submits the selected claims as one batch, then clears the selection and reloads', async () => {
    getOverview.mockResolvedValue(
      pageOf([
        claim(1, ClaimStatus.ReadyToSend),
        claim(2, ClaimStatus.ReadyToSend),
        claim(3, ClaimStatus.ReadyToSend),
      ]),
    )
    const batch: ClaimBatchResult = {
      batchId: 7,
      submittedAt: '2026-12-08T10:00:00Z',
      claims: [
        { claimId: 1, policyNumber: 'A', lines: [], totalAmount: 0 },
        { claimId: 3, policyNumber: 'C', lines: [], totalAmount: 0 },
      ],
    }
    submitBatch.mockResolvedValue(batch)
    const wrapper = await mountView()
    getOverview.mockClear()
    getToReviewCount.mockClear()

    await wrapper.find('[data-testid="claim-select-1"]').trigger('change')
    await wrapper.find('[data-testid="claim-select-3"]').trigger('change')
    await wrapper.find('[data-testid="claims-submit-batch"]').trigger('click')
    await flushPromises()

    expect(submitBatch).toHaveBeenCalledWith([1, 3])
    expect(toast.success).toHaveBeenCalledWith(
      'Batch 7 met 2 declaraties ingediend bij de verzekeraar.',
      expect.objectContaining({ testId: 'claims-submit-message' }),
    )
    expect(wrapper.find('[data-testid="selection-count"]').text()).toBe(
      'Selecteer declaraties met de vakjes in de tabel',
    )
    expect(getOverview).toHaveBeenCalledTimes(1)
    expect(getToReviewCount).toHaveBeenCalledTimes(1)
  })

  it('goes back to page 1 after submitting a batch', async () => {
    getOverview.mockResolvedValue(pageOf([claim(21, ClaimStatus.ReadyToSend)], { totalPages: 2 }))
    submitBatch.mockResolvedValue({ batchId: 8, submittedAt: '2026-12-09T15:00:00Z', claims: [] })
    const wrapper = await mountView()
    await wrapper.find('[data-testid="pagination-next"]').trigger('click')
    await flushPromises()
    expect(params().page).toBe(2)
    getOverview.mockClear()

    await wrapper.find('[data-testid="claim-select-21"]').trigger('change')
    await wrapper.find('[data-testid="claims-submit-batch"]').trigger('click')
    await flushPromises()

    expect(getOverview).toHaveBeenCalledTimes(1)
    expect(params().page).toBe(1)
  })

  it('shows why the server refused the batch and keeps the selection', async () => {
    getOverview.mockResolvedValue(pageOf([claim(4, ClaimStatus.ReadyToSend)]))
    submitBatch.mockRejectedValue(new Error('Declaratie 4 heeft geen behandelingen.'))
    const wrapper = await mountView()
    getOverview.mockClear()

    await wrapper.find('[data-testid="claim-select-4"]').trigger('change')
    await wrapper.find('[data-testid="claims-submit-batch"]').trigger('click')
    await flushPromises()

    expect(toast.error).toHaveBeenCalledWith(
      'Declaratie 4 heeft geen behandelingen.',
      expect.objectContaining({ testId: 'claims-submit-message' }),
    )
    expect(wrapper.find('[data-testid="selection-count"]').text()).toContain(
      '1 declaratie geselecteerd',
    )
    expect(getOverview).not.toHaveBeenCalled()
  })

  it('sorts on a column and toggles the direction', async () => {
    getOverview.mockResolvedValue(pageOf([claim(1, ClaimStatus.ToReview)]))
    const wrapper = await mountView()

    // Opens sorted on status, with the arrow of that column active.
    expect(params()).toMatchObject({ sortBy: 'Status', sortDescending: false })
    expect(
      wrapper
        .find('[data-testid="claims-sort-Status"]')
        .element.closest('th')!
        .getAttribute('aria-sort'),
    ).toBe('ascending')

    await wrapper.find('[data-testid="claims-sort-Patient"]').trigger('click')
    expect(params()).toMatchObject({ sortBy: 'Patient', sortDescending: false })

    await wrapper.find('[data-testid="claims-sort-Patient"]').trigger('click')
    expect(params()).toMatchObject({ sortBy: 'Patient', sortDescending: true })
  })

  it('clears the search and sort with the reset button', async () => {
    vi.useFakeTimers()
    getOverview.mockResolvedValue(pageOf([claim(1, ClaimStatus.ToReview)]))
    const wrapper = await mountView()
    const reset = () => wrapper.find('[data-testid="claims-reset-filters"]')

    expect(reset().attributes('disabled')).toBeDefined()

    await wrapper.find('[data-testid="claims-sort-Patient"]').trigger('click')
    expect(reset().attributes('disabled')).toBeUndefined()
    await wrapper.find('[data-testid="claims-search"]').setValue('Jansen')
    vi.advanceTimersByTime(300)
    await nextTick()
    expect(params()).toMatchObject({ search: 'Jansen', sortBy: 'Patient' })

    await reset().trigger('click')
    expect(params().search).toBeUndefined()
    expect(params().sortBy).toBe('Status')
    expect((wrapper.find('[data-testid="claims-search"]').element as HTMLInputElement).value).toBe(
      '',
    )
    expect(reset().attributes('disabled')).toBeDefined()
  })

  it('sends the search term after the user stops typing and goes back to page 1', async () => {
    vi.useFakeTimers()
    getOverview.mockResolvedValue(
      pageOf([claim(1, ClaimStatus.ToReview)], { totalPages: 3, page: 2 }),
    )
    const wrapper = await mountView()

    await wrapper.find('[data-testid="pagination-next"]').trigger('click')
    expect(params().page).toBe(2)

    await wrapper.find('[data-testid="claims-search"]').setValue('  Jansen ')
    expect(params().search).toBeUndefined()

    vi.advanceTimersByTime(300)
    await nextTick()
    expect(params()).toMatchObject({ search: 'Jansen', page: 1 })
  })

  it('shows a message when the search finds nothing', async () => {
    vi.useFakeTimers()
    getOverview.mockResolvedValue(pageOf([]))
    const wrapper = await mountView()

    await wrapper.find('[data-testid="claims-search"]').setValue('bestaat niet')
    vi.advanceTimersByTime(300)
    await nextTick()

    expect(wrapper.find('[data-testid="claims-empty"]').text()).toBe(
      'Geen declaraties gevonden voor deze zoekterm.',
    )
  })

  it('still shows the claims when the to-review count cannot be loaded', async () => {
    getOverview.mockResolvedValue(pageOf([claim(1, ClaimStatus.ToReview)]))
    getToReviewCount.mockRejectedValue(new Error('Er is iets misgegaan.'))
    const wrapper = await mountView()

    expect(wrapper.find('[data-testid="claim-row-1"]').exists()).toBe(true)
    expect(wrapper.find('[data-testid="claims-to-review-count"]').exists()).toBe(false)
  })

  it('hides the to-review banner when nothing needs to be reviewed', async () => {
    getOverview.mockResolvedValue(pageOf([claim(1, ClaimStatus.Processed)]))
    getToReviewCount.mockResolvedValue(0)
    const wrapper = await mountView()

    expect(wrapper.find('[data-testid="claims-to-review-count"]').exists()).toBe(false)
  })

  it('filters on status, goes back to page 1 and clears the filter with the reset button', async () => {
    getOverview.mockResolvedValue(pageOf([claim(1, ClaimStatus.ToReview)], { totalPages: 3 }))
    const wrapper = await mountView()
    const reset = () => wrapper.find('[data-testid="claims-reset-filters"]')

    await wrapper.find('[data-testid="pagination-next"]').trigger('click')
    expect(params().status).toBeUndefined()

    await chooseOption(
      wrapper,
      '[data-testid="claims-status-filter"]',
      String(ClaimStatus.ReadyToSend),
    )
    expect(params()).toMatchObject({ status: ClaimStatus.ReadyToSend, page: 1 })
    expect(reset().attributes('disabled')).toBeUndefined()

    await reset().trigger('click')
    expect(params().status).toBeUndefined()
    expect(reset().attributes('disabled')).toBeDefined()
  })

  it('shows an error message when loading fails', async () => {
    getOverview.mockRejectedValue(new Error('Er is iets misgegaan.'))
    await mountView()

    expect(toast.error).toHaveBeenCalledWith(
      'De declaraties konden niet worden geladen. Probeer het later opnieuw.',
      expect.objectContaining({ testId: 'claims-error' }),
    )
  })

  it('refreshes the list and the to-review count in the background, e.g. after the insurer processed a claim', async () => {
    vi.useFakeTimers()
    getOverview.mockResolvedValue(pageOf([claim(1, ClaimStatus.ReadyToSend)]))
    const wrapper = await mountView()
    getOverview.mockResolvedValue(pageOf([claim(1, ClaimStatus.Processed)]))
    getToReviewCount.mockClear()

    vi.advanceTimersByTime(15_000)
    await flushPromises()

    expect(getToReviewCount).toHaveBeenCalledTimes(1)
    expect(wrapper.find('[data-testid="claims-table"]').text()).toContain('Verwerkt')
  })

  it('keeps showing the list when a background refresh fails', async () => {
    vi.useFakeTimers()
    getOverview.mockResolvedValue(pageOf([claim(1, ClaimStatus.ReadyToSend)]))
    const wrapper = await mountView()
    getOverview.mockRejectedValue(new Error('Er is iets misgegaan.'))

    vi.advanceTimersByTime(15_000)
    await flushPromises()

    expect(toast.error).not.toHaveBeenCalled()
    expect(wrapper.find('[data-testid="claims-table"]').text()).toContain('Klaar om te versturen')
  })

  it('sorts on outcome when a processed status is chosen and on status otherwise', async () => {
    getOverview.mockResolvedValue(pageOf([claim(1, ClaimStatus.Processed)]))
    const wrapper = await mountView()
    const sortHeader = (field: string) =>
      wrapper.find(`[data-testid="claims-sort-${field}"]`).element.closest('th')!

    await chooseOption(
      wrapper,
      '[data-testid="claims-status-filter"]',
      String(ClaimStatus.Processed),
    )
    expect(params()).toMatchObject({
      status: ClaimStatus.Processed,
      sortBy: 'Outcome',
      sortDescending: false,
    })
    expect(sortHeader('Outcome').getAttribute('aria-sort')).toBe('ascending')

    await chooseOption(
      wrapper,
      '[data-testid="claims-status-filter"]',
      String(ClaimStatus.ReadyToSend),
    )
    expect(params()).toMatchObject({ status: ClaimStatus.ReadyToSend, sortBy: 'Status' })
  })

  it('shows the outcome next to the status and filters on it', async () => {
    getOverview.mockResolvedValue(
      pageOf([
        claim(1, ClaimStatus.Processed, { outcome: 'ActionRequired' }),
        claim(2, ClaimStatus.ToReview),
      ]),
    )
    const wrapper = await mountView()

    expect(wrapper.find('[data-testid="claim-outcome-1"]').text()).toBe('Actie nodig')
    expect(wrapper.find('[data-testid="claim-outcome-2"]').exists()).toBe(false)
    expect(params().outcome).toBeUndefined()

    await chooseOption(wrapper, '[data-testid="claims-outcome-filter"]', 'ActionRequired')
    expect(params()).toMatchObject({ outcome: 'ActionRequired', page: 1 })

    await wrapper.find('[data-testid="claims-reset-filters"]').trigger('click')
    expect(params().outcome).toBeUndefined()
  })
})
