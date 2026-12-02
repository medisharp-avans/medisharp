import api from '@/services/api'
import type { AppointmentOverviewItem, CancelAppointmentResult } from '@/types/appointmentOverview'

/**
 * API-aanroepen voor het afsprakenoverzicht (AFS-04a en AFS-04b).
 * Componenten roepen deze functies aan in plaats van zelf de API te gebruiken (CR 3.4).
 */

/** De afspraken die de ingelogde gebruiker mag zien, gesorteerd op starttijd. */
export async function getAppointments(): Promise<AppointmentOverviewItem[]> {
  const { data } = await api.get<AppointmentOverviewItem[]>('/api/appointments')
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
    `/api/appointments/${id}/cancel`,
    { confirmLateCancellation },
    { skipErrorRedirect: true },
  )
  return data
}
