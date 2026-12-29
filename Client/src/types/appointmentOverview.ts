/** Spiegelt Server.Models.Enums.AppointmentStatus; de API stuurt de naam als tekst. */
export type AppointmentStatus = 'Ingepland' | 'Geannuleerd' | 'Voltooid' | 'TeLaatGeannuleerd'

/** Eén regel van GET /api/appointments (AppointmentOverviewItemDTO). */
export interface AppointmentOverviewItem {
  id: number
  /** ISO zonder tijdzone (Nederlandse tijd), bijvoorbeeld 2027-01-12T10:00:00 */
  startTime: string
  endTime: string
  status: AppointmentStatus
  patientName: string
  specialistName: string
  specialism: string
  /** Adres van het ziekenhuis, hetzelfde als in de afspraakmails. */
  location: string
  /** De ingelogde gebruiker mag deze afspraak nu annuleren. */
  canCancel: boolean
  /** De ingelogde gebruiker mag deze afspraak naar een ander tijdslot verzetten (AFS-04b). */
  canReschedule: boolean
  /** Annuleren kost de patiënt nu geld: de afspraak begint binnen 24 uur (AC-AFS-04a_5). */
  cancellationIsLate: boolean
}

/** Antwoord van POST /api/appointments/{id}/cancel. */
export interface CancelAppointmentResult {
  id: number
  status: AppointmentStatus
  /** Te laat geannuleerd door de patiënt: de kosten komen bij de patiënt (DEC-04). */
  costsForPatient: boolean
}

/** Een vrij tijdslot om een afspraak naartoe te verzetten (GET /api/appointments/{id}/available-slots). */
export interface AvailableSlot {
  /** ISO zonder tijdzone (Nederlandse tijd) */
  startTime: string
  endTime: string
}

/** Antwoord van POST /api/appointments/{id}/reschedule: de nieuwe tijden van de afspraak. */
export interface RescheduleAppointmentResult {
  id: number
  startTime: string
  endTime: string
}
