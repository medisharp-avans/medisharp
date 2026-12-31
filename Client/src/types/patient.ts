export type ResearchResultStatus = 'Concept' | 'Definitief' | 0 | 1

export interface CreateResearchResultPayload {
  patientId: number
  status: ResearchResultStatus
  type: string
  value?: string | null
  note?: string | null
  attachments?: File[]
}

export interface UpdateResearchResultPayload {
  status?: ResearchResultStatus
  type?: string
  value?: string | null
  note?: string | null
  removeAttachmentIds?: string[]
  attachments?: File[]
}

export interface ResearchResultAttachment {
  id: string
  fileName: string
  contentType: string
  sizeInBytes: number
  uploadedAt: string
}

export interface ResearchResultPatientInfo {
  id: number
  name: string
  bsn?: string | null
  email?: string | null
}

export interface ResearchResultItem {
  id: number
  status: ResearchResultStatus
  type: string
  value: string
  note: string
  releasedAt: string
  enteredByName: string
  attachments: ResearchResultAttachment[]
  patient?: ResearchResultPatientInfo | null
}

export type StatusFilter = '' | 'Concept' | 'Definitief'
export type ResearchResultSortField = 'released_at' | 'type' | 'status'

export interface ResearchResultQuery {
  search?: string
  sortBy?: ResearchResultSortField
  sortDescending?: boolean
  page?: number
  pageSize?: number
}
