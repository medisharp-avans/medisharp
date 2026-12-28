<script setup lang="ts">
import { computed, onMounted, ref, watch } from 'vue'
import { useRouter } from 'vue-router'
import BackLink from '@/components/elements/BackLink.vue'
import AttachmentField from '@/components/forms/AttachmentField.vue'
import SelectField from '@/components/forms/SelectField.vue'
import SearchableSelect from '@/components/forms/SearchableSelect.vue'
import StepForm from '@/components/forms/StepForm.vue'
import SummaryList from '@/components/forms/SummaryList.vue'
import TextAreaField from '@/components/forms/TextAreaField.vue'
import PageHeader from '@/components/Layout/PageHeader.vue'
import { usePatientLookup } from '@/composables/forms/usePatientLookup'
import { appointmentService } from '@/services/appointmentService'
import { dossierService } from '@/services/dossierService'
import type { Patient } from '@/types/appointment'
import type { ResearchResultStatus } from '@/types/patient'
import { getApiErrorMessage } from '@/utils/apiError'
import { formatSize } from '@/utils/formatters'
import { dismissNotification, notifyError, notifyFail } from '@/utils/notify'

const steps = [
  {
    id: 'patient',
    title: 'Patiënt',
    description: 'Voor welke patiënt legt u dit onderzoeksresultaat vast?',
  },
  {
    id: 'details',
    title: 'Gegevens en status',
    description: 'Vul het onderzoekstype, de status en optionele uitkomst of toelichting in.',
  },
  {
    id: 'attachments',
    title: 'Bijlagen',
    description: 'Voeg optioneel tot 5 bestanden toe (max. 10 MB per bestand, 25 MB totaal).',
  },
  {
    id: 'review',
    title: 'Controleren',
    description: 'Controleer de gegevens en sla het onderzoeksresultaat op.',
  },
]

const step = ref(0)
const patients = ref<Patient[]>([])
const loading = ref(false)

const status = ref<ResearchResultStatus>('Concept')
const type = ref('')
const value = ref('')
const note = ref('')
const attachments = ref<File[]>([])
const attachmentError = ref('')
const attachmentFieldRef = ref<InstanceType<typeof AttachmentField> | null>(null)

const errors = ref<
  Partial<Record<'patientId' | 'status' | 'type' | 'value' | 'note' | 'attachments', string>>
>({})

const router = useRouter()

const messageToast = { testId: 'message' }
const clearMessage = () => dismissNotification()
const showError = (text: string) => notifyError(text, messageToast)
const fail = (err: unknown, fallback: string) => notifyFail(err, fallback, messageToast)

onMounted(async () => {
  try {
    patients.value = await appointmentService.getPatients()
  } catch (error) {
    fail(error, 'De patiënten konden niet worden opgehaald. Ververs de pagina.')
  }
})

const { text: patientText, options: patientOptions, selected: patient } = usePatientLookup(patients)

const statusOptions: { value: ResearchResultStatus; label: string }[] = [
  { value: 'Concept', label: 'Concept (aanpasbaar en verwijderbaar)' },
  { value: 'Definitief', label: 'Definitief (vastgelegd in dossier)' },
]

function formatStatusLabel(currentStatus: ResearchResultStatus): string {
  if (currentStatus === 0 || currentStatus === 'Concept') return 'Concept'
  if (currentStatus === 1 || currentStatus === 'Definitief') return 'Definitief'
  return String(currentStatus)
}

const summaryItems = computed(() => [
  {
    testid: 'patient',
    label: 'Patiënt',
    value: patientText.value,
    step: 0,
  },
  {
    testid: 'status',
    label: 'Status',
    value: formatStatusLabel(status.value),
    step: 1,
  },
  {
    testid: 'type',
    label: 'Onderzoekstype',
    value: type.value.trim(),
    step: 1,
  },
  {
    testid: 'value',
    label: 'Waarde / uitkomst',
    value: value.value.trim() || 'Niet ingevuld',
    step: 1,
  },
  {
    testid: 'note',
    label: 'Toelichting',
    value: note.value.trim() || 'Geen toelichting',
    step: 1,
  },
  {
    testid: 'attachments',
    label: 'Bijlagen',
    value:
      attachments.value.length === 0
        ? 'Geen bijlagen'
        : attachments.value.map((f) => `${f.name} (${formatSize(f.size)})`).join(', '),
    step: 2,
  },
])

watch(patientText, () => delete errors.value.patientId)
watch(status, () => delete errors.value.status)
watch(type, () => delete errors.value.type)
watch(value, () => delete errors.value.value)
watch(note, () => delete errors.value.note)
watch(attachmentError, (msg) => {
  if (msg) {
    errors.value = { ...errors.value, attachments: msg }
  } else {
    delete errors.value.attachments
  }
})

