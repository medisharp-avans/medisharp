import api from '@/services/api'
import type {
  Patient,
  Specialist,
  TreatmentCode,
  SpecialistScheduleInterval,
} from '@/types/appointment'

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

  async getSpecialistSchedule(
    specialistId: number,
    startDate: string,
    endDate: string,
    signal?: AbortSignal,
  ): Promise<SpecialistScheduleInterval[]> {
    const response = await api.get<SpecialistScheduleInterval[]>(
      `planning/schedule/specialist/${specialistId}`,
      {
        params: { startDate, endDate },
        signal,
      },
    )
    return response.data
  },
}
