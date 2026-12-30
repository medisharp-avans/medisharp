import api from '@/services/api'
import type { Prescription, PrescriptionQuery } from '@/types/prescription'
import type { PagedResult } from '@/types/pagination'

/** API calls for the prescriptions of the logged in patient (PAT-02a). */
export const prescriptionService = {
  /** One page of the own prescriptions. Pass a signal to cancel an older request. */
  async getMine(
    query: PrescriptionQuery,
    signal?: AbortSignal,
  ): Promise<PagedResult<Prescription>> {
    const { data } = await api.get<PagedResult<Prescription>>('prescriptions/mine', {
      params: query,
      signal,
    })
    return data
  },
}
