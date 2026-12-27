import { describe, it, expect, vi, beforeEach } from 'vitest'

// The real api module imports the router; replace it with a simple mock.
vi.mock('@/services/api', () => ({
  default: { get: vi.fn<(...args: unknown[]) => unknown>() },
}))

import api from '@/services/api'
import { auditService } from '@/services/auditService'

const get = vi.mocked(api.get)

describe('auditService', () => {
  beforeEach(() => get.mockReset())

  it('gets one page of the audit trail with the query as parameters', async () => {
    const page = { items: [], page: 1, pageSize: 20, totalCount: 0, totalPages: 0 }
    get.mockResolvedValue({ data: page })
    const signal = new AbortController().signal
    const query = { search: 'devries', action: 'Inzien' as const, page: 1, pageSize: 20 }

    await expect(auditService.getLogs(query, signal)).resolves.toEqual(page)
    expect(get).toHaveBeenCalledWith('auditlogs', { params: query, signal })
  })
})
