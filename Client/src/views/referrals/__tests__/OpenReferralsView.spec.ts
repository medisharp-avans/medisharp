import { chooseOption } from '@/components/forms/__tests__/chooseOption'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { createPinia, setActivePinia } from 'pinia'
import { flushPromises, mount } from '@vue/test-utils'
import { useAuthStore } from '@/stores/auth'
import { Feature, features } from '@/features'
import { resetApiTransport, useApiTransport } from '@/services/__tests__/mockApiTransport'
import OpenReferralsView from '../OpenReferralsView.vue'
import { toast } from 'vue-sonner'

const row = {
  id: 1,
  specialism: 'KNO',
  treatmentCode: 'Z0005',
  patientName: 'Fictieve patiënt',
  bsn: '000000001',
  urgency: 'Regulier',
}
const fetchMock = vi.fn<typeof fetch>()
const view = () => mount(OpenReferralsView, { global: { stubs: { RouterLink: true } } })

function json(body: unknown, status = 200) {
  return new Response(JSON.stringify(body), { status })
}

/** A page as the server sends it (PagedResult). */
function pageOf(items: unknown[], totalPages = items.length > 0 ? 1 : 0, page = 1) {
  return { items, page, pageSize: 20, totalCount: items.length, totalPages }
}

const urlOfCall = (n: number) => String(fetchMock.mock.calls[n]![0])

beforeEach(() => {
  sessionStorage.clear()
  setActivePinia(createPinia())
  const auth = useAuthStore()
  auth.token = 'test-token'
  auth.expiresAt = new Date(Date.now() + 120_000).toISOString()
  fetchMock.mockReset()
  useApiTransport(fetchMock)
})

afterEach(() => {
  delete features[Feature.AppointmentAutoScheduling]
  resetApiTransport()
})

describe('Open verwijzingen', () => {
  it('toont de rij en vraagt de juiste pagina op bij vooruit en terug gaan', async () => {
    fetchMock.mockResolvedValueOnce(json(pageOf([row], 2)))
    fetchMock.mockResolvedValueOnce(
      json(pageOf([{ ...row, id: 2, patientName: 'Tweede patiënt' }], 2, 2)),
    )
    fetchMock.mockResolvedValueOnce(json(pageOf([row], 2)))
    const wrapper = view()
    expect(wrapper.text()).toContain('Verwijzingen laden')
    await flushPromises()
    expect(wrapper.get('tbody').text()).toContain(row.patientName)
    expect(wrapper.get('tbody').text()).toContain('Regulier')

    await wrapper.get('[data-testid="pagination-next"]').trigger('click')
    await flushPromises()
    expect(wrapper.get('tbody').text()).toContain('Tweede patiënt')

    await wrapper.get('[data-testid="pagination-previous"]').trigger('click')
    await flushPromises()
    expect(wrapper.get('tbody').text()).toContain(row.patientName)
    expect(
      [0, 1, 2].map((n) => new URL(urlOfCall(n), 'http://x').searchParams.get('page')),
    ).toEqual(['1', '2', '1'])
    expect(new Headers(fetchMock.mock.calls[0]?.[1]?.headers).get('Authorization')).toBe(
      'Bearer test-token',
    )
  })

  it('zoekt, filtert op urgentie en sorteert op de server', async () => {
    vi.useFakeTimers()
    fetchMock.mockImplementation(() => Promise.resolve(json(pageOf([row]))))
    const wrapper = view()
    await flushPromises()

    await wrapper.get('[data-testid="open-referrals-search"]').setValue(' KNO ')
    vi.advanceTimersByTime(300)
    await flushPromises()
    await chooseOption(wrapper, '[data-testid="open-referrals-urgency"]', 'Spoed')
    await flushPromises()
    await wrapper.get('[data-testid="open-referrals-sort-Bsn"]').trigger('click')
    await flushPromises()

    const last = new URL(urlOfCall(fetchMock.mock.calls.length - 1), 'http://x').searchParams
    expect(last.get('search')).toBe('KNO')
    expect(last.get('urgency')).toBe('Spoed')
    expect(last.get('sortBy')).toBe('Bsn')
    expect(last.get('sortDescending')).toBe('false')
    expect(last.get('page')).toBe('1')

    await wrapper.get('[data-testid="open-referrals-reset-filters"]').trigger('click')
    await flushPromises()
    const reset = new URL(urlOfCall(fetchMock.mock.calls.length - 1), 'http://x').searchParams
    expect([...reset.keys()].sort()).toEqual(['page', 'pageSize'])
    vi.useRealTimers()
  })

  it('toont een melding als er niets gevonden is', async () => {
    fetchMock.mockResolvedValueOnce(json(pageOf([])))
    const wrapper = view()
    await flushPromises()
    expect(wrapper.get('[data-testid="open-referrals-empty"]').text()).toContain(
      'Geen open verwijzingen',
    )
  })

  it.each([401, 403])('toont bij %s een toegangsmelding', async (status) => {
    fetchMock.mockResolvedValueOnce(json({}, status))
    const wrapper = view()
    await flushPromises()
    expect(toast.error).toHaveBeenCalledWith(
      expect.stringContaining('Je hebt geen toegang'),
      expect.objectContaining({ testId: 'open-referrals-error' }),
    )
    expect(wrapper.find('table').exists()).toBe(false)
  })

  it('toont een veilige boodschap bij een serverfout', async () => {
    fetchMock.mockResolvedValueOnce(json({ error: 'interne details' }, 500))
    view()
    await flushPromises()
    expect(toast.error).toHaveBeenCalledWith(
      'De open verwijzingen konden niet worden opgehaald.',
      expect.objectContaining({ testId: 'open-referrals-error' }),
    )
  })

  it.each([
    ['Ziekenhuismedewerker', true, true],
    ['Ziekenhuismedewerker', false, false],
    ['Huisarts', true, false],
  ] as const)(
    'toont de agendamelding volgens de rol %s met AFS-06 op %s',
    async (role, enabled, visible) => {
      features[Feature.AppointmentAutoScheduling] = enabled
      const auth = useAuthStore()
      auth.user = { id: 1, fullName: 'Fictieve gebruiker', email: 'fictief@example.test', role }
      fetchMock.mockResolvedValueOnce(
        json(pageOf([{ ...row, schedulingIssue: 'ExternalCalendarUnavailable' }])),
      )
      const wrapper = view()

      await flushPromises()
      expect(wrapper.text().includes('Externe agenda kon niet worden gecontroleerd.')).toBe(visible)
    },
  )
})
