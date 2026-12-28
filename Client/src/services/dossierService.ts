import api from '@/services/api'
import type { PagedResult } from '@/types/pagination'
import type { ResearchResultItem, ResearchResultQuery, StatusFilter } from '@/types/patient'

export const dossierService = {
  async getResearchResults(
    query: ResearchResultQuery = {},
    status?: StatusFilter,
    signal?: AbortSignal,
  ): Promise<PagedResult<ResearchResultItem>> {
    const response = await api.get<PagedResult<ResearchResultItem>>('dossier/researchresults', {
      params: {
        search: query.search || undefined,
        status: status || undefined,
        sortBy: query.sortBy,
        sortDescending: query.sortDescending,
        page: query.page ?? 1,
        pageSize: query.pageSize ?? 10,
      },
      signal,
    })
    return response.data
  },

  async downloadAttachment(attachmentId: string, signal?: AbortSignal): Promise<Blob> {
    const response = await api.get<Blob>(`dossier/attachments/${attachmentId}/download`, {
      responseType: 'blob',
      signal,
    })
    return response.data
  },

  async deleteResearchResult(id: number, signal?: AbortSignal): Promise<void> {
    await api.delete(`dossier/researchresults/${id}`, { signal })
  },
}
