export type ReferralDraft = Record<
  | 'specialism'
  | 'treatmentCode'
  | 'bsn'
  | 'patientFirstName'
  | 'patientNamePrefix'
  | 'patientLastName'
  | 'patientPostalCode'
  | 'patientHouseNumber'
  | 'patientPhoneNumber'
  | 'patientEmailAddress'
  | 'reasonForReferral'
  | 'medicalInformation'
  | 'medication'
  | 'allergies'
  | 'urgency',
  string
> & {
  preferredSpecialistId?: number
}

/** `planned` is true when the server planned an appointment right away (status Ingepland). */
export type ReferralSaveResult =
  | { saved: true; planned: boolean }
  | {
      saved: false
      /** What went wrong as a whole, for when no field is to blame. */
      message: string
      /** The fields the server found a problem with. */
      fields: string[]
      /**
       * The server's own words per field, only for messages this client knows are safe to show,
       * for example `{ patientEmailAddress: 'Dit e-mailadres hoort al bij een andere patiënt' }`.
       */
      fieldMessages: Record<string, string>
    }

export type ReferralUrgency = 'Regulier' | 'Urgent' | 'Spoed'

export const referralUrgencies: ReferralUrgency[] = ['Regulier', 'Urgent', 'Spoed']

/** Tailwind classes for the urgency badge, so every view shows an urgency in the same colour. */
export const referralUrgencyClasses: Record<ReferralUrgency, string> = {
  Regulier: 'bg-gray-100 text-gray-800 border-gray-200',
  Urgent: 'bg-amber-100 text-amber-900 border-amber-300',
  Spoed: 'bg-red-100 text-red-900 border-red-200',
}

/** Columns the server can sort GET api/referrals/open on (PagedQuery.SortBy, case-insensitive text). */
export type OpenReferralSortField = 'Specialism' | 'TreatmentCode' | 'Patient' | 'Bsn' | 'Urgency'

/** Query string of GET api/referrals/open (PagedQuery plus the urgency filter). */
export interface OpenReferralQuery {
  search?: string
  urgency?: ReferralUrgency
  sortBy?: OpenReferralSortField
  sortDescending?: boolean
  page: number
  pageSize: number
}

export interface OpenReferral {
  id: number
  specialism: string
  treatmentCode: string
  patientName: string
  bsn: string
  urgency: ReferralUrgency
  schedulingIssue?: 'ExternalCalendarUnavailable'
}

export interface ReferralPatient {
  bsn: string
  patientFirstName: string
  patientNamePrefix: string | null
  patientLastName: string
  patientPostalCode: string
  patientHouseNumber: string
  patientPhoneNumber: string | null
  patientEmailAddress: string
}

export interface ReferralPatientSearch {
  patients: ReferralPatient[]
  hasMore: boolean
}

export interface ReferralOptions {
  medication: string[]
  allergies: string[]
}

export interface TreatmentCodeDTO {
  code: string
  description: string
  durationInQuarters: number
}

export interface SpecialistOption {
  id: number
  name: string
}

export const referralFieldLabels: Record<string, string> = {
  bsn: 'BSN',
  patientFirstName: 'Voornaam',
  patientNamePrefix: 'Tussenvoegsel',
  patientLastName: 'Achternaam',
  patientPostalCode: 'Postcode',
  patientHouseNumber: 'Huisnummer',
  patientPhoneNumber: 'Telefoonnummer',
  patientEmailAddress: 'E-mailadres',
  specialism: 'Specialisme',
  preferredSpecialistId: 'Voorkeursspecialist',
  treatmentCode: 'Behandeling',
  reasonForReferral: 'Reden van verwijzing en vraagstelling aan de specialist',
  medicalInformation: 'Relevante medische gegevens',
  medication: 'Medicatie',
  allergies: 'Allergieën',
  urgency: 'Urgentie',
  attachments: 'Bijlagen',
}
