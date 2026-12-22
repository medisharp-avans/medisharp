export type ResearchResultStatus = 'Concept' | 'Definitief' | 0 | 1

export interface ResearchResultAttachment {
  id: string
  fileName: string
  contentType: string
  sizeInBytes: number
  uploadedAt: string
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
}

export type StatusFilter = '' | 'Concept' | 'Definitief'
export type ResearchResultSortField = 'released_at' | 'type' | 'status'

export interface ResearchResultQuery {
  search?: string
  sortBy?: ResearchResultSortField
  status?: StatusFilter
  sortDescending?: boolean
  page?: number
  pageSize?: number
}
