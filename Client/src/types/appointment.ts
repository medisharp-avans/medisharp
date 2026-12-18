export enum Specialism {
  Cardiologie = 0,
  Dermatologie = 1,
  Longgeneeskunde = 2,
  Oogheelkunde = 3,
  KNO = 4,
  Orthopedie = 5,
  Chirurgie = 6,
  Radiologie = 7,
  Laboratoriumgeneeskunde = 8,
  Revalidatiegeneeskunde = 9,
  Psychiatrie = 10,
  Algemeen = 11,
}

export enum ReferralUrgency {
  Regulier = 0,
  Urgent = 1,
  Spoed = 2,
}

export interface Patient {
  patientId: number | null
  patientFullName: string | null
  bsn?: string | null
  email?: string | null
  phoneNumber?: string | null
  address?: string | null
  postalCode?: string | null
  houseNumber?: string | null
  city?: string | null
}

export interface Specialist {
  specialistId: number | null
  specialistFullName: string | null
}

export interface TreatmentCode {
  code: string
  description: string
  durationInQuarters?: number
}

export interface OverdueReferralAppointmentsPage {
  items: { referralId: number; patientName: string; specialism: string; startTime: string }[]
  hasNextPage: boolean
}

/** GET /api/timeslots?specialism=KNO&treatmentCode=KNO002&from=2027-01-11&days=14 */
export interface TimeSlot {
  specialistId: number
  specialistName: string
  /** ISO zonder tijdzone, bijvoorbeeld 2027-01-12T10:00:00 */
  startTime: string
}

/** GET /api/referrals */
export interface ReferralListItem {
  id: number
  patientName: string
  specialism: Specialism
  urgency: string
  status: string
}
