import api from '@/services/api'
import type { PagedResult } from '@/types/pagination'
import type {
  ResearchResultItem,
  ResearchResultQuery,
  CreateResearchResultPayload,
  UpdateResearchResultPayload,
  StatusFilter,
} from '@/types/patient'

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

  async getResearchResultById(id: number, signal?: AbortSignal): Promise<ResearchResultItem> {
    const response = await api.get<ResearchResultItem>(`dossier/researchresults/${id}`, {
      signal,
    })
    return response.data
  },

  async createResearchResult(
    payload: CreateResearchResultPayload,
    signal?: AbortSignal,
  ): Promise<ResearchResultItem> {
    const formData = new FormData()
    formData.append('PatientId', String(payload.patientId))
    formData.append('Status', String(payload.status))
    formData.append('Type', payload.type.trim())

    if (payload.value && payload.value.trim().length > 0) {
      formData.append('Value', payload.value.trim())
    }

    if (payload.note && payload.note.trim().length > 0) {
      formData.append('Note', payload.note.trim())
    }

    for (const file of payload.attachments ?? []) {
      formData.append('Attachments', file, file.name)
    }

    const response = await api.post<ResearchResultItem>('dossier/researchresults', formData, {
      headers: { 'Content-Type': 'multipart/form-data' },
      signal,
      skipErrorRedirect: true,
    })
    return response.data
  },

  async updateResearchResult(
    id: number,
    payload: UpdateResearchResultPayload,
    signal?: AbortSignal,
  ): Promise<ResearchResultItem> {
    const formData = new FormData()

    if (payload.status !== undefined) {
      formData.append('Status', String(payload.status))
    }

    if (payload.type !== undefined) {
      formData.append('Type', payload.type.trim())
    }

    if (payload.value !== undefined) {
      formData.append('Value', payload.value?.trim() ?? '')
    }

    if (payload.note !== undefined) {
      formData.append('Note', payload.note?.trim() ?? '')
    }

    for (const attachmentId of payload.removeAttachmentIds ?? []) {
      formData.append('RemoveAttachmentIds', attachmentId)
    }

    for (const file of payload.attachments ?? []) {
      formData.append('NewAttachments', file, file.name)
    }

    const response = await api.put<ResearchResultItem>(`dossier/researchresults/${id}`, formData, {
      headers: { 'Content-Type': 'multipart/form-data' },
      signal,
      skipErrorRedirect: true,
    })
    return response.data
  },

  async downloadAttachment(attachmentId: string, signal?: AbortSignal): Promise<Blob> {
    const response = await api.get<Blob>(`dossier/attachments/${attachmentId}/download`, {
      responseType: 'blob',
      signal,
      skipErrorRedirect: true,
    })
    return response.data
  },

  async deleteResearchResult(id: number, signal?: AbortSignal): Promise<void> {
    await api.delete(`dossier/researchresults/${id}`, { signal, skipErrorRedirect: true })
  },
}
