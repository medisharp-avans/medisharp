import api from '@/services/api'
import type {
  Appointment,
  AppointmentStatus,
  Patient,
  Specialist,
  TreatmentCode,
} from '@/types/appointment'
import type { OverdueReferralAppointment, Patient, TreatmentCode } from '@/types/appointment'
import type { PagedResult } from '@/types/pagination'
import type {
  AppointmentOverviewItem,
  AvailableSlot,
  CancelAppointmentResult,
  RescheduleAppointmentResult,
} from '@/types/appointmentOverview'

/** Antwoord van de API na het aanmaken van een afspraak (AppointmentResponseDTO). */
export interface CreatedAppointment {
  id: number
  patientId: number
  specialistId: number
  referralId: number | null
  startTime: string
  endTime: string
  status: string | number
}

export const appointmentService = {
  async getOverdueReferralAppointments(
    page: number,
  ): Promise<PagedResult<OverdueReferralAppointment>> {
    const response = await api.get<PagedResult<OverdueReferralAppointment>>(
      'appointments/overdue-referrals',
      {
        params: { page },
        requiresAuth: true,
        skipErrorRedirect: true,
      },
    )
    return response.data
  },

  async getPatients(): Promise<Patient[]> {
    const response = await api.get('planning/search/patients')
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
  }): Promise<CreatedAppointment> {
    const response = await api.post<CreatedAppointment>('appointments/automatic', data, {
      skipErrorRedirect: true,
    })

    return response.data
  },

  /**
   * Controleert vóór het opslaan of de ingelogde specialist op dit tijdstip een afspraak kan hebben
   * voor deze behandeling (werkdag, 09:00–17:00, binnen de termijn en niet bezet).
   */
  async checkManualAppointmentTime(
    startTime: string,
    treatmentCode: string,
  ): Promise<{ available: boolean; message: string | null }> {
    const { data } = await api.get<{ available: boolean; message: string | null }>(
      'appointments/manual/check',
      { params: { startTime, treatmentCode }, skipErrorRedirect: true },
    )
    return data
  },

  async createManualAppointment(data: {
    patientId: number
    startTime: string
    treatmentCode: string
  }): Promise<CreatedAppointment> {
    const response = await api.post<CreatedAppointment>('appointments/manual', data, {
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
