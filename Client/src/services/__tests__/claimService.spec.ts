import { describe, it, expect, vi, beforeEach } from 'vitest'

// The real api module imports the router; replace it with a simple mock.
vi.mock('@/services/api', () => ({
  default: {
    get: vi.fn<(...args: unknown[]) => unknown>(),
    post: vi.fn<(...args: unknown[]) => unknown>(),
  },
}))

import api from '@/services/api'
import { claimService } from '@/services/claimService'
import { ClaimStatus } from '@/types/claim'

const get = vi.mocked(api.get)
const post = vi.mocked(api.post)

describe('claimService', () => {
  beforeEach(() => {
    get.mockReset()
    post.mockReset()
  })

  it('gets one page of the overview with the query as parameters', async () => {
    const page = { items: [], page: 2, pageSize: 20, totalCount: 0, totalPages: 0 }
    get.mockResolvedValue({ data: page })
    const signal = new AbortController().signal
    const query = { search: 'Jansen', status: ClaimStatus.ToReview, page: 2, pageSize: 20 }

    await expect(claimService.getOverview(query, signal)).resolves.toEqual(page)
    expect(get).toHaveBeenCalledWith('Claims', { params: query, signal })
  })

  it('gets the number of claims to review', async () => {
    get.mockResolvedValue({ data: 3 })

    await expect(claimService.getToReviewCount()).resolves.toBe(3)
    expect(get).toHaveBeenCalledWith('Claims/to-review-count')
  })

  it('gets the maximum number of claims per batch', async () => {
    get.mockResolvedValue({ data: 10 })

    await expect(claimService.getMaxBatchSize()).resolves.toBe(10)
    expect(get).toHaveBeenCalledWith('Claims/batches/max-size')
  })

  it('submits the claims as one batch without the error redirect', async () => {
    const batch = { batchId: 7, submittedAt: '2026-12-08T10:00:00Z', claims: [] }
    post.mockResolvedValue({ data: batch })

    await expect(claimService.submitBatch([1, 3])).resolves.toEqual(batch)
    expect(post).toHaveBeenCalledWith(
      'Claims/batches',
      { claimIds: [1, 3] },
      { skipErrorRedirect: true },
    )
  })

  it('resubmits a claim with the corrected policy number without the error redirect', async () => {
    post.mockResolvedValue({ data: undefined })

    await claimService.resubmit(4, 'POL-OK')
    expect(post).toHaveBeenCalledWith(
      'Claims/4/resubmit',
      { policyNumber: 'POL-OK' },
      { skipErrorRedirect: true },
    )
  })

  it('hands a claim over to manual handling without the error redirect', async () => {
    post.mockResolvedValue({ data: undefined })

    await claimService.handleManually(4)
    expect(post).toHaveBeenCalledWith('Claims/4/handle-manually', undefined, {
      skipErrorRedirect: true,
    })
  })
})
