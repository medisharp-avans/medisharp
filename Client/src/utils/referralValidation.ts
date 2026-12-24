import type { ReferralDraft } from '@/types/referrals'

/** The fields with a text value; the preferred specialist is a choice from a list and has no rules of its own. */
export type ReferralTextField = Exclude<keyof ReferralDraft, 'preferredSpecialistId'>

/** The id of the input of every referral field, so an error can be shown at, and focus moved to, the right input. */
export const referralFieldIds: Record<keyof ReferralDraft, string> = {
  patientFirstName: 'patient-first-name',
  patientNamePrefix: 'patient-name-prefix',
  patientLastName: 'patient-last-name',
  bsn: 'patient-bsn',
  patientPostalCode: 'patient-postal-code',
  patientHouseNumber: 'patient-house-number',
  patientPhoneNumber: 'patient-phone',
  patientEmailAddress: 'patient-email',
  specialism: 'referral-specialty',
  treatmentCode: 'referral-treatment',
  preferredSpecialistId: 'referral-preferred-specialist',
  urgency: 'referral-urgency',
  reasonForReferral: 'referral-reason',
  medicalInformation: 'referral-medical-information',
  medication: 'referral-medication',
  allergies: 'referral-allergies',
}

/** The fields in the order of the form, for the first invalid field. */
export const referralFieldOrder = Object.keys(referralFieldIds).filter(
  (field) => field !== 'preferredSpecialistId',
) as ReferralTextField[]

/**
 * Checks a BSN with the "elfproef": the first eight digits times 9 to 2, minus the last digit,
 * must be a multiple of 11.
 */
export function isValidBsn(bsn: string): boolean {
  if (!/^[0-9]{9}$/.test(bsn)) return false
  const digits = [...bsn].map(Number)
  const sum = digits.slice(0, 8).reduce((total, digit, index) => total + digit * (9 - index), 0)
  return (sum - digits[8]!) % 11 === 0
}

const maxLengths: Partial<Record<ReferralTextField, [number, string]>> = {
  patientFirstName: [100, 'De voornaam'],
  patientNamePrefix: [100, 'Het tussenvoegsel'],
  patientLastName: [100, 'De achternaam'],
  patientHouseNumber: [10, 'Het huisnummer'],
  patientPhoneNumber: [20, 'Het telefoonnummer'],
  patientEmailAddress: [254, 'Het e-mailadres'],
}

const requiredMessages: Partial<Record<ReferralTextField, string>> = {
  patientFirstName: 'Vul de voornaam in.',
  patientLastName: 'Vul de achternaam in.',
  bsn: 'Vul het BSN in.',
  patientPostalCode: 'Vul de postcode in.',
  patientHouseNumber: 'Vul het huisnummer in.',
  patientEmailAddress: 'Vul het e-mailadres in.',
  specialism: 'Kies een specialisme uit de lijst.',
  treatmentCode: 'Kies een behandeling uit de lijst.',
  urgency: 'Kies een urgentie.',
  reasonForReferral: 'Vul de reden van verwijzing in.',
  medicalInformation: 'Vul de relevante medische gegevens in.',
  medication: 'Vul de medicatie in, of geef aan dat er geen medicatie is.',
  allergies: 'Vul de allergieën in, of geef aan dat er geen allergieën bekend zijn.',
}

/**
 * Checks one field of the referral form and says what is wrong in words the user can act on.
 * The rules are the ones the server applies, so the user sees a problem before saving.
 *
 * @returns The message, or `undefined` when the value is fine.
 */
export function validateReferralField(field: ReferralTextField, value: string): string | undefined {
  const text = value.trim()
  const required = requiredMessages[field]
  if (!text) return required

  const max = maxLengths[field]
  if (max && text.length > max[0]) return `${max[1]} mag maximaal ${max[0]} tekens bevatten.`

  switch (field) {
    case 'bsn':
      if (!/^[0-9]{9}$/.test(text)) return 'Vul een BSN van 9 cijfers in.'
      if (!isValidBsn(text)) return 'Dit BSN is niet geldig. Controleer de cijfers.'
      return undefined
    case 'patientPostalCode':
      return /^[0-9]{4} ?[A-Za-z]{2}$/.test(text)
        ? undefined
        : 'Vul een postcode in met 4 cijfers en 2 letters, bijvoorbeeld 1234 AB.'
    case 'patientEmailAddress':
      return /^[^\s@]+@[^\s@]+\.[^\s@]+$/.test(text)
        ? undefined
        : 'Vul een geldig e-mailadres in, bijvoorbeeld naam@voorbeeld.nl.'
    case 'patientPhoneNumber':
      return /^[0-9+\-()\s]+$/.test(text)
        ? undefined
        : 'Vul een telefoonnummer in met alleen cijfers, bijvoorbeeld 0612345678.'
    default:
      return undefined
  }
}

/** Checks the whole referral form. Returns the message per invalid field; empty when everything is fine. */
export function validateReferral(draft: ReferralDraft): Partial<Record<ReferralTextField, string>> {
  const errors: Partial<Record<ReferralTextField, string>> = {}
  for (const field of referralFieldOrder) {
    const message = validateReferralField(field, draft[field] ?? '')
    if (message) errors[field] = message
  }
  return errors
}
