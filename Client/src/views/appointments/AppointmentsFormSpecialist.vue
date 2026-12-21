<script setup lang="ts">
import SearchableSelect from '@/components/forms/SearchableSelect.vue'
import TextAreaField from '@/components/forms/TextAreaField.vue'
import FormMessage from '@/components/forms/FormMessage.vue'
import StepForm from '@/components/forms/StepForm.vue'
import SummaryList from '@/components/forms/SummaryList.vue'
import SelectField from '@/components/forms/SelectField.vue'
import DateTimeField from '@/components/forms/DateTimeField.vue'
import { computed, onMounted, ref, watch } from 'vue'
import { appointmentService } from '@/services/appointmentService'
import { useLookup } from '@/composables/forms/useLookup'
import { usePatientLookup } from '@/composables/forms/usePatientLookup'
import { useFormMessage } from '@/composables/forms/useFormMessage'
import { enumToOptions } from '@/utils/enumToOptions'
import { getApiErrorMessage, getApiErrorStatus } from '@/utils/apiError'
import { ReferralUrgency, type Patient, type TreatmentCode } from '@/types/appointment'
import BackLink from '@/components/elements/BackLink.vue'
import ContentCard from '@/components/Layout/ContentCard.vue'
import { useRouter } from 'vue-router'
import { formatAppointmentDate, formatAppointmentTime } from '@/utils/appointmentFormat'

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

const router = useRouter()

const { message, clear: clearMessage, error: showError, fail } = useFormMessage()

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
  const minutes = (treatmentCode.value?.durationInQuarters ?? 1) * 15
  const latest = 17 * 60 - minutes
  return { hours: Math.floor(latest / 60), minutes: latest % 60 }
})

const startTimeHint = computed(() => {
  const { hours, minutes } = latestStartTime.value
  const latest = `${String(hours).padStart(2, '0')}:${String(minutes).padStart(2, '0')}`
  return `Op een werkdag, vanaf morgen tot drie weken vooruit. Starttijd tussen 09:00 en ${latest}, zodat de behandeling om 17:00 klaar is.`
})

/** Foutmelding per veld (op id), getoond onder het veld zelf. */
const errors = ref<Partial<Record<'patientId' | 'treatmentCode' | 'startTime' | 'reason', string>>>(
  {},
)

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
    fail(error, 'De patiënten en behandelcodes konden niet worden opgehaald. Ververs de pagina.')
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

// Een fout verdwijnt zodra de gebruiker het veld aanpast.
watch(patientText, () => delete errors.value.patientId)
watch(codeText, () => {
  delete errors.value.treatmentCode
  // De duur hangt af van de behandeling, dus een eerder gecontroleerde tijd kan nu wel of niet passen.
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

/**
 * Controleert de velden van een stap zodra de gebruiker op "Volgende" klikt,
 * zodat een fout op de stap zelf verschijnt en niet pas bij het opslaan.
 */
async function validateStep(stepId: string): Promise<boolean> {
  clearMessage()
  const found: typeof errors.value = {}

  if (stepId === 'patient') {
    if (!patientText.value.trim()) {
      found.patientId = 'Kies voor wie de afspraak is.'
    } else if (!patient.value) {
      found.patientId = `"${patientText.value}" staat niet in de lijst. Typ een deel van de naam, het BSN of het e-mailadres en klik op een patiënt in de suggesties.`
    }
  }

  if (stepId === 'care') {
    if (!codeText.value.trim()) {
      found.treatmentCode = 'Kies een behandelcode.'
    } else if (!treatmentCode.value) {
      found.treatmentCode = `Behandelcode "${codeText.value}" bestaat niet. Kies een code uit de suggesties.`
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
    } else if (treatmentCode.value) {
      // De server weet de werktijden, de termijn en de agenda van de specialist.
      const problem = await checkStartTime(form.value.startTime, treatmentCode.value.code)
      if (problem) found.startTime = problem
    }
  }

  errors.value = found
  return Object.keys(found).length === 0
}

/** Enforceer werkdagen, openingstijden en kwartierintervallen voordat de server wordt geraadpleegd. */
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

/** Vraagt de server of de specialist op dit tijdstip kan; geeft de reden terug als dat niet zo is. */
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

  // Via de stappen is dit al gecontroleerd; dit vangt alleen een onverwachte toestand af.
  if (!patient.value || patient.value.patientId === null || !treatmentCode.value) {
    showError('Kies een patiënt en behandelcode uit de lijst.')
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

    // Back to the overview with the two actions; it shows the confirmation.
    const when = `${formatAppointmentDate(appointment.startTime)}, ${formatAppointmentTime(appointment.startTime, appointment.endTime)}`
    await router.push({
      name: 'Appointments',
      state: { appointmentCreated: `Afspraak ingepland voor ${patientText.value} op ${when}.` },
    })
  } catch (error) {
    showSubmitError(error)
  } finally {
    loading.value = false
  }
}

/**
 * Toont een fout bij het opslaan op de stap waar die over gaat, met de melding van de server.
 * Bijvoorbeeld: het tijdstip is net door iemand anders geboekt, dan gaat de gebruiker terug naar "Details".
 */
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
</script>

<template>
  <ContentCard max-width="4xl">
    <template #title>Nieuwe vervolgafspraak maken</template>
    <template #description>Velden zonder "optioneel" zijn verplicht.</template>

    <BackLink :to="{ name: 'Appointments' }" class="mb-4">Terug naar afspraken</BackLink>

    <FormMessage :message="message" class="mb-6" />

    <StepForm
      v-model="step"
      :steps="steps"
      :loading="loading"
      submit-label="Afspraak aanmaken"
      :validate="validateStep"
      @submit="submit"
    >
      <!-- Stap 1: patiënt -->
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
      </template>

      <!-- Stap 2: behandeling -->
      <template #step-care>
        <SearchableSelect
          id="treatmentCode"
          v-model="codeText"
          label="Behandelcode"
          :options="codeOptions"
          placeholder="Zoek op code…"
          :error="errors.treatmentCode"
          data-testid="treatment-code"
          required
        />
      </template>

      <!-- Stap 3: afspraakgegevens -->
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

      <!-- Stap 4: controleren -->
      <template #step-review>
        <SummaryList :items="summaryItems" @edit="step = $event" />
      </template>
    </StepForm>
  </ContentCard>
</template>
