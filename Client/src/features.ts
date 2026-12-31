import { reactive } from 'vue'

/**
 * Feature flags van de backend (`GET /api/features`), opgehaald voordat de app start.
 * Ontbreekt een flag, of mislukt het ophalen, dan staat de feature uit. Dat is de veilige kant.
 * Dit verbergt alleen; de backend blokkeert het endpoint zelf met `[RequiresFeature]`.
 */
export const features = reactive<Record<string, boolean>>({})

/** Namen van de flags; gelijk houden met `Feature` in `Server/Extensions/FeatureFlags.cs`. */
export const Feature = {
  Login: 'login',
  TwoFactor: 'twoFactor',
  PasswordReset: 'passwordReset',
  Profile: 'profile',
  Appointments: 'appointments',
  AppointmentAutoScheduling: 'appointmentAutoScheduling',
  AppointmentPlanning: 'appointmentPlanning',
  AppointmentCancel: 'appointmentCancel',
  AppointmentReschedule: 'appointmentReschedule',
  CalendarSync: 'calendarSync',
  Referrals: 'referrals',
  MedicalFile: 'medicalFile',
  Patients: 'patients',
  MedicalResults: 'medicalResults',
  MedicalResultsCreate: 'medicalResultsCreate',
  MedicalResultsEdit: 'medicalResultsEdit',
  MedicalResultsDelete: 'medicalResultsDelete',
  MedicalResultsDownload: 'medicalResultsDownload',
  AuditTrail: 'auditTrail',
  Claims: 'claims',
  ClaimsSubmit: 'claimsSubmit',
  UserManagement: 'userManagement',
  Prescriptions: 'prescriptions',
} as const

export type FeatureName = (typeof Feature)[keyof typeof Feature]

export function isFeatureEnabled(feature: string): boolean {
  return features[feature] === true
}

export async function loadFeatures(): Promise<void> {
  try {
    // Bewust fetch en niet de axios-instantie: die stuurt bij een fout door naar een foutpagina.
    const res = await fetch('/api/features')
    if (res.ok) Object.assign(features, await res.json())
  } catch {
    // Server onbereikbaar: alle features blijven uit.
  }
}
