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
