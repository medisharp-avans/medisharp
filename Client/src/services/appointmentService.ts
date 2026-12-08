import api from '@/services/api'
import type { Patient, Specialist, TreatmentCode } from '@/types/appointment'
import type { AppointmentOverviewItem, CancelAppointmentResult } from '@/types/appointmentOverview'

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
}
