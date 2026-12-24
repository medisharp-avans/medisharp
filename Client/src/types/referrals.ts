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
  { saved: true; planned: boolean } | { saved: false; message: string; fields: string[] }

export interface OpenReferral {
  id: number
  specialism: string
  treatmentCode: string
  patientName: string
  bsn: string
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
