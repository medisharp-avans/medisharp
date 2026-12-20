import { isAxiosError } from 'axios'
import api from './api'
import type {
  OpenReferral,
  ReferralDraft,
  ReferralOptions,
  ReferralPatientSearch,
  ReferralSaveResult,
  SpecialistOption,
} from '@/types/referrals'

const requestOptions = { skipErrorRedirect: true, requiresAuth: true }

function statusOf(error: unknown) {
  if (!isAxiosError(error)) return undefined
  return error.code === 'ERR_AUTH_REQUIRED' ? 401 : error.response?.status
}

/** Verstuurt persoonsgegevens in de body en geeft alleen bekende foutmeldingen terug. */
export async function createReferral(
  draft: ReferralDraft,
  attachments: File[] = [],
): Promise<ReferralSaveResult> {
  const fail = (message: string, fields: string[] = []): ReferralSaveResult => ({
    saved: false,
    message,
    fields,
  })

  try {
    let status: number
    let referralStatus: string | undefined
    if (attachments.length) {
      const form = new FormData()
      form.append('referral', JSON.stringify(draft))
      attachments.forEach((file) => form.append('attachments', file))
      const response = await api.post('/referrals/with-attachments', form, {
        ...requestOptions,
        headers: { 'Content-Type': false },
      })
      status = response.status
      referralStatus = response.data?.status
    } else {
      const response = await api.post('/referrals', draft, requestOptions)
      status = response.status
      referralStatus = response.data?.status
    }
    // The server plans the appointment itself; without a free slot the referral stays open.
    return status === 201
      ? { saved: true, planned: referralStatus === 'Ingepland' }
      : fail('Opslaan is niet gelukt. Je invoer blijft in het formulier staan.')
  } catch (error) {
    switch (statusOf(error)) {
      case 400: {
        const errors = isAxiosError<{ errors?: Record<string, string[]> }>(error)
          ? error.response?.data?.errors
          : undefined
        return fail('Controleer de ingevulde gegevens.', Object.keys(errors ?? {}))
      }
      case 401:
        return fail('Je sessie is verlopen. Log opnieuw in.')
      case 403:
        return fail('Alleen huisartsen met een huisartsprofiel mogen verwijzingen aanmaken.')
      case 404:
        return fail('Verwijzingen aanmaken is in deze omgeving niet beschikbaar.')
      case 409:
        return fail(
          'Dit BSN hoort al bij een patiënt met andere gegevens. Zoek de patiënt op naam en controleer de gegevens.',
          ['bsn'],
        )
      case 413:
        return fail('De bestanden zijn samen te groot.', ['attachments'])
      case undefined:
        return fail(
          'Er kon geen bevestiging worden ontvangen. Controleer of de verwijzing is opgeslagen voordat je opnieuw verstuurt.',
        )
      default:
        return fail('Opslaan is niet gelukt. Je invoer blijft in het formulier staan.')
    }
  }
}

/** Haalt een pagina op van de open verwijzingen die de ingelogde rol mag zien. */
export async function getOpenReferrals(page: number): Promise<OpenReferral[]> {
  try {
    return (
      await api.get<OpenReferral[]>('/referrals/open', {
        ...requestOptions,
        params: { page },
      })
    ).data
  } catch (error) {
    if (statusOf(error) === 401 || statusOf(error) === 403) {
      throw new Error('Je hebt geen toegang tot de open verwijzingen.')
    }
    throw new Error('De open verwijzingen konden niet worden opgehaald.')
  }
}

/** Houdt de zoekterm buiten de URL. */
export async function findReferralPatients(
  query: string,
  signal: AbortSignal,
): Promise<ReferralPatientSearch> {
  try {
    return (
      await api.post<ReferralPatientSearch>(
        '/referrals/patient-lookup',
        { query },
        { ...requestOptions, signal },
      )
    ).data
  } catch (error) {
    if (statusOf(error) === 401 || statusOf(error) === 403) {
      throw new Error('Patiënten zoeken is alleen beschikbaar voor ingelogde huisartsen.')
    }
    throw new Error('De patiëntgegevens konden niet worden opgehaald.')
  }
}

/** Haalt de referentielijsten voor medicatie en allergieën uit de database. */
export async function getReferralOptions(signal: AbortSignal): Promise<ReferralOptions> {
  return (await api.get<ReferralOptions>('/referrals/options', { ...requestOptions, signal })).data
}

export async function getReferralSpecialists(
  specialism: string,
  signal: AbortSignal,
): Promise<SpecialistOption[]> {
  return (
    await api.get<SpecialistOption[]>('/referrals/specialists', {
      ...requestOptions,
      params: { specialism },
      signal,
    })
  ).data
}
