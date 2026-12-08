import api from '@/services/api'
import type {
  AppointmentOverviewItem,
  AvailableSlot,
  CancelAppointmentResult,
  RescheduleAppointmentResult,
} from '@/types/appointmentOverview'

/**
 * API-aanroepen voor het afsprakenoverzicht (AFS-04a en AFS-04b).
 * Componenten roepen deze functies aan in plaats van zelf de API te gebruiken (CR 3.4).
 */

/** De afspraken die de ingelogde gebruiker mag zien, gesorteerd op starttijd. */
export async function getAppointments(): Promise<AppointmentOverviewItem[]> {
  const { data } = await api.get<AppointmentOverviewItem[]>('appointments')
  return data
}

/**
 * Annuleert een afspraak. Een patiënt die binnen 24 uur annuleert, moet eerst bevestigen
 * dat de kosten voor eigen rekening zijn; zonder bevestiging antwoordt de API met een 409.
 * Fouten worden niet doorgestuurd naar een foutpagina, zodat de view een melding kan tonen.
 */
export async function cancelAppointment(
  id: number,
  confirmLateCancellation: boolean,
): Promise<CancelAppointmentResult> {
  const { data } = await api.post<CancelAppointmentResult>(
    `appointments/${id}/cancel`,
    { confirmLateCancellation },
    { skipErrorRedirect: true },
  )
  return data
}

/**
 * De vrije tijdsloten van dezelfde specialist voor het verzetten van een afspraak (AFS-04b),
 * van morgen tot drie weken vooruit (dezelfde termijn als het plannen).
 */
export async function getAvailableSlots(id: number): Promise<AvailableSlot[]> {
  const { data } = await api.get<AvailableSlot[]>(`appointments/${id}/available-slots`, {
    skipErrorRedirect: true,
  })
  return data
}

/**
 * Verzet een afspraak naar een nieuw tijdslot. Is het tijdslot net door iemand anders geboekt,
 * dan antwoordt de API met een 409 en blijft de oude afspraak staan (AC-AFS-04b_2).
 */
export async function rescheduleAppointment(
  id: number,
  startTime: string,
): Promise<RescheduleAppointmentResult> {
  const { data } = await api.post<RescheduleAppointmentResult>(
    `appointments/${id}/reschedule`,
    { startTime },
    { skipErrorRedirect: true },
  )
  return data
}