async function validateStep(stepId: string): Promise<boolean> {
  clearMessage()
  const found: typeof errors.value = {}

  if (stepId === 'patient') {
    if (!patientText.value.trim()) {
      found.patientId = 'Kies voor wie het onderzoeksresultaat is.'
    } else if (!patient.value || patient.value.patientId === null) {
      found.patientId = `"${patientText.value}" staat niet in de lijst. Kies een patiënt uit de suggesties.`
    }
  }

  if (stepId === 'details') {
    if (!status.value) {
      found.status = 'Status is verplicht.'
    }

    const trimmedType = type.value.trim()
    if (!trimmedType) {
      found.type = 'Onderzoekstype is verplicht.'
    } else if (trimmedType.length > 50) {
      found.type = 'Onderzoekstype mag maximaal 50 tekens lang zijn.'
    }

    if (value.value.trim().length > 100) {
      found.value = 'Waarde mag maximaal 100 tekens lang zijn.'
    }

    if (note.value.trim().length > 200) {
      found.note = 'Toelichting mag maximaal 200 tekens lang zijn.'
    }
  }

  if (stepId === 'attachments') {
    const attachmentProblem = attachmentFieldRef.value?.validateFiles(attachments.value) ?? ''
    if (attachmentProblem) {
      attachmentError.value = attachmentProblem
      found.attachments = attachmentProblem
    }
  }

  errors.value = found
  return Object.keys(found).length === 0
}

async function submit() {
  clearMessage()
  if (attachmentError.value) return

  if (!patient.value || patient.value.patientId === null) {
    showError('Kies een geldige patiënt uit de lijst.')
    step.value = 0
    return
  }

  const trimmedType = type.value.trim()
  if (!trimmedType) {
    errors.value = { ...errors.value, type: 'Onderzoekstype is verplicht.' }
    step.value = 1
    return
  }

  loading.value = true

  try {
    const created = await dossierService.createResearchResult({
      patientId: patient.value.patientId,
      status: status.value,
      type: trimmedType,
      value: value.value.trim() || null,
      note: note.value.trim() || null,
      attachments: attachments.value,
    })

    attachmentFieldRef.value?.reset()

    await router.push({
      name: 'ResearchResults',
      state: {
        researchResultSaved: `Onderzoeksresultaat "${created.type}" (#${created.id}) is opgeslagen als ${formatStatusLabel(created.status)}.`,
      },
    })
  } catch (error) {
    const message =
      getApiErrorMessage(error) ??
      'Het onderzoeksresultaat kon niet worden opgeslagen. Probeer het opnieuw.'
    showError(message)
  } finally {
    loading.value = false
  }
}
</script>

<template>
  <section
    class="mx-auto max-w-5xl space-y-6 pb-8 text-gray-900"
    aria-labelledby="new-result-title"
  >
    <div class="space-y-4">
      <BackLink :to="{ name: 'ResearchResults' }" data-testid="back-to-research-results-link">
        Terug naar onderzoeksresultaten
      </BackLink>
      <PageHeader
        title="Nieuw onderzoeksresultaat"
        title-id="new-result-title"
        description='Leg een onderzoeksuitslag, meting of notitie vast. Velden zonder "optioneel" zijn verplicht.'
      />
    </div>

    <div class="min-w-0 rounded-2xl border border-gray-200 bg-white p-4 shadow-xs sm:p-6">
      <StepForm
        v-model="step"
        :steps="steps"
        :loading="loading"
        submit-label="Onderzoeksresultaat opslaan"
        :validate="validateStep"
        @submit="submit"
      >
        <!-- Stap 1: patiënt -->
        <template #step-patient>
          <SearchableSelect
            id="patientId"
            v-model="patientText"
            label="Patiënt"
            hint="Zoek op naam, BSN of e-mailadres en kies een patiënt uit de lijst."
            :options="patientOptions"
            placeholder="Zoek op naam, BSN of e-mail…"
            :error="errors.patientId"
            data-testid="patient-id"
            required
          />
        </template>

        <!-- Stap 2: details en status -->
        <template #step-details>
          <div class="space-y-5">
            <SelectField
              id="status"
              v-model="status"
              label="Status"
              :options="statusOptions"
              :error="errors.status"
              data-testid="research-result-status-select"
              required
            />

            <TextAreaField
              id="type"
              v-model="type"
              label="Onderzoekstype"
              hint="Maximaal 50 tekens, bijvoorbeeld Bloedonderzoek of ECG."
              placeholder="Bijv. Bloedonderzoek"
              :maxlength="50"
              :error="errors.type"
              data-testid="research-result-type"
              required
            />

            <TextAreaField
              id="value"
              v-model="value"
              label="Waarde / uitkomst (optioneel)"
              hint="Maximaal 100 tekens."
              placeholder="Bijv. HbA1c: 42 mmol/mol"
              :maxlength="100"
              :error="errors.value"
              data-testid="research-result-value"
            />

            <TextAreaField
              id="note"
              v-model="note"
              label="Toelichting (optioneel)"
              hint="Maximaal 200 tekens."
              placeholder="Aanvullende bevindingen of toelichting..."
              :maxlength="200"
              :rows="4"
              :error="errors.note"
              data-testid="research-result-note"
            />
          </div>
        </template>

        <!-- Stap 3: bijlagen -->
        <template #step-attachments>
          <AttachmentField
            ref="attachmentFieldRef"
            id="research-result-attachments"
            v-model="attachments"
            v-model:error="attachmentError"
            testid="research-result-attachments"
          />
        </template>

        <!-- Stap 4: controleren -->
        <template #step-review>
          <SummaryList :items="summaryItems" @edit="step = $event" />
        </template>
      </StepForm>
    </div>
  </section>
</template>
