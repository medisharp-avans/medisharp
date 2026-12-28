<script setup lang="ts">
import { computed, nextTick, onMounted, ref, watch } from 'vue'
import { useRoute, useRouter } from 'vue-router'
import BackLink from '@/components/elements/BackLink.vue'
import BaseButton from '@/components/elements/BaseButton.vue'
import AttachmentField from '@/components/forms/AttachmentField.vue'
import SelectField from '@/components/forms/SelectField.vue'
import TextAreaField from '@/components/forms/TextAreaField.vue'
import PageHeader from '@/components/Layout/PageHeader.vue'
import { dossierService } from '@/services/dossierService'
import type { ResearchResultItem, ResearchResultStatus } from '@/types/patient'
import { getApiErrorMessage, getApiErrorStatus } from '@/utils/apiError'
import { formatSize } from '@/utils/formatters'
import { dismissNotification, notifyError, notifyFail } from '@/utils/notify'

const route = useRoute()
const router = useRouter()

const loadingItem = ref(true)
const loadError = ref('')
const saving = ref(false)
const item = ref<ResearchResultItem | null>(null)

const status = ref<ResearchResultStatus>('Concept')
const type = ref('')
const value = ref('')
const note = ref('')
const attachments = ref<File[]>([])
const attachmentError = ref('')
const attachmentFieldRef = ref<InstanceType<typeof AttachmentField> | null>(null)
const formRef = ref<HTMLFormElement | null>(null)

const errors = ref<Partial<Record<'status' | 'type' | 'value' | 'note' | 'attachments', string>>>(
  {},
)

const messageToast = { testId: 'research-result-edit-error' }
const clearMessage = () => dismissNotification()
const showError = (text: string) => notifyError(text, messageToast)
const fail = (err: unknown, fallback: string) => notifyFail(err, fallback, messageToast)

const statusOptions: { value: ResearchResultStatus; label: string }[] = [
  { value: 'Concept', label: 'Concept (aanpasbaar en verwijderbaar)' },
  { value: 'Definitief', label: 'Definitief (vastgelegd in dossier)' },
]

function formatStatusLabel(currentStatus: ResearchResultStatus): string {
  if (currentStatus === 0 || currentStatus === 'Concept') return 'Concept'
  if (currentStatus === 1 || currentStatus === 'Definitief') return 'Definitief'
  return String(currentStatus)
}

function normalizeStatus(currentStatus: ResearchResultStatus): ResearchResultStatus {
  if (currentStatus === 0 || currentStatus === 'Concept') return 'Concept'
  if (currentStatus === 1 || currentStatus === 'Definitief') return 'Definitief'
  return currentStatus
}

function parseResultId(): number | null {
  const raw = Array.isArray(route.params.id) ? route.params.id[0] : route.params.id
  const parsed = Number(raw)
  return Number.isInteger(parsed) && parsed > 0 ? parsed : null
}

const removedAttachmentIds = ref<string[]>([])

const visibleExistingAttachments = computed(() => {
  const removed = new Set(removedAttachmentIds.value)
  return (item.value?.attachments ?? []).filter((att) => !removed.has(att.id))
})

function toggleRemoveExistingAttachment(attachmentId: string) {
  if (removedAttachmentIds.value.includes(attachmentId)) {
    removedAttachmentIds.value = removedAttachmentIds.value.filter((id) => id !== attachmentId)
  } else {
    removedAttachmentIds.value = [...removedAttachmentIds.value, attachmentId]
  }
  delete errors.value.attachments
}

