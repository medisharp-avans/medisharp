import { isAxiosError } from 'axios'
import type { UserRole } from '@/types/authentication'
import type { AppointmentOverviewItem, AppointmentStatus } from '@/types/appointmentOverview'

/** Leesbare tekst per afspraakstatus. */
export const APPOINTMENT_STATUS_LABELS: Record<AppointmentStatus, string> = {
  Ingepland: 'Gepland',
  Geannuleerd: 'Geannuleerd',
  Voltooid: 'Afgerond',
  TeLaatGeannuleerd: 'Te laat geannuleerd',
}

/** Kleuren van het statuslabel; alle combinaties halen het WCAG AA-contrast. */
const STATUS_BADGE_CLASSES: Record<AppointmentStatus, string> = {
  Ingepland: 'bg-blue-100 text-blue-900 border-blue-300',
  Geannuleerd: 'bg-gray-200 text-gray-900 border-gray-400',
  Voltooid: 'bg-green-100 text-green-900 border-green-300',
  TeLaatGeannuleerd: 'bg-red-100 text-red-900 border-red-300',
}

export function statusLabel(status: AppointmentStatus): string {
  return APPOINTMENT_STATUS_LABELS[status] ?? status
}

export function statusBadgeClass(status: AppointmentStatus): string {
  return STATUS_BADGE_CLASSES[status] ?? 'bg-gray-200 text-gray-900'
}

/**
 * Zet een tijd zonder tijdzone (Nederlandse tijd) om naar een Date.
 * `new Date('2027-01-12T10:00:00')` leest de tekst als lokale tijd van de browser.
 */
function toDate(value: string): Date {
  return new Date(value)
}

/** Bijvoorbeeld "di 12 jan. 2027". */
export function formatAppointmentDate(value: string): string {
  return toDate(value).toLocaleDateString('nl-NL', {
    weekday: 'short',
    day: 'numeric',
    month: 'short',
    year: 'numeric',
  })
}

/** Bijvoorbeeld "10:00 – 11:00". */
export function formatAppointmentTime(start: string, end: string): string {
  const options: Intl.DateTimeFormatOptions = { hour: '2-digit', minute: '2-digit' }
  return `${toDate(start).toLocaleTimeString('nl-NL', options)} – ${toDate(end).toLocaleTimeString('nl-NL', options)}`
}

/**
 * Wie de "andere partij" van de afspraak is: een patiënt ziet de specialist, een specialist de patiënt.
 * Een ziekenhuismedewerker ziet beide.
 */
export function counterpartColumns(role: UserRole | undefined): ('patient' | 'specialist')[] {
  if (role === 'Patient') return ['specialist']
  if (role === 'Specialist') return ['patient']
  return ['patient', 'specialist']
}

/** Tekst voor schermlezers, zodat elke knop zegt over welke afspraak het gaat (WCAG 2.4.6). */
export function appointmentDescription(item: AppointmentOverviewItem): string {
  return `${formatAppointmentDate(item.startTime)} ${formatAppointmentTime(item.startTime, item.endTime)} bij ${item.specialistName}`
}

/** Tekst van een tijdslot in de keuzelijst, bijvoorbeeld "di 19 jan 2027, 11:00 – 12:00". */
export function slotLabel(slot: { startTime: string; endTime: string }): string {
  return `${formatAppointmentDate(slot.startTime)}, ${formatAppointmentTime(slot.startTime, slot.endTime)}`
}

/** True wanneer de API zegt dat een late annulering eerst bevestigd moet worden (409 met requiresConfirmation). */
export function isLateCancellationConfirmationRequired(err: unknown): boolean {
  if (!isAxiosError(err) || err.response?.status !== 409) return false
  const body = err.response.data
  return typeof body === 'object' && body !== null && 'requiresConfirmation' in body
    ? (body as { requiresConfirmation?: unknown }).requiresConfirmation === true
    : false
}
