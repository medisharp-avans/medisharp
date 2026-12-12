import api from '@/services/api'
import type {
  Appointment,
  AppointmentStatus,
  Patient,
  Specialist,
  TreatmentCode,
} from '@/types/appointment'
import type {
  AppointmentOverviewItem,
  AvailableSlot,
  CancelAppointmentResult,
  RescheduleAppointmentResult,
} from '@/types/appointmentOverview'

export const appointmentService = {
  async getPatients(): Promise<Patient[]> {
    const response = await api.get('planning/search/patients')
    return response.data
  },

  async getSpecialists(specialism: string): Promise<Specialist[]> {
    const response = await api.get('planning/search/specialists', {
      params: { specialism },
    })
    return response.data
  },

  async getTreatmentCodes(specialism?: string): Promise<TreatmentCode[]> {
    const response = await api.get('planning/treatmentcodes', {
      params: specialism ? { specialism } : {},
    })
    return response.data
  },

  async getAppointmentsToday(date: string): Promise<Appointment[]> {
    const response = await api.get('appointments/today', {
      params: { date },
    })
    return response.data
  },

  async createAppointment(data: {
    patientId: number
    specialism: number
    preferredSpecialistId: number | null
    reason: string
    questionnaire: string | null
    urgency: number
    treatmentCode: string
  }) {
    const response = await api.post('appointments/automatic', data, {
      skipErrorRedirect: true,
    })

    return response.data
  },

  async createManualAppointment(data: {
    patientId: number
    startTime: string
    reason: string
    questionnaire: string | null
    urgency: number
    treatmentCode: string
  }) {
    const response = await api.post('appointments/manual', data, {
      skipErrorRedirect: true,
    })

    return response.data
  },

  async updateAppointmentStatus(appointmentId: number, status: AppointmentStatus): Promise<string> {
    const response = await api.put(
      'appointments/status',
      { appointmentId, status },
      { skipErrorRedirect: true },
    )

    return response.data
  },
  /** De afspraken die de ingelogde gebruiker mag zien, gesorteerd op starttijd (AFS-04a). */
  async getAppointments(): Promise<AppointmentOverviewItem[]> {
    const { data } = await api.get<AppointmentOverviewItem[]>('appointments')
    return data
  },

  /**
   * Annuleert een afspraak (AFS-04a). Een patiënt die binnen 24 uur annuleert, moet eerst bevestigen
   * dat de kosten voor eigen rekening zijn; zonder bevestiging antwoordt de API met een 409.
   * Fouten worden niet doorgestuurd naar een foutpagina, zodat de view een melding kan tonen.
   */
  async cancelAppointment(
    id: number,
    confirmLateCancellation: boolean,
  ): Promise<CancelAppointmentResult> {
    const { data } = await api.post<CancelAppointmentResult>(
      `appointments/${id}/cancel`,
      { confirmLateCancellation },
      { skipErrorRedirect: true },
    )
    return data
  },

  /**
   * De vrije tijdsloten van dezelfde specialist voor het verzetten van een afspraak (AFS-04b),
   * van morgen tot drie weken vooruit (dezelfde termijn als het plannen).
   */
  async getAvailableSlots(id: number): Promise<AvailableSlot[]> {
    const { data } = await api.get<AvailableSlot[]>(`appointments/${id}/available-slots`, {
      skipErrorRedirect: true,
    })
    return data
  },

  /**
   * Verzet een afspraak naar een nieuw tijdslot (AFS-04b). Is het tijdslot net door iemand anders geboekt,
   * dan antwoordt de API met een 409 en blijft de oude afspraak staan (AC-AFS-04b_2).
   */
  async rescheduleAppointment(id: number, startTime: string): Promise<RescheduleAppointmentResult> {
    const { data } = await api.post<RescheduleAppointmentResult>(
      `appointments/${id}/reschedule`,
      { startTime },
      { skipErrorRedirect: true },
    )
    return data
  },
}
