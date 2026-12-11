import api from "@/services/api"
import type { ClaimStatus, ClaimDetails } from "@/types/claim"

export const claimService = {
    async getClaimDetails(claimId: number): Promise<ClaimDetails> {
        const response = await api.get(`claims/${claimId}`)
        return response.data
    },

    async updateClaimStatus(claimId: number, status: ClaimStatus): Promise<void> {
        await api.put(`claims/${claimId}/status`, { status })
    },

    async updateAmount(claimLineId: number, amount: number): Promise<void> {
        await api.put(`claims/lines/${claimLineId}/update-amount`, amount)
    },
}