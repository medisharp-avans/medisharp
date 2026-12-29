/** Een voorschrijving zoals de patiënt die ziet (PAT-02a), zie PrescriptionDTO op de server. */
export interface Prescription {
  id: number
  medication: string
  dosage: string | null
  frequency: string
  numberOfDoses: number
  /** Datum als 'yyyy-MM-dd'. */
  startDate: string
  endDate: string | null
  instructions: string | null
  specialistName: string
}

/** Kolommen waarop het overzicht gesorteerd kan worden (zie PrescriptionRepository). */
export type PrescriptionSortField =
  'Status' | 'Medication' | 'Dosage' | 'Frequency' | 'NumberOfDoses' | 'StartDate' | 'Specialist'

/** Alleen lopende of alleen afgelopen voorschrijvingen (PrescriptionStatus op de server). */
export type PrescriptionStatusFilter = 'Running' | 'Ended'

/** Zoeken, sorteren en pagina voor GET api/prescriptions/mine (PagedQuery op de server). */
export interface PrescriptionQuery {
  search?: string
  status?: PrescriptionStatusFilter
  sortBy?: PrescriptionSortField
  sortDescending?: boolean
  page: number
  pageSize: number
}
