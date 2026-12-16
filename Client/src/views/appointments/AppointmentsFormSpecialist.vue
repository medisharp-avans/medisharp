<script setup lang="ts">
import TextAreaField from '@/components/forms/TextAreaField.vue'
import FormMessage from '@/components/forms/FormMessage.vue'
import StepForm from '@/components/forms/StepForm.vue'
import SummaryList from '@/components/forms/SummaryList.vue'
import SelectField from '@/components/forms/SelectField.vue'
import DateTimeField from '@/components/forms/DateTimeField.vue'
import SearchDropdown from '@/components/elements/SearchDropdown.vue'
import ContentCard from '@/components/Layout/ContentCard.vue'
import AppointmentCreated from '@/components/appointments/AppointmentCreated.vue'
import { computed, ref, watch } from 'vue'
import api from '@/services/api'
import { appointmentService } from '@/services/appointmentService'
import { useFormMessage } from '@/composables/forms/useFormMessage'
import { enumToOptions } from '@/utils/enumToOptions'
import { getApiErrorMessage, getApiErrorStatus } from '@/utils/apiError'
import { ReferralUrgency, type Patient, type TreatmentCode } from '@/types/appointment'

const steps = [
  { id: 'patient', title: 'Patiënt', description: 'Voor wie is de afspraak?' },
  { id: 'care', title: 'Behandeling', description: 'Kies de behandelcode.' },
  { id: 'details', title: 'Details', description: 'Geef de afspraakgegevens op.' },
  { id: 'review', title: 'Controleren', description: 'Controleer de gegevens en maak de afspraak aan.' },
]

const step = ref(0)

const emptyForm = () => ({
  startTime: '',
  reason: '',
  questionnaire: '',
  urgency: ReferralUrgency.Regulier,
})

const form = ref(emptyForm())
const selectedPatient = ref<Patient | null>(null)
const selectedTreatmentCode = ref<TreatmentCode | null>(null)
const loading = ref(false)

const created = ref<{
  patient: string
  startTime: string
  endTime: string
  treatment: string
} | null>(null)

const { message, clear: clearMessage, error: showError } = useFormMessage()

const PLANNING_WINDOW_DAYS = 21
const today = new Date()
today.setHours(0, 0, 0, 0)
const firstPlanDay = new Date(today.getFullYear(), today.getMonth(), today.getDate() + 1)
const lastPlanDay = new Date(
  today.getFullYear(),
  today.getMonth(),
  today.getDate() + PLANNING_WINDOW_DAYS,
)

const latestStartTime = computed(() => {
  const minutes = (selectedTreatmentCode.value?.durationInQuarters ?? 1) * 15
  const latest = 17 * 60 - minutes
  return { hours: Math.floor(latest / 60), minutes: latest % 60 }
})

const startTimeHint = computed(() => {
  const { hours, minutes } = latestStartTime.value
  const latest = `${String(hours).padStart(2, '0')}:${String(minutes).padStart(2, '0')}`
  return `Op een werkdag, vanaf morgen tot drie weken vooruit. Starttijd tussen 09:00 en ${latest}, zodat de behandeling om 17:00 klaar is.`
})

const errors = ref<Partial<Record<'patientId' | 'treatmentCode' | 'startTime' | 'reason', string>>>(
  {},
)

const urgencyOptions = enumToOptions(ReferralUrgency)

// Zoekfuncties via Axios (met AbortSignal + jouw interceptor-opties)
async function searchPatients(q: string, signal?: AbortSignal): Promise<Patient[]> {
  const { data } = await api.get<Patient[]>('/planning/search/patients', {
    params: { q },
    signal,
    requiresAuth: true,
    skipErrorRedirect: true,
  })
  return data
}

async function searchTreatmentCodes(q: string, signal?: AbortSignal): Promise<TreatmentCode[]> {
  const { data } = await api.get<TreatmentCode[]>('/planning/treatmentcodes', {
    params: { q },
    signal,
    requiresAuth: true,
    skipErrorRedirect: true,
  })
  return data
}

const getPatientLabel = (p: Patient) => p.patientFullName 
const getPatientSublabel = (p: Patient) => p.email ?? p.bsn
const getCodeLabel = (c: TreatmentCode) => c.code
const getCodeSublabel = (c: TreatmentCode) => c.description

