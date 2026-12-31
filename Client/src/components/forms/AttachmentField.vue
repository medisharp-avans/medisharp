<script setup lang="ts">
import { ref } from 'vue'
import TrashIcon from '@/components/icons/TrashIcon.vue'
import { formatSize } from '@/utils/formatters'

const MAX_ATTACHMENTS = 5
const MAX_FILE_BYTES = 10 * 1024 * 1024
const MAX_TOTAL_BYTES = 25 * 1024 * 1024
const ALLOWED_EXTENSION_RE = /\.(pdf|jpe?g|png)$/i

const props = withDefaults(
  defineProps<{
    modelValue: File[]
    error?: string
    id?: string
    legend?: string
    label?: string
    hint?: string
    fieldsetClass?: string
    showFileSize?: boolean
    testid?: string
  }>(),
  {
    error: '',
    id: 'attachments-input',
    legend: 'Bijlagen (optioneel)',
    label: 'Afbeeldingen of pdf’s toevoegen',
    hint: 'PDF, JPG/JPEG of PNG. Maximaal 5 bestanden, 10 MB per bestand en 25 MB samen. Nieuw gekozen bestanden worden toegevoegd.',
    fieldsetClass: 'min-w-0 rounded-2xl border border-gray-200 bg-white p-4 shadow-xs sm:p-6',
    showFileSize: true,
    testid: 'attachments-field',
  },
)

const emit = defineEmits<{
  'update:modelValue': [files: File[]]
  'update:error': [message: string]
}>()

const inputRef = ref<HTMLInputElement | null>(null)
const hintId = `${props.id}-hint`
const errorId = `${props.id}-error`

function validateFiles(files: File[]): string {
  if (
    files.length > MAX_ATTACHMENTS ||
    files.some(
      (file) =>
        file.size === 0 || file.size > MAX_FILE_BYTES || !ALLOWED_EXTENSION_RE.test(file.name),
    ) ||
    files.reduce((sum, file) => sum + file.size, 0) > MAX_TOTAL_BYTES
  ) {
    return 'Kies maximaal 5 PDF-, JPG- of PNG-bestanden, maximaal 10 MB per bestand en 25 MB samen.'
  }
  return ''
}

function onFileChange(event: Event) {
  const input = event.target as HTMLInputElement
  const newlySelected = Array.from(input.files ?? [])
  if (newlySelected.length === 0) return

  // Maak de file input leeg zodat dezelfde map of hetzelfde bestand hierna opnieuw gekozen kan worden.
  input.value = ''

  const merged = [...props.modelValue, ...newlySelected]
  const validationMessage = validateFiles(merged)

  if (validationMessage) {
    emit('update:error', validationMessage)
    return
  }

  emit('update:error', '')
  emit('update:modelValue', merged)
}

function removeFile(index: number) {
  const next = props.modelValue.filter((_, idx) => idx !== index)
  if (next.length === 0 && inputRef.value) {
    inputRef.value.value = ''
  }
  emit('update:error', '')
  emit('update:modelValue', next)
}

function reset() {
  if (inputRef.value) inputRef.value.value = ''
  emit('update:modelValue', [])
  emit('update:error', '')
}

defineExpose({ reset, validateFiles })
</script>

<template>
  <fieldset :class="fieldsetClass" :data-testid="testid">
    <legend class="px-2 text-lg font-semibold text-gray-900">{{ legend }}</legend>

    <label :for="id" class="mb-2 block font-medium text-gray-900">
      {{ label }}
    </label>

    <input
      :id="id"
      ref="inputRef"
      type="file"
      multiple
      accept=".pdf,.jpg,.jpeg,.png"
      :aria-describedby="`${hintId} ${errorId}`"
      :aria-invalid="!!error"
      :data-testid="`${testid}-input`"
      class="block w-full min-w-0 rounded-lg border border-gray-500 p-3 text-gray-900 focus:outline-2 focus:outline-blue-600"
      @change="onFileChange"
    />

    <p :id="hintId" class="mt-2 text-sm text-gray-700">
      {{ hint }}
    </p>

    <p
      :id="errorId"
      role="status"
      :data-testid="`${testid}-error`"
      class="mt-2 text-base text-red-800"
    >
      {{ error }}
    </p>

    <ul v-if="modelValue.length > 0" :data-testid="`${testid}-list`" class="mt-3 space-y-2">
      <li
        v-for="(file, index) in modelValue"
        :key="`${file.name}-${file.size}-${index}`"
        :data-testid="`${testid}-item-${index}`"
        class="flex items-center justify-between gap-3 rounded-lg border border-gray-300 bg-gray-50 px-3 py-2 text-sm text-gray-900"
      >
        <span class="min-w-0 break-all">
          <span class="font-medium">{{ file.name }}</span>
          <span v-if="showFileSize" class="text-gray-700"> ({{ formatSize(file.size) }})</span>
        </span>

        <button
          type="button"
          :data-testid="`${testid}-remove-${index}`"
          :aria-label="`Verwijder bijlage ${file.name}`"
          class="inline-flex size-8 shrink-0 cursor-pointer items-center justify-center rounded-md border border-red-200 bg-white text-red-700 transition hover:bg-red-50 focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-blue-600"
          @click="removeFile(index)"
        >
          <TrashIcon class="size-4" />
        </button>
      </li>
    </ul>
  </fieldset>
</template>
