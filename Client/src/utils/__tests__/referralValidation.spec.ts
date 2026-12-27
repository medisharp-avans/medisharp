import { describe, expect, it } from 'vitest'
import type { ReferralDraft } from '@/types/referrals'
import { isValidBsn, validateReferral, validateReferralField } from '@/utils/referralValidation'

const validDraft: ReferralDraft = {
  specialism: 'KNO',
  treatmentCode: 'Z0005',
  bsn: '999994396',
  patientFirstName: 'Sam',
  patientNamePrefix: '',
  patientLastName: 'Dalen',
  patientPostalCode: '1234 AB',
  patientHouseNumber: '12A',
  patientPhoneNumber: '',
  patientEmailAddress: 'sam@example.test',
  reasonForReferral: 'Klachten',
  medicalInformation: 'Geen bijzonderheden',
  medication: 'Geen medicatie',
  allergies: 'Geen bekende allergieën',
  urgency: 'Regulier',
}

describe('isValidBsn', () => {
  it.each(['999994396', '999994931', '999993653', '123456782'])('accepts %s', (bsn) => {
    expect(isValidBsn(bsn)).toBe(true)
  })

  it.each(['999994397', '123456789', '12345678', '1234567890', 'abcdefghi', ''])(
    'rejects %s',
    (bsn) => {
      expect(isValidBsn(bsn)).toBe(false)
    },
  )
})

describe('validateReferralField', () => {
  it('asks for a BSN, then says whether it is a number of 9 digits, then checks the digits', () => {
    expect(validateReferralField('bsn', '')).toBe('Vul het BSN in.')
    expect(validateReferralField('bsn', '1234')).toBe('Vul een BSN van 9 cijfers in.')
    expect(validateReferralField('bsn', '999994397')).toBe(
      'Dit BSN is niet geldig. Controleer de cijfers.',
    )
    expect(validateReferralField('bsn', '999994396')).toBeUndefined()
  })

  it.each([
    ['1234 AB', undefined],
    ['1234ab', undefined],
    ['1234', 'Vul een postcode in met 4 cijfers en 2 letters, bijvoorbeeld 1234 AB.'],
    ['', 'Vul de postcode in.'],
  ])('postcode %j', (value, message) => {
    expect(validateReferralField('patientPostalCode', value)).toBe(message)
  })

  it.each([
    ['sam@example.test', undefined],
    ['sam@example', 'Vul een geldig e-mailadres in, bijvoorbeeld naam@voorbeeld.nl.'],
    ['sam example.test', 'Vul een geldig e-mailadres in, bijvoorbeeld naam@voorbeeld.nl.'],
    ['', 'Vul het e-mailadres in.'],
  ])('e-mailadres %j', (value, message) => {
    expect(validateReferralField('patientEmailAddress', value)).toBe(message)
  })

  it('does not require a phone number or a name prefix, but checks a phone number that is there', () => {
    expect(validateReferralField('patientPhoneNumber', '')).toBeUndefined()
    expect(validateReferralField('patientNamePrefix', '')).toBeUndefined()
    expect(validateReferralField('patientPhoneNumber', '06 1234-5678')).toBeUndefined()
    expect(validateReferralField('patientPhoneNumber', 'Fictief')).toContain('telefoonnummer')
  })

  it('treats spaces as empty and reports too long text in words', () => {
    expect(validateReferralField('patientFirstName', '   ')).toBe('Vul de voornaam in.')
    expect(validateReferralField('patientFirstName', 'a'.repeat(101))).toBe(
      'De voornaam mag maximaal 100 tekens bevatten.',
    )
    expect(validateReferralField('patientHouseNumber', '1'.repeat(11))).toBe(
      'Het huisnummer mag maximaal 10 tekens bevatten.',
    )
  })

  it('says what to choose for the two lists', () => {
    expect(validateReferralField('specialism', '')).toBe('Kies een specialisme uit de lijst.')
    expect(validateReferralField('treatmentCode', '')).toBe('Kies een behandeling uit de lijst.')
  })
})

describe('validateReferral', () => {
  it('finds nothing in a valid form', () => {
    expect(validateReferral(validDraft)).toEqual({})
  })

  it('returns a message for every invalid field, in the order of the form', () => {
    const errors = validateReferral({
      ...validDraft,
      patientFirstName: '',
      bsn: '1',
      medication: '',
    })

    expect(Object.keys(errors)).toEqual(['patientFirstName', 'bsn', 'medication'])
  })
})