async function loadResearchResult() {
  loadingItem.value = true
  loadError.value = ''
  clearMessage()

  const id = parseResultId()
  if (!id) {
    loadError.value = 'Ongeldig onderzoeksresultaat-ID.'
    loadingItem.value = false
    return
  }

  try {
    const data = await dossierService.getResearchResultById(id)
    item.value = data
    status.value = normalizeStatus(data.status)
    type.value = data.type ?? ''
    value.value = data.value ?? ''
    note.value = data.note ?? ''
  } catch (error) {
    const statusCode = getApiErrorStatus(error)
    if (statusCode === 404) {
      loadError.value = 'Dit onderzoeksresultaat kon niet worden gevonden.'
    } else {
      loadError.value =
        getApiErrorMessage(error) ??
        'Het onderzoeksresultaat kon niet worden geladen. Probeer het opnieuw.'
    }
    fail(error, loadError.value)
  } finally {
    loadingItem.value = false
  }
}

onMounted(() => {
  void loadResearchResult()
})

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

function validateForm(): boolean {
  const found: typeof errors.value = {}

  if (status.value === undefined || status.value === null) {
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

  const attachmentProblem = attachmentFieldRef.value?.validateFiles(attachments.value) ?? ''
  if (attachmentProblem) {
    attachmentError.value = attachmentProblem
    found.attachments = attachmentProblem
  }

  const totalAfterSave = visibleExistingAttachments.value.length + attachments.value.length
  if (totalAfterSave > 5) {
    const msg = 'Een onderzoeksresultaat mag maximaal 5 bijlagen bevatten.'
    attachmentError.value = msg
    found.attachments = msg
  }

  errors.value = found
  return Object.keys(found).length === 0
}

async function onSubmit() {
  if (saving.value || !item.value) return
  clearMessage()

  if (!validateForm()) {
    await nextTick()
    formRef.value?.querySelector<HTMLElement>('[aria-invalid="true"]')?.focus()
    return
  }

  saving.value = true

  try {
    const updated = await dossierService.updateResearchResult(item.value.id, {
      status: status.value,
      type: type.value.trim(),
      value: value.value.trim(),
      note: note.value.trim(),
      removeAttachmentIds: removedAttachmentIds.value,
      attachments: attachments.value,
    })

    attachmentFieldRef.value?.reset()

    await router.push({
      name: 'ResearchResults',
      state: {
        researchResultSaved: `Onderzoeksresultaat "${updated.type}" (#${updated.id}) is bijgewerkt als ${formatStatusLabel(updated.status)}.`,
      },
    })
  } catch (error) {
    const message =
      getApiErrorMessage(error) ??
      'Het onderzoeksresultaat kon niet worden opgeslagen. Probeer het opnieuw.'
    showError(message)
  } finally {
    saving.value = false
  }
}
</script>

<template>
  <section
    class="mx-auto max-w-4xl space-y-6 pb-8 text-gray-900"
    aria-labelledby="edit-result-title"
  >
    <div class="space-y-4">
      <BackLink :to="{ name: 'ResearchResults' }" data-testid="back-to-research-results-link">
        Terug naar onderzoeksresultaten
      </BackLink>
      <PageHeader
        title="Onderzoeksresultaat bewerken"
        title-id="edit-result-title"
        description='Pas de gegevens of status van het concept aan. Velden zonder "optioneel" zijn verplicht.'
      />
    </div>

    <div
      v-if="loadingItem"
      data-testid="research-result-edit-loading"
      role="status"
      class="rounded-2xl border border-gray-200 bg-white p-6 text-sm text-gray-700 shadow-xs"
    >
      Onderzoeksresultaat laden…
    </div>

    <div
      v-else-if="loadError"
      data-testid="research-result-edit-load-error"
      role="alert"
      class="space-y-4 rounded-2xl border border-red-300 bg-red-50 p-6 text-gray-900 shadow-xs"
    >
      <p class="font-medium text-red-900">{{ loadError }}</p>
      <BaseButton
        type="button"
        variant="secondary"
        data-testid="retry-load-research-result"
        @click="loadResearchResult"
      >
        Opnieuw proberen
      </BaseButton>
    </div>

    <form
      v-else-if="item"
      ref="formRef"
      novalidate
      data-testid="edit-research-result-form"
      class="space-y-6"
      @submit.prevent="onSubmit"
    >
      <fieldset
        class="min-w-0 space-y-5 rounded-2xl border border-gray-200 bg-white p-4 shadow-xs sm:p-6"
      >
        <legend class="px-2 text-lg font-semibold text-gray-900">Gegevens en status</legend>

        <div
          v-if="item.patient?.name"
          data-testid="edit-research-result-patient"
          class="rounded-lg border border-gray-200 bg-gray-50 px-3.5 py-2.5 text-sm text-gray-900"
        >
          <span class="font-medium">Patiënt:</span> {{ item.patient.name }}
        </div>

        <SelectField
          id="edit-status"
          v-model="status"
          label="Status"
          :options="statusOptions"
          :error="errors.status"
          data-testid="edit-research-result-status"
          required
        />

        <TextAreaField
          id="edit-type"
          v-model="type"
          label="Onderzoekstype"
          hint="Maximaal 50 tekens, bijvoorbeeld Bloedonderzoek of ECG."
          placeholder="Bijv. Bloedonderzoek"
          :maxlength="50"
          :rows="2"
          :error="errors.type"
          data-testid="edit-research-result-type"
          required
        />

        <TextAreaField
          id="edit-value"
          v-model="value"
          label="Waarde / uitkomst (optioneel)"
          hint="Maximaal 100 tekens."
          placeholder="Bijv. HbA1c: 42 mmol/mol"
          :maxlength="100"
          :rows="2"
          :error="errors.value"
          data-testid="edit-research-result-value"
        />

        <TextAreaField
          id="edit-note"
          v-model="note"
          label="Toelichting (optioneel)"
          hint="Maximaal 200 tekens."
          placeholder="Aanvullende bevindingen of toelichting..."
          :maxlength="200"
          :rows="4"
          :error="errors.note"
          data-testid="edit-research-result-note"
        />
      </fieldset>
      <div
        v-if="item.attachments.length > 0"
        data-testid="existing-attachments-box"
        class="min-w-0 rounded-2xl border border-gray-200 bg-white p-4 shadow-xs sm:p-6"
      >
        <h2 class="text-base font-semibold text-gray-900">Bestaande bijlagen</h2>
        <ul class="mt-3 space-y-2">
          <li
            v-for="att in item.attachments"
            :key="att.id"
            :data-testid="`existing-attachment-${att.id}`"
            class="flex items-center justify-between gap-3 rounded-lg border border-gray-300 bg-gray-50 px-3 py-2 text-sm text-gray-900"
          >
            <span
              class="min-w-0 break-all"
              :class="removedAttachmentIds.includes(att.id) ? 'line-through text-gray-500' : ''"
            >
              <span class="font-medium">{{ att.fileName }}</span>
              <span class="text-gray-700"> ({{ formatSize(att.sizeInBytes) }})</span>
            </span>

            <button
              type="button"
              :data-testid="`toggle-remove-attachment-${att.id}`"
              class="shrink-0 cursor-pointer rounded-md border border-gray-400 bg-white px-2.5 py-1 text-xs font-medium text-gray-900 transition hover:bg-gray-100 focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-blue-600"
              @click="toggleRemoveExistingAttachment(att.id)"
            >
              {{ removedAttachmentIds.includes(att.id) ? 'Terugzetten' : 'Verwijderen' }}
            </button>
          </li>
        </ul>
      </div>

      <AttachmentField
        ref="attachmentFieldRef"
        id="edit-research-result-attachments"
        v-model="attachments"
        v-model:error="attachmentError"
        testid="edit-research-result-attachments"
      />

      <div class="flex flex-wrap items-center justify-end gap-3">
        <BaseButton
          type="button"
          variant="secondary"
          data-testid="cancel-edit-research-result"
          @click="router.push({ name: 'ResearchResults' })"
        >
          Annuleren
        </BaseButton>
        <BaseButton
          type="submit"
          :loading="saving"
          loading-label="Opslaan…"
          data-testid="save-research-result-button"
        >
          Wijzigingen opslaan
        </BaseButton>
      </div>
    </form>
  </section>
</template>
