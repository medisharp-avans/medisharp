import { describe, it, expect } from 'vitest'
import { ref } from 'vue'
import { patientDescription, usePatientLookup } from '@/composables/forms/usePatientLookup'
import type { Patient } from '@/types/appointment'

const jan: Patient = {
  patientId: 1,
  patientFullName: 'Jan Jansen',
  bsn: '111222333',
  email: 'jan@example.nl',
  phoneNumber: '0612345678',
  address: 'Teststraat 1',
  postalCode: '1234 AB',
  city: 'Utrecht',
}

describe('patientDescription', () => {
  it('contains all searchable patient details', () => {
    expect(patientDescription(jan)).toBe(
      'BSN 111222333 · jan@example.nl · 0612345678 · Teststraat 1, 1234 AB Utrecht',
    )
  })

  it('uses the house number when no street address is stored', () => {
    const patient: Patient = {
      patientId: 2,
      patientFullName: 'Emma de Vries',
      bsn: '999888777',
      address: '',
      postalCode: '1230 OO',
      houseNumber: '12',
    }

    expect(patientDescription(patient)).toBe('BSN 999888777 · nr. 12, 1230 OO')
  })

  it('returns undefined when there are no details', () => {
    expect(patientDescription({ patientId: 3, patientFullName: 'Piet' })).toBeUndefined()
  })
})

describe('usePatientLookup', () => {
  it('shows the patient details as description of the option', () => {
    const { options } = usePatientLookup([jan])

    expect(options.value).toEqual([
      { key: 1, value: 'Jan Jansen', description: patientDescription(jan) },
    ])
  })

  it('adds the BSN to the label when two patients share a name', () => {
    const namesake: Patient = { ...jan, patientId: 2, bsn: '444555666' }
    const { options, text, selected } = usePatientLookup([jan, namesake])

    expect(options.value.map((o) => o.value)).toEqual([
      'Jan Jansen (BSN 111222333)',
      'Jan Jansen (BSN 444555666)',
    ])

    text.value = 'Jan Jansen (BSN 444555666)'
    expect(selected.value?.patientId).toBe(2)
  })

  it('keeps the plain name when the name is unique', () => {
    const patients = ref<Patient[]>([jan])
    const { options } = usePatientLookup(patients)

    patients.value.push({ ...jan, patientId: 2, patientFullName: 'Piet Pieters' })

    expect(options.value.map((o) => o.value)).toEqual(['Jan Jansen', 'Piet Pieters'])
  })
})
