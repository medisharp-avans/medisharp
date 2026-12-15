<script setup lang="ts">
import DatalistField from '@/components/forms/DataListField.vue'
import TextAreaField from '@/components/forms/TextAreaField.vue'
import FormMessage from '@/components/forms/FormMessage.vue'
import StepForm from '@/components/forms/StepForm.vue'
import SummaryList from '@/components/forms/SummaryList.vue'
import SelectField from '@/components/forms/SelectField.vue'
import { computed, onMounted, ref } from 'vue'
import { appointmentService } from '@/services/appointmentService'
import { useLookup } from '@/composables/forms/useLookup'
import { usePatientLookup } from '@/composables/forms/usePatientLookup'
import { useFormMessage } from '@/composables/forms/useFormMessage'
import { enumToOptions } from '@/utils/enumToOptions'
import { ReferralUrgency, type Patient, type TreatmentCode } from '@/types/appointment'
import ContentCard from '@/components/Layout/ContentCard.vue'
import AppointmentCreated from '@/components/appointments/AppointmentCreated.vue'

const steps = [
  {
    id: 'patient',
    title: 'Patiënt',
    description: 'Voor wie is de afspraak?',
  },
  {
    id: 'care',
    title: 'Behandeling',
    description: 'Kies de behandelcode.',
  },
  {
    id: 'details',
    title: 'Details',
    description: 'Geef de afspraakgegevens op.',
  },
  {
    id: 'review',
    title: 'Controleren',
    description: 'Controleer de gegevens en maak de afspraak aan.',
  },
]

const step = ref(0)

const emptyForm = () => ({
  startTime: '',
  reason: '',
  questionnaire: '',
  urgency: ReferralUrgency.Regulier,
})

const form = ref(emptyForm())
const patients = ref<Patient[]>([])
const treatmentCodes = ref<TreatmentCode[]>([])
const loading = ref(false)

/** De zojuist aangemaakte afspraak; zolang die er is, staat het bevestigingsscherm in beeld. */
const created = ref<{
  patient: string
  startTime: string
  endTime: string
  treatment: string
} | null>(null)

const { message, clear: clearMessage, error: showError, fail } = useFormMessage()

const urgencyOptions = enumToOptions(ReferralUrgency)

onMounted(async () => {
  try {
    const [patientData, treatmentCodeData] = await Promise.all([
      appointmentService.getPatients(),
      appointmentService.getTreatmentCodes(),
    ])

    patients.value = patientData
    treatmentCodes.value = treatmentCodeData
  } catch (error) {
    fail(getErrorMessage(error), 'Er is iets misgegaan bij het ophalen van de gegevens.')
  }
})

// Zoekvelden
const { text: patientText, options: patientOptions, selected: patient } = usePatientLookup(patients)

const {
  text: codeText,
  options: codeOptions,
  selected: treatmentCode,
} = useLookup(
  treatmentCodes,
  (c) => c.code,
  (c) => c.code,
  (c) => c.description,
)

// Overzicht voor de laatste stap
const summaryItems = computed(() => [
  {
    testid: 'patient',
    label: 'Patiënt',
    value: patientText.value,
    step: 0,
  },
  {
    testid: 'treatment-code',
    label: 'Behandelcode',
    value: treatmentCode.value
      ? `${treatmentCode.value.code} – ${treatmentCode.value.description}`
      : codeText.value,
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

async function submit() {
  clearMessage()

  if (!patient.value || patient.value.patientId === null || !treatmentCode.value) {
    showError('Kies een patiënt en behandelcode uit de lijst.')
    return
  }

  if (!form.value.startTime) {
    showError('Vul een starttijd in.')
    return
  }

  loading.value = true

  try {
    const appointment = await appointmentService.createManualAppointment({
      patientId: patient.value.patientId,
      startTime: form.value.startTime,
      reason: form.value.reason,
      questionnaire: form.value.questionnaire || null,
      urgency: form.value.urgency,
      treatmentCode: treatmentCode.value.code,
    })

    created.value = {
      patient: patientText.value,
      startTime: appointment.startTime,
      endTime: appointment.endTime,
      treatment: `${treatmentCode.value.code} – ${treatmentCode.value.description}`,
    }
  } catch (error) {
    fail(getErrorMessage(error), 'Er is iets misgegaan bij het opslaan van de afspraak.')
  } finally {
    loading.value = false
  }
}

/** Terug naar een leeg formulier om nog een afspraak in te plannen. */
function planAnother() {
  form.value = emptyForm()
  patientText.value = ''
  codeText.value = ''
  step.value = 0
  clearMessage()
  created.value = null
}

function getErrorMessage(error: unknown): string | undefined {
  if (typeof error !== 'object' || error === null || !('response' in error)) {
    return undefined
  }

  const response = error.response

  if (typeof response !== 'object' || response === null || !('data' in response)) {
    return undefined
  }

  const data = response.data

  if (typeof data === 'string') {
    return data
  }

  if (typeof data === 'object' && data !== null) {
    if ('detail' in data && typeof data.detail === 'string') {
      return data.detail
    }

    if ('title' in data && typeof data.title === 'string') {
      return data.title
    }

    if ('message' in data && typeof data.message === 'string') {
      return data.message
    }
  }

  return undefined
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
        @submit="submit"
      >
        <!-- Stap 1: patiënt -->
        <template #step-patient>
          <DatalistField
            id="patientId"
            v-model="patientText"
            label="Patiënt"
            hint="Zoek op naam, BSN, e-mailadres, telefoonnummer, adres, postcode of woonplaats en kies een patiënt uit de lijst."
            :options="patientOptions"
            placeholder="Zoek op naam, BSN, e-mail, postcode…"
            data-testid="patient-id"
            required
          />
        </template>

        <!-- Stap 2: behandeling -->
        <template #step-care>
          <DatalistField
            id="treatmentCode"
            v-model="codeText"
            label="Behandelcode"
            :options="codeOptions"
            placeholder="Zoek op code…"
            data-testid="treatment-code"
            required
          />
        </template>

        <!-- Stap 3: afspraakgegevens -->
        <template #step-details>
          <div>
            <label for="startTime" class="mb-2 block text-sm font-medium">
              Startdatum en -tijd
            </label>
            <input
              id="startTime"
              v-model="form.startTime"
              type="datetime-local"
              data-testid="start-time"
              required
              class="w-full cursor-pointer rounded-lg border border-gray-300 bg-white px-3 py-2 text-sm text-gray-900 focus:border-blue-500 focus:outline-none focus:ring-1 focus:ring-blue-500"
            />
          </div>

          <TextAreaField
            id="reason"
            v-model="form.reason"
            label="Reden"
            :maxlength="500"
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

        <!-- Stap 4: controleren -->
        <template #step-review>
          <SummaryList :items="summaryItems" @edit="step = $event" />
        </template>
      </StepForm>
    </template>
  </ContentCard>
</template>
