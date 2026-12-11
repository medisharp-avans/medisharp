import { describe, it, expect, vi, beforeEach } from 'vitest'
import { flushPromises, mount } from '@vue/test-utils'
import api from '@/services/api'
import AuditTrailView from '@/views/admin/AuditTrailView.vue'
import type { AuditLogPage } from '@/types/auditLog'

vi.mock('@/services/api', () => ({
  default: { get: vi.fn<() => void>() },
}))

const get = vi.mocked(api.get)

/** The query parameters of the n-th GET request. */
function paramsOfCall(n: number): Record<string, unknown> {
  return (get.mock.calls[n]![1] as { params: Record<string, unknown> }).params
}

function page(overrides: Partial<AuditLogPage> = {}): AuditLogPage {
  return {
    items: [
      {
        id: 2,
        timestamp: '2027-01-12T10:00:00Z',
        userId: 3,
        userEmail: 'devries@test.nl',
        userRole: 'Specialist',
        action: 'Wijzigen',
        entityType: 'Appointment',
        entityId: '12',
        patientId: 1,
        details: 'Gewijzigde velden: Status',
      },
    ],
    page: 1,
    pageSize: 50,
    totalCount: 1,
    ...overrides,
  }
}

describe('AuditTrailView', () => {
  beforeEach(() => {
    get.mockReset()
    get.mockResolvedValue({ data: page() })
  })

  it('shows who did what with which patient', async () => {
    const wrapper = mount(AuditTrailView)
    await flushPromises()

    const row = wrapper.find('[data-testid="audit-row"]')
    expect(row.text()).toContain('devries@test.nl')
    expect(row.text()).toContain('Specialist')
    expect(row.text()).toContain('Wijzigen')
    expect(row.text()).toContain('Appointment #12')
    expect(row.text()).toContain('Gewijzigde velden: Status')
  })

  it('only searches with the filters after pressing Zoeken', async () => {
    const wrapper = mount(AuditTrailView)
    await flushPromises()
    expect(get).toHaveBeenCalledTimes(1)

    await wrapper.find('[data-testid="audit-filter-patient"] input').setValue(' Jansen ')
    await wrapper.find('[data-testid="audit-filter-user"] input').setValue('devries@test.nl')
    await wrapper.find('[data-testid="audit-filter-action"]').setValue('Inzien')
    await flushPromises()
    expect(get).toHaveBeenCalledTimes(1)

    await wrapper.find('[data-testid="audit-filters"]').trigger('submit')
    await flushPromises()

    expect(get).toHaveBeenCalledTimes(2)
    expect(paramsOfCall(1)).toMatchObject({
      patient: 'Jansen',
      user: 'devries@test.nl',
      action: 'Inzien',
      page: 1,
    })
  })

  it('includes the whole end date by searching until the next day', async () => {
    const wrapper = mount(AuditTrailView)
    await flushPromises()

    await wrapper.find('[data-testid="audit-filter-to"] input').setValue('2027-01-12')
    await wrapper.find('[data-testid="audit-filters"]').trigger('submit')
    await flushPromises()

    const to = new Date(paramsOfCall(1).to as string)
    expect(to.getTime()).toBe(new Date(2027, 0, 13).getTime())
  })

  it('shows a message when nothing matches', async () => {
    get.mockResolvedValue({ data: page({ items: [], totalCount: 0 }) })
    const wrapper = mount(AuditTrailView)
    await flushPromises()

    expect(wrapper.find('[data-testid="audit-empty"]').exists()).toBe(true)
  })
})
