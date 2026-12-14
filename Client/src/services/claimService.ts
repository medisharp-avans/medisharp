import api from '@/services/api'
import { endpoints } from '@/services/endpoints'
import type {
  ClaimBatchResult,
  ClaimDetails,
  ClaimOverview,
  ClaimOverviewQuery,
  ClaimStatus,
  SubmitClaimBatchRequest,
} from '@/types/claim'
import type { PagedResult } from '@/types/pagination'

/** API calls for claims (declaraties, user story DEC-01). */
export const claimService = {
  /** One page of the claims overview. Pass a signal to cancel an older request. */
  async getOverview(
    query: ClaimOverviewQuery,
    signal?: AbortSignal,
  ): Promise<PagedResult<ClaimOverview>> {
    const { data } = await api.get<PagedResult<ClaimOverview>>(endpoints.claims.overview, {
      params: query,
      signal,
    })
    return data
  },

  /** Number of claims that still have to be reviewed (all pages). */
  async getToReviewCount(): Promise<number> {
    const { data } = await api.get<number>(endpoints.claims.toReviewCount)
    return data
  },

  /** The most claims one batch may hold (set by the server). */
  async getMaxBatchSize(): Promise<number> {
    const { data } = await api.get<number>(endpoints.claims.maxBatchSize)
    return data
  },

  /**
   * Submits the claims to the insurer as one batch. No error redirect: a refused batch
   * (400/404/409) comes back as ProblemDetails with a reason the page shows to the user.
   */
  async submitBatch(claimIds: number[]): Promise<ClaimBatchResult> {
    const request: SubmitClaimBatchRequest = { claimIds }
    const { data } = await api.post<ClaimBatchResult>(endpoints.claims.submitBatch, request, {
      skipErrorRedirect: true,
    })
    return data
  },

  async getClaimDetails(claimId: number): Promise<ClaimDetails> {
    const response = await api.get(`claims/${claimId}`)
    return response.data
  },

  async updateClaimStatus(claimId: number, status: ClaimStatus): Promise<string> {
    const response = await api.put(`claims/${claimId}/status`, { status })
    return response.data
  },

  async updateAmount(claimLineId: number, amount: number): Promise<void> {
    await api.put(`claims/lines/${claimLineId}/update-amount`, amount)
  },
}
