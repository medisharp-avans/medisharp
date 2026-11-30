
<script setup lang="ts">
import DatalistField from '@/components/forms/DataListField.vue'
import TextAreaField from '@/components/forms/TextAreaField.vue'
import FormMessage from '@/components/forms/FormMessage.vue'
import StepForm from '@/components/forms/StepForm.vue'
import SummaryList from '@/components/forms/SummaryList.vue'
import SelectField from '@/components/forms/SelectField.vue'
import { computed, ref } from 'vue'
import { useCreate } from '@/composables/api/useCreate'
import { useFetch } from '@/composables/api/useFetch'
import { useLookup } from '@/composables/forms/useLookup'
import { useFormMessage } from '@/composables/forms/useFormMessage'
import { enumOptions } from '@/utils/enumOptions'
import {
  ReferralUrgency,
  type Patient,
  type TreatmentCode,
} from '@/types/appointment'
import ContentCard from '@/components/Layout/ContentCard.vue'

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

const {
  message,
  clear: clearMessage,
  success,
  error: showError,
  fail,
} = useFormMessage()

const urgencyOptions = enumOptions(ReferralUrgency)

// Haal de behandelcodes op.
// Het backend bepaalt het specialisme aan de hand van de ingelogde specialist.
const { data: treatmentCodes } = useFetch<TreatmentCode[]>(
  'api/Planning/treatmentcodes',
)

const { data: patients } = useFetch<Patient[]>(
  'api/Planning/search/patients',
)

// Handmatig afspraak-endpoint
const { create, loading } = useCreate(
  'api/appointments/manual',
  { skipErrorRedirect: true },
)

const {
  text: patientText,
  options: patientOptions,
  selected: patient,
} = useLookup(
  patients,
  (p) => p.patientId,
  (p) => p.patientFullName,
)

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
    value: form.value.startTime
      ? new Date(form.value.startTime).toLocaleString('nl-NL')
      : '',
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

  if (!patient.value || !treatmentCode.value) {
    showError('Kies een patiënt en behandelcode uit de lijst.')
    return
  }

  if (!form.value.startTime) {
    showError('Vul een starttijd in.')
    return
  }

  const result = await create({
    patientId: patient.value.patientId,
    startTime: form.value.startTime,
    reason: form.value.reason,
    questionnaire: form.value.questionnaire || null,
    urgency: form.value.urgency,
    treatmentCode: treatmentCode.value.code,
  })

  if (result.error) {
    fail(result.error, 'Er is iets misgegaan bij het opslaan van de afspraak.')
    return
  }

  success('De afspraak is succesvol aangemaakt.')

  form.value = emptyForm()
  patientText.value = ''
  codeText.value = ''
  step.value = 0
}
</script>

<template>
  <div class="mx-auto max-w-3xl p-6">
    <ContentCard>
      <template #title>Handmatige afspraak aanmaken</template>
      <template #description>
        Velden zonder "optioneel" zijn verplicht.
      </template>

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
            hint="Typ een naam en kies een patiënt uit de lijst."
            :options="patientOptions"
            placeholder="Zoek op naam…"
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
            <label
              for="startTime"
              class="mb-2 block text-sm font-medium"
            >
              Startdatum en -tijd
            </label>
            <input
              id="startTime"
              v-model="form.startTime"
              type="datetime-local"
              data-testid="start-time"
              required
              class="w-full rounded-lg border border-gray-300 bg-white px-3 py-2 text-sm text-gray-900 focus:border-blue-500 focus:outline-none focus:ring-1 focus:ring-blue-500"
            />
          </div>

          <TextAreaField
            id="reason"
            v-model="form.reason"
            label="Reden"
            hint="Maximaal 500 tekens."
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
          <SummaryList
            :items="summaryItems"
            @edit="step = $event"
          />
        </template>
      </StepForm>
    </ContentCard>
  </div>
</template>
