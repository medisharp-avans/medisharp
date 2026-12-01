import { referralRequest } from './referralRequest'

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

/** Search text and patient details travel in the request and response bodies. */
export async function findReferralPatients(
  lastName: string,
  signal: AbortSignal,
  offset: number,
): Promise<ReferralPatient[]> {
  const failureMessage = 'De patiëntgegevens konden niet worden opgehaald.'
  const response = await referralRequest('/api/referrals/patient-lookup', {
    method: 'POST',
    headers: { 'Content-Type': 'application/json' },
    body: JSON.stringify({ lastName, offset }),
    signal,
  }).catch(() => {
    throw new Error(failureMessage)
  })
  if (response.status === 401 || response.status === 403) {
    throw new Error('Patiënten zoeken is alleen beschikbaar voor ingelogde huisartsen.')
  }
  if (!response.ok) throw new Error(failureMessage)

  const data: unknown = await response.json().catch(() => null)
  if (!Array.isArray(data) || !data.every(isReferralPatient)) {
    throw new Error(failureMessage)
  }
  return data
}

function isReferralPatient(data: unknown): data is ReferralPatient {
  return (
    !!data &&
    typeof data === 'object' &&
    'bsn' in data &&
    typeof data.bsn === 'string' &&
    'patientFirstName' in data &&
    typeof data.patientFirstName === 'string' &&
    'patientNamePrefix' in data &&
    (data.patientNamePrefix === null || typeof data.patientNamePrefix === 'string') &&
    'patientLastName' in data &&
    typeof data.patientLastName === 'string' &&
    'patientPostalCode' in data &&
    typeof data.patientPostalCode === 'string' &&
    'patientHouseNumber' in data &&
    typeof data.patientHouseNumber === 'string' &&
    'patientEmailAddress' in data &&
    typeof data.patientEmailAddress === 'string' &&
    'patientPhoneNumber' in data &&
    (data.patientPhoneNumber === null || typeof data.patientPhoneNumber === 'string')
  )
}