const summaryItems = computed(() => [
  {
    testid: 'patient',
    label: 'Patiënt',
    value: selectedPatient.value ? getPatientLabel(selectedPatient.value) : '',
    step: 0,
  },
  {
    testid: 'treatment-code',
    label: 'Behandelcode',
    value: selectedTreatmentCode.value
      ? `${selectedTreatmentCode.value.code} – ${selectedTreatmentCode.value.description}`
      : '',
    step: 1,
  },
  {
    testid: 'start-time',
    label: 'Starttijd',
    value: form.value.startTime ? new Date(form.value.startTime).toLocaleString('nl-NL') : '',
    step: 2,
  },
  {
    testid: 'reason',
    label: 'Reden',
    value: form.value.reason,
    step: 2,
  },
  {
    testid: 'questionnaire',
    label: 'Vragenlijst',
    value: form.value.questionnaire || 'Geen',
    step: 2,
  },
  {
    testid: 'urgency',
    label: 'Urgentie',
    value: ReferralUrgency[form.value.urgency],
    step: 2,
  },
])

watch(selectedPatient, () => delete errors.value.patientId)
watch(selectedTreatmentCode, () => {
  delete errors.value.treatmentCode
  delete errors.value.startTime
})
watch(
  () => form.value.startTime,
  () => delete errors.value.startTime,
)
watch(
  () => form.value.reason,
  () => delete errors.value.reason,
)

async function validateStep(stepId: string): Promise<boolean> {
  clearMessage()
  const found: typeof errors.value = {}

  if (stepId === 'patient') {
    if (!selectedPatient.value) {
      found.patientId =
        'Kies een patiënt uit de zoekresultaten. Zonder gekozen patiënt kun je niet verder.'
    }
  }

  if (stepId === 'care') {
    if (!selectedTreatmentCode.value) {
      found.treatmentCode = 'Kies een behandelcode uit de zoekresultaten.'
    }
  }

  if (stepId === 'details') {
    if (!form.value.reason.trim()) {
      found.reason = 'Vul de reden voor de afspraak in.'
    }

    if (!form.value.startTime) {
      found.startTime = 'Vul de datum en starttijd van de afspraak in.'
    } else if (getStartTimeProblem(form.value.startTime)) {
      found.startTime = getStartTimeProblem(form.value.startTime)!
    } else if (selectedTreatmentCode.value) {
      const problem = await checkStartTime(
        form.value.startTime,
        selectedTreatmentCode.value.code,
      )
      if (problem) found.startTime = problem
    }
  }

  errors.value = found
  return Object.keys(found).length === 0
}

function getStartTimeProblem(startTime: string): string | null {
  const selected = new Date(startTime)
  if (Number.isNaN(selected.getTime())) return 'Vul een geldige datum en tijd in.'

  if (selected < firstPlanDay) {
    return 'Een afspraak kan pas vanaf morgen worden ingepland. Kies een latere datum.'
  }
  if (selected >= new Date(lastPlanDay.getTime() + 24 * 60 * 60 * 1000)) {
    return 'Een afspraak kan maximaal drie weken vooruit worden ingepland. Kies een eerdere datum.'
  }
  if (selected.getDay() === 0 || selected.getDay() === 6) {
    return 'Afspraken kunnen alleen op werkdagen worden ingepland.'
  }
  const startMinutes = selected.getHours() * 60 + selected.getMinutes()
  const { hours, minutes } = latestStartTime.value
  if (startMinutes < 9 * 60 || startMinutes > hours * 60 + minutes) {
    return startTimeHint.value
  }
  if (selected.getMinutes() % 15 !== 0) {
    return 'Kies een starttijd in stappen van 15 minuten.'
  }

  return null
}

async function checkStartTime(startTime: string, code: string): Promise<string | null> {
  try {
    const result = await appointmentService.checkManualAppointmentTime(startTime, code)
    return result.available
      ? null
      : (result.message ?? 'Op dit tijdstip kan geen afspraak worden ingepland.')
  } catch (error) {
    return (
      getApiErrorMessage(error) ??
      'De starttijd kon niet worden gecontroleerd. Probeer het opnieuw.'
    )
  }
}

async function submit() {
  clearMessage()

  const patient = selectedPatient.value
  const treatmentCode = selectedTreatmentCode.value

  if (!patient || !treatmentCode) {
    errors.value = {
      ...(!patient ? { patientId: 'Kies een patiënt uit de zoekresultaten.' } : {}),
      ...(!treatmentCode ? { treatmentCode: 'Kies een behandelcode uit de zoekresultaten.' } : {}),
    }
    step.value = !patient ? 0 : 1
    showError('Kies eerst een patiënt en behandelcode.')
    return
  }

  loading.value = true

  try {
    // Hier zijn `patient` en `treatmentCode` gegarandeerd geen null voor TypeScript
    const appointment = await appointmentService.createManualAppointment({
      patientId: patient.patientId,
      startTime: form.value.startTime,
      reason: form.value.reason,
      questionnaire: form.value.questionnaire || null,
      urgency: form.value.urgency,
      treatmentCode: treatmentCode.code,
    })

    created.value = {
      patient: getPatientLabel(patient),
      startTime: appointment.startTime,
      endTime: appointment.endTime,
      treatment: `${treatmentCode.code} – ${treatmentCode.description}`,
    }
  } catch (error) {
    showSubmitError(error)
  } finally {
    loading.value = false
  }
}

