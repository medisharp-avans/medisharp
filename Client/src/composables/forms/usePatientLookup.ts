import { computed, toValue, type MaybeRefOrGetter } from 'vue'
import type { Patient } from '@/types/appointment'
import { useLookup } from './useLookup'

/**
 * The searchable details of a patient: everything stored about them besides the name.
 * Shown under the name in the suggestion list, so typing a BSN, email address, phone number,
 * postal code, street or city also finds the patient (feedback AFS-03).
 */
export function patientDescription(patient: Patient): string | undefined {
  const street =
    patient.address?.trim() || (patient.houseNumber ? `nr. ${patient.houseNumber}` : '')
  const location = [patient.postalCode, patient.city].filter(Boolean).join(' ')

  const parts = [
    patient.bsn ? `BSN ${patient.bsn}` : '',
    patient.email ?? '',
    patient.phoneNumber ?? '',
    [street, location].filter(Boolean).join(', '),
  ].filter(Boolean)

  return parts.length ? parts.join(' · ') : undefined
}

/**
 * A `useLookup` for patients that can be searched on name and all other patient details.
 * When two patients share a name, the BSN is added to the label so the right patient is selected.
 */
export function usePatientLookup(patients: MaybeRefOrGetter<Patient[] | null | undefined>) {
  const duplicateNames = computed(() => {
    const counts = new Map<string, number>()
    for (const p of toValue(patients) ?? []) {
      if (p.patientFullName) counts.set(p.patientFullName, (counts.get(p.patientFullName) ?? 0) + 1)
    }
    return new Set([...counts].filter(([, count]) => count > 1).map(([name]) => name))
  })

  const label = (p: Patient) =>
    p.patientFullName && p.bsn && duplicateNames.value.has(p.patientFullName)
      ? `${p.patientFullName} (BSN ${p.bsn})`
      : p.patientFullName

  return useLookup(patients, (p) => p.patientId, label, patientDescription)
}
