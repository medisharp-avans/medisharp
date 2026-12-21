<script setup lang="ts">
import SearchableSelect from '@/components/forms/SearchableSelect.vue'
import SelectField from '@/components/forms/SelectField.vue'
import TextAreaField from '@/components/forms/TextAreaField.vue'
import FormMessage from '@/components/forms/FormMessage.vue'
import StepForm from '@/components/forms/StepForm.vue'
import SummaryList from '@/components/forms/SummaryList.vue'
import { computed, onMounted, ref, watch } from 'vue'
import { appointmentService } from '@/services/appointmentService'
import { useLookup } from '@/composables/forms/useLookup'
import { usePatientLookup } from '@/composables/forms/usePatientLookup'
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
import AppointmentCreated from '@/components/appointments/AppointmentCreated.vue'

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

/** De zojuist aangemaakte afspraak; zolang die er is, staat het bevestigingsscherm in beeld. */
const created = ref<{
  patient: string
  startTime?: string
  endTime?: string
  details: { label: string; value: string }[]
} | null>(null)

const { message, clear: clearMessage, error: showError, fail } = useFormMessage()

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
const { text: patientText, options: patientOptions, selected: patient } = usePatientLookup(patients)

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

/** Foutmelding per veld (op id), getoond onder het veld zelf. */
const errors = ref<
  Partial<Record<'patientId' | 'specialism' | 'specialistId' | 'treatmentCode' | 'reason', string>>
>({})

// Een fout verdwijnt zodra de gebruiker het veld aanpast.
watch(patientText, () => delete errors.value.patientId)
watch(
  () => form.value.specialism,
  () => delete errors.value.specialism,
)
watch(specialistText, () => delete errors.value.specialistId)
watch(codeText, () => delete errors.value.treatmentCode)
watch(
  () => form.value.reason,
  () => delete errors.value.reason,
)

/**
 * Controleert de velden van een stap zodra de gebruiker op "Volgende" klikt,
 * zodat een fout op de stap zelf verschijnt en niet pas bij het opslaan.
 */
function validateStep(stepId: string): boolean {
  clearMessage()
  const found: typeof errors.value = {}

  if (stepId === 'patient') {
    if (!patientText.value.trim()) {
      found.patientId = 'Kies voor wie de afspraak is.'
    } else if (!patient.value) {
      found.patientId = `"${patientText.value}" staat niet in de lijst. Typ een deel van de naam, het BSN of het e-mailadres en klik op een patiënt in de suggesties.`
    }
    if (form.value.specialism === '') found.specialism = 'Kies een specialisme.'
  }

  if (stepId === 'care') {
    if (specialistText.value.trim() && !specialist.value) {
      found.specialistId = `"${specialistText.value}" is geen specialist van ${specialismName.value}. Kies iemand uit de suggesties of laat het veld leeg.`
    }
    if (!codeText.value.trim()) {
      found.treatmentCode = 'Kies een behandelcode.'
    } else if (!treatmentCode.value) {
      found.treatmentCode = `Behandelcode "${codeText.value}" hoort niet bij ${specialismName.value}. Kies een code uit de suggesties.`
    }
  }

  if (stepId === 'details' && !form.value.reason.trim()) {
    found.reason = 'Vul de reden voor de afspraak in.'
  }

  errors.value = found
  return Object.keys(found).length === 0
}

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
    const appointment = await appointmentService.createAppointment({
      patientId: patient.value.patientId,
      specialism: Number(form.value.specialism),
      preferredSpecialistId: specialist.value?.specialistId ?? null,
      reason: form.value.reason,
      questionnaire: form.value.questionnaire || null,
      urgency: form.value.urgency,
      treatmentCode: treatmentCode.value.code,
    })

    created.value = {
      patient: patientText.value,
      startTime: appointment.startTime,
      endTime: appointment.endTime,
      details: [
        { label: 'Specialisme', value: specialismName.value ?? '' },
        {
          label: 'Behandelcode',
          value: `${treatmentCode.value.code} – ${treatmentCode.value.description}`,
        },
      ],
    }
  } catch (error: unknown) {
    fail(error, 'De afspraak kon niet worden opgeslagen. Probeer het opnieuw.')
  } finally {
    loading.value = false
  }
}

/** Terug naar een leeg formulier om nog een afspraak in te plannen. */
function planAnother() {
  form.value = emptyForm()
  patientText.value = ''
  specialistText.value = ''
  codeText.value = ''
  step.value = 0
  clearMessage()
  errors.value = {}
  created.value = null
}
</script>

<template>
  <ContentCard max-width="4xl">
    <template #title>Afspraak aanmaken</template>
    <template #description>Velden zonder "optioneel" zijn verplicht.</template>

    <AppointmentCreated
      v-if="created"
      :patient="created.patient"
      :start-time="created.startTime"
      :end-time="created.endTime"
      :details="created.details"
      @plan-another="planAnother"
    />

    <template v-else>
      <FormMessage :message="message" class="mb-6" />

      <StepForm
        v-model="step"
        :steps="steps"
        :loading="loading || loadingData"
        submit-label="Afspraak aanmaken"
        :validate="validateStep"
        @submit="submit"
      >
        <!-- Stap 1: patiënt & specialisme -->
        <template #step-patient>
          <SearchableSelect
            id="patientId"
            v-model="patientText"
            label="Patiënt"
            hint="Zoek op naam, BSN, e-mailadres, telefoonnummer, adres, postcode of woonplaats en kies een patiënt uit de lijst."
            :options="patientOptions"
            placeholder="Zoek op naam, BSN, e-mail, postcode…"
            :error="errors.patientId"
            data-testid="patient-id"
            required
          />

          <SelectField
            id="specialism"
            v-model="form.specialism"
            label="Specialisme"
            :options="specialismOptions"
            placeholder="Kies een specialisme"
            :error="errors.specialism"
            data-testid="specialism"
            required
          />
        </template>

        <!-- Stap 2: behandeling -->
        <template #step-care>
          <SearchableSelect
            id="specialistId"
            v-model="specialistText"
            label="Voorkeursspecialist"
            hint="Laat leeg als er geen voorkeur is."
            :options="specialistOptions"
            :disabled="form.specialism === '' || loadingData"
            :placeholder="form.specialism === '' ? 'Kies eerst een specialisme' : 'Zoek op naam…'"
            :error="errors.specialistId"
            data-testid="specialist-id"
            optional
          />

          <SearchableSelect
            id="treatmentCode"
            v-model="codeText"
            label="Behandelcode"
            :options="codeOptions"
            :disabled="form.specialism === '' || loadingData"
            :placeholder="form.specialism === '' ? 'Kies eerst een specialisme' : 'Zoek op code…'"
            :error="errors.treatmentCode"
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

        <!-- Stap 4: controleren -->
        <template #step-review>
          <SummaryList :items="summaryItems" @edit="step = $event" />
        </template>
      </StepForm>
    </template>
  </ContentCard>
</template>