function showSubmitError(error: unknown) {
  const text =
    getApiErrorMessage(error) ?? 'De afspraak kon niet worden opgeslagen. Probeer het opnieuw.'
  const status = getApiErrorStatus(error)

  let field: keyof typeof errors.value | undefined
  if (/patiënt/i.test(text)) field = 'patientId'
  else if (/zorgcode|behandelcode/i.test(text)) field = 'treatmentCode'
  else if (status === 409 || /tijdstip|tijdslot|starttijd/i.test(text)) field = 'startTime'

  if (!field) {
    showError(text)
    return
  }

  errors.value = { [field]: text }
  showError('De afspraak is niet opgeslagen. Pas het gemarkeerde veld aan en probeer het opnieuw.')
  step.value = { patientId: 0, treatmentCode: 1, startTime: 2, reason: 2 }[field]
}

function planAnother() {
  form.value = emptyForm()
  selectedPatient.value = null
  selectedTreatmentCode.value = null
  step.value = 0
  clearMessage()
  errors.value = {}
  created.value = null
}
</script>

<template>
  <ContentCard max-width="4xl">
    <template #title>Handmatige afspraak aanmaken</template>
    <template #description>Velden zonder "optioneel" zijn verplicht.</template>

    <AppointmentCreated
      v-if="created"
      :patient="created.patient"
      :start-time="created.startTime"
      :end-time="created.endTime"
      :details="[{ label: 'Behandelcode', value: created.treatment }]"
      @plan-another="planAnother"
    />

    <template v-else>
      <FormMessage :message="message" class="mb-6" />

      <StepForm
        v-model="step"
        :steps="steps"
        :loading="loading"
        submit-label="Afspraak aanmaken"
        :validate="validateStep"
        @submit="submit"
      >
        <template #step-patient>
          <div class="space-y-1">
            <label for="patientId" class="block text-sm font-medium">
              Patiënt <span class="text-red-600">*</span>
            </label>
            <SearchDropdown
              id="patientId"
              v-model="selectedPatient"
              :search-fn="searchPatients"
              :get-label="getPatientLabel"
              :get-sublabel="getPatientSublabel"
              :get-key="(p) => p.patientId"
              placeholder="Zoek op naam, BSN, e-mail..."
              data-testid="patient-id"
            />
            <p class="text-xs text-gray-500">
              Zoek op naam, BSN, e-mailadres, telefoonnummer, adres, postcode of woonplaats en kies een patiënt uit de lijst.
            </p>
            <p v-if="errors.patientId" class="text-sm text-red-600">
              {{ errors.patientId }}
            </p>
          </div>
        </template>

        <template #step-care>
          <div class="space-y-1">
            <label for="treatmentCode" class="block text-sm font-medium">
              Behandelcode <span class="text-red-600">*</span>
            </label>
            <SearchDropdown
              id="treatmentCode"
              v-model="selectedTreatmentCode"
              :search-fn="searchTreatmentCodes"
              :get-label="getCodeLabel"
              :get-sublabel="getCodeSublabel"
              :get-key="(c) => c.code"
              placeholder="Zoek op code of omschrijving..."
              data-testid="treatment-code"
            />
            <p v-if="errors.treatmentCode" class="text-sm text-red-600">
              {{ errors.treatmentCode }}
            </p>
          </div>
        </template>

        <template #step-details>
          <DateTimeField
            id="startTime"
            v-model="form.startTime"
            label="Startdatum en -tijd"
            :hint="startTimeHint"
            :error="errors.startTime"
            :min-date="firstPlanDay"
            :max-date="lastPlanDay"
            :min-time="{ hours: 9, minutes: 0 }"
            :max-time="latestStartTime"
            weekdays-only
            data-testid="start-time"
            required
          />

          <TextAreaField
            id="reason"
            v-model="form.reason"
            label="Reden"
            :maxlength="500"
            :error="errors.reason"
            data-testid="reason"
            required
          />

          <TextAreaField
            id="questionnaire"
            v-model="form.questionnaire"
            label="Vragenlijst"
            data-testid="questionnaire"
            optional
          />

          <SelectField
            id="urgency"
            v-model="form.urgency"
            label="Urgentie"
            :options="urgencyOptions"
            data-testid="urgency"
            required
          />
        </template>

        <template #step-review>
          <SummaryList :items="summaryItems" @edit="step = $event" />
        </template>
      </StepForm>
    </template>
  </ContentCard>
</template>