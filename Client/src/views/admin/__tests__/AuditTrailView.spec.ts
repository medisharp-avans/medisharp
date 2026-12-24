import { chooseOption } from '@/components/forms/__tests__/chooseOption'
import { describe, it, expect, vi, beforeEach, afterEach } from 'vitest'
import { flushPromises, mount } from '@vue/test-utils'
import type { AuditLogEntry } from '@/types/auditLog'
import type { PagedResult } from '@/types/pagination'

vi.mock('@/services/auditService', () => ({
  auditService: { getLogs: vi.fn<(...args: unknown[]) => unknown>() },
}))

import { auditService } from '@/services/auditService'
import AuditTrailView from '@/views/admin/AuditTrailView.vue'
import { toast } from 'vue-sonner'

const getLogs = vi.mocked(auditService.getLogs)

/** The query of the n-th request. */
const queryOfCall = (n: number) => getLogs.mock.calls[n]![0] as unknown as Record<string, unknown>

const entry = (id: number, overrides: Partial<AuditLogEntry> = {}): AuditLogEntry => ({
  id,
  timestamp: '2027-01-12T10:00:00Z',
  userId: 3,
  userEmail: 'devries@test.nl',
  userRole: 'Specialist',
  action: 'Wijzigen',
  entityType: 'Appointment',
  entityId: '12',
  patientId: 1,
  details: 'Gewijzigde velden: Status',
  ...overrides,
})

function pageOf(
  items: AuditLogEntry[],
  overrides: Partial<PagedResult<AuditLogEntry>> = {},
): PagedResult<AuditLogEntry> {
  return {
    items,
    page: 1,
    pageSize: 20,
    totalCount: items.length,
    totalPages: items.length > 0 ? 1 : 0,
    ...overrides,
  }
}

async function mountView() {
  const wrapper = mount(AuditTrailView)
  await flushPromises()
  return wrapper
}

describe('AuditTrailView', () => {
  beforeEach(() => {
    getLogs.mockReset().mockResolvedValue(pageOf([entry(2)]))
  })

  afterEach(() => {
    vi.useRealTimers()
  })

  it('shows who did what with which patient, newest first', async () => {
    const wrapper = await mountView()

    const row = wrapper.find('[data-testid="audit-row"]')
    expect(row.text()).toContain('devries@test.nl')
    expect(row.text()).toContain('Specialist')
    expect(row.text()).toContain('Wijzigen')
    expect(row.text()).toContain('Appointment #12')
    expect(row.text()).toContain('Gewijzigde velden: Status')
    expect(wrapper.find('[data-testid="audit-count"]').text()).toBe('1 regel')
    expect(queryOfCall(0)).toMatchObject({ sortBy: 'Timestamp', sortDescending: true, page: 1 })
  })

  it('searches after the user stops typing, with the filters in the query', async () => {
    vi.useFakeTimers()
    const wrapper = await mountView()
    expect(getLogs).toHaveBeenCalledTimes(1)

    await wrapper.find('[data-testid="audit-search"]').setValue(' devries@test.nl ')
    await wrapper.find('[data-testid="audit-filter-patient"]').setValue(' Jansen ')
    await chooseOption(wrapper, '[data-testid="audit-filter-action"]', 'Inzien')
    vi.advanceTimersByTime(300)
    await flushPromises()

    expect(getLogs).toHaveBeenCalledTimes(3)
    expect(queryOfCall(2)).toMatchObject({
      search: 'devries@test.nl',
      patient: 'Jansen',
      action: 'Inzien',
      page: 1,
    })
  })

  it('includes the whole end date by searching until the next day', async () => {
    const wrapper = await mountView()

    await wrapper.find('[data-testid="audit-filter-to"] input').setValue('2027-01-12')
    await flushPromises()

    const to = new Date(queryOfCall(1).to as string)
    expect(to.getTime()).toBe(new Date(2027, 0, 13).getTime())
  })

  it('sorts on a column and flips the direction on a second click', async () => {
    const wrapper = await mountView()

    await wrapper.find('[data-testid="audit-sort-User"]').trigger('click')
    await flushPromises()
    expect(queryOfCall(1)).toMatchObject({ sortBy: 'User', sortDescending: false })

    await wrapper.find('[data-testid="audit-sort-User"]').trigger('click')
    await flushPromises()
    expect(queryOfCall(2)).toMatchObject({ sortBy: 'User', sortDescending: true })
  })

  it('clears the search, filters and sort again', async () => {
    const wrapper = await mountView()
    await chooseOption(wrapper, '[data-testid="audit-filter-action"]', 'Inzien')
    await flushPromises()

    await wrapper.find('[data-testid="audit-reset-filters"]').trigger('click')
    await flushPromises()

    const last = queryOfCall(getLogs.mock.calls.length - 1)
    expect(last.action).toBeUndefined()
    expect(last).toMatchObject({ sortBy: 'Timestamp', sortDescending: true, page: 1 })
  })

  it('goes to the next page', async () => {
    getLogs.mockResolvedValue(pageOf([entry(2)], { totalCount: 25, totalPages: 2 }))
    const wrapper = await mountView()

    await wrapper.find('[data-testid="pagination-next"]').trigger('click')
    await flushPromises()

    expect(queryOfCall(1)).toMatchObject({ page: 2 })
  })

  it('shows a message when nothing matches', async () => {
    getLogs.mockResolvedValue(pageOf([]))
    const wrapper = await mountView()

    expect(wrapper.find('[data-testid="audit-empty"]').exists()).toBe(true)
  })

  it('shows an error message when loading fails', async () => {
    getLogs.mockRejectedValue(new Error('Network Error'))
    const wrapper = await mountView()

    expect(toast.error).toHaveBeenCalledWith(
      'De audit trail kon niet worden geladen. Probeer het later opnieuw.',
      expect.objectContaining({ testId: 'audit-error' }),
    )
    expect(wrapper.find('[data-testid="audit-table"]').exists()).toBe(false)
  })
})
