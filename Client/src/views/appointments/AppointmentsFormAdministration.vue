<script setup lang="ts">
import DatalistField from '@/components/forms/DataListField.vue'
import SelectField from '@/components/forms/SelectField.vue'
import TextAreaField from '@/components/forms/TextAreaField.vue'
import FormMessage from '@/components/forms/FormMessage.vue'
import StepForm from '@/components/forms/StepForm.vue'
import SummaryList from '@/components/forms/SummaryList.vue'
import { computed, onMounted, ref, watch } from 'vue'
import { appointmentService } from '@/services/appointmentService'
import { useLookup } from '@/composables/forms/useLookup'
import { useFormMessage } from '@/composables/forms/useFormMessage'
import { enumToOptions } from '@/utils/enumToOptions'
import {
  Specialism,
  ReferralUrgency,
  type Patient,
  type Specialist,
  type TreatmentCode,
} from '@/types/appointment'
import ContentCard from '@/components/Layout/ContentCard.vue'

const steps = [
  {
    id: 'patient',
    title: 'Patiënt',
    description: 'Voor wie is de afspraak en in welk specialisme?',
  },
  {
    id: 'care',
    title: 'Behandeling',
    description: 'Kies de behandelcode en eventuele voorkeurspecialist.',
  },
  {
    id: 'details',
    title: 'Details',
    description: 'Geef aan waarom de afspraak nodig is.',
  },
  {
    id: 'review',
    title: 'Controleren',
    description: 'Controleer de gegevens en maak de afspraak aan.',
  },
]

const step = ref(0)

const emptyForm = () => ({
  specialism: '' as number | '',
  reason: '',
  questionnaire: '',
  urgency: ReferralUrgency.Regulier,
})

const form = ref(emptyForm())

const patients = ref<Patient[]>([])
const specialists = ref<Specialist[]>([])
const treatmentCodes = ref<TreatmentCode[]>([])

const loading = ref(false)
const loadingData = ref(false)

const { message, clear: clearMessage, success, error: showError, fail } = useFormMessage()

const specialismOptions = enumToOptions(Specialism)
const urgencyOptions = enumToOptions(ReferralUrgency)

const specialismName = computed(() =>
  form.value.specialism === '' ? undefined : Specialism[form.value.specialism],
)

// Haal patiënten op bij het openen van de view.
onMounted(async () => {
  loadingData.value = true

  try {
    patients.value = await appointmentService.getPatients()
  } catch (error: unknown) {
    fail(error, 'Er is iets misgegaan bij het ophalen van de patiënten.')
  } finally {
    loadingData.value = false
  }
})

// Zoekvelden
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
  text: specialistText,
  options: specialistOptions,
  selected: specialist,
} = useLookup(
  specialists,
  (s) => s.specialistId,
  (s) => s.specialistFullName,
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

// Haal specialisten en behandelcodes op zodra het specialisme verandert.
watch(specialismName, async (specialism) => {
  specialists.value = []
  treatmentCodes.value = []
  specialistText.value = ''
  codeText.value = ''

  if (!specialism) return

  loadingData.value = true

  try {
    const [specialistData, treatmentCodeData] = await Promise.all([
      appointmentService.getSpecialists(specialism),
      appointmentService.getTreatmentCodes(specialism),
    ])

    specialists.value = specialistData
    treatmentCodes.value = treatmentCodeData
  } catch (error: unknown) {
    fail(error, 'Er is iets misgegaan bij het ophalen van de behandelgegevens.')
  } finally {
    loadingData.value = false
  }
})

// Overzicht voor de laatste stap
const summaryItems = computed(() => [
  {
    testid: 'patient',
    label: 'Patiënt',
    value: patientText.value,
    step: 0,
  },
  {
    testid: 'specialism',
    label: 'Specialisme',
    value: specialismName.value ?? '',
    step: 0,
  },
  {
    testid: 'specialist',
    label: 'Voorkeursspecialist',
    value: specialistText.value || 'Geen voorkeur',
    step: 1,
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

  if (
    !patient.value ||
    patient.value.patientId === null ||
    !treatmentCode.value ||
    form.value.specialism === ''
  ) {
    showError('Kies een patiënt, specialisme en behandelcode uit de lijst.')
    return
  }

  loading.value = true

  try {
    await appointmentService.createAppointment({
      patientId: patient.value.patientId,
      specialism: Number(form.value.specialism),
      preferredSpecialistId: specialist.value?.specialistId ?? null,
      reason: form.value.reason,
      questionnaire: form.value.questionnaire || null,
      urgency: form.value.urgency,
      treatmentCode: treatmentCode.value.code,
    })

    success('De afspraak is succesvol aangemaakt.')

    form.value = emptyForm()
    patientText.value = ''
    specialistText.value = ''
    codeText.value = ''
    step.value = 0
  } catch (error: unknown) {
    fail(error, 'Er is iets misgegaan bij het opslaan van de afspraak.')
  } finally {
    loading.value = false
  }
}
</script>

<template>
  <div class="mx-auto max-w-3xl p-6">
    <ContentCard>
      <template #title>Afspraak aanmaken</template>
      <template #description>Velden zonder "optioneel" zijn verplicht.</template>

      <FormMessage :message="message" class="mb-6" />

      <StepForm
        v-model="step"
        :steps="steps"
        :loading="loading || loadingData"
        submit-label="Afspraak aanmaken"
        @submit="submit"
      >
        <!-- Stap 1: patiënt & specialisme -->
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

          <SelectField
            id="specialism"
            v-model="form.specialism"
            label="Specialisme"
            :options="specialismOptions"
            placeholder="Kies een specialisme"
            data-testid="specialism"
            required
          />
        </template>

        <!-- Stap 2: behandeling -->
        <template #step-care>
          <DatalistField
            id="specialistId"
            v-model="specialistText"
            label="Voorkeursspecialist"
            hint="Laat leeg als er geen voorkeur is."
            :options="specialistOptions"
            :disabled="form.specialism === '' || loadingData"
            :placeholder="form.specialism === '' ? 'Kies eerst een specialisme' : 'Zoek op naam…'"
            data-testid="specialist-id"
            optional
          />

          <DatalistField
            id="treatmentCode"
            v-model="codeText"
            label="Behandelcode"
            :options="codeOptions"
            :disabled="form.specialism === '' || loadingData"
            :placeholder="form.specialism === '' ? 'Kies eerst een specialisme' : 'Zoek op code…'"
            data-testid="treatment-code"
            required
          />
        </template>

        <!-- Stap 3: details -->
        <template #step-details>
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
          <SummaryList :items="summaryItems" @edit="step = $event" />
        </template>
      </StepForm>
    </ContentCard>
  </div>
</template>
