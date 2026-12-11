import api from './api'
import type { TreatmentCodeDTO } from '@/types/referrals'

/** Haalt de beschikbare specialismen uit de behandelcatalogus op. */
export async function getSpecialisms(signal?: AbortSignal): Promise<string[]> {
  return (
    await api.get<string[]>('/treatments/specialties', {
      signal,
      skipErrorRedirect: true,
      requiresAuth: true,
    })
  ).data
}

/** Haalt behandelingen op voor precies het gekozen specialisme. */
export async function getTreatments(
  specialism: string,
  signal?: AbortSignal,
): Promise<TreatmentCodeDTO[]> {
  return (
    await api.get<TreatmentCodeDTO[]>('/treatments', {
      params: { specialism },
      signal,
      skipErrorRedirect: true,
      requiresAuth: true,
    })
  ).data
}
