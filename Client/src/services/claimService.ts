import api from '@/services/api'
import type {
  ClaimBatchResult,
  ClaimDetails,
  ClaimOverview,
  ClaimOverviewQuery,
  ClaimStatus,
  ResubmitClaimRequest,
  SubmitClaimBatchRequest,
} from '@/types/claim'
import type { PagedResult } from '@/types/pagination'

/** API calls for claims (declaraties). */
export const claimService = {
  /** One page of the claims overview. Pass a signal to cancel an older request. */
  async getOverview(
    query: ClaimOverviewQuery,
    signal?: AbortSignal,
  ): Promise<PagedResult<ClaimOverview>> {
    const { data } = await api.get<PagedResult<ClaimOverview>>('Claims', {
      params: query,
      signal,
    })
    return data
  },

  /** Number of claims that still have to be reviewed (all pages). */
  async getToReviewCount(): Promise<number> {
    const { data } = await api.get<number>('Claims/to-review-count')
    return data
  },

  /** The most claims one batch may hold (set by the server). */
  async getMaxBatchSize(): Promise<number> {
    const { data } = await api.get<number>('Claims/batches/max-size')
    return data
  },

  /**
   * Submits the claims to the insurer as one batch. No error redirect: a refused batch
   * (400/404/409) comes back as ProblemDetails with a reason the page shows to the user.
   */
  async submitBatch(claimIds: number[]): Promise<ClaimBatchResult> {
    const request: SubmitClaimBatchRequest = { claimIds }
    const { data } = await api.post<ClaimBatchResult>('Claims/batches', request, {
      skipErrorRedirect: true,
    })
    return data
  },

  async getClaimDetails(claimId: number): Promise<ClaimDetails> {
    const response = await api.get(`claims/${claimId}`)
    return response.data
  },

  /**
   * Sends a rejected claim to the insurer again with a corrected policy number.
   * No error redirect: the reason of a refusal (400/404/409) is shown to the user.
   */
  async resubmit(claimId: number, policyNumber: string): Promise<void> {
    const request: ResubmitClaimRequest = { policyNumber }
    await api.post(`Claims/${claimId}/resubmit`, request, { skipErrorRedirect: true })
  },

  /** Takes a claim that was not (fully) reimbursed out of the automatic flow. */
  async handleManually(claimId: number): Promise<void> {
    await api.post(`Claims/${claimId}/handle-manually`, undefined, { skipErrorRedirect: true })
  },

  async preparePatientInvoice(claimLineId: number, confirmedAmount: number): Promise<void> {
    await api.post(`Claims/lines/${claimLineId}/prepare-patient-invoice`, confirmedAmount, {
      skipErrorRedirect: true,
    })
  },

  async updateClaimStatus(claimId: number, status: ClaimStatus): Promise<string> {
    const response = await api.put(`claims/${claimId}/status`, { status })
    return response.data
  },

  async updateAmount(claimLineId: number, amount: number): Promise<void> {
    await api.put(`claims/lines/${claimLineId}/update-amount`, amount)
  },
}
