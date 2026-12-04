<script setup lang="ts">
import { nextTick, ref, useId, watch } from 'vue'

/**
 * Bevestigingsvenster op basis van het native <dialog>-element: de browser regelt de focus,
 * Escape sluit het venster en de rest van de pagina is niet bereikbaar zolang het open is (WCAG 2.1.2, 2.4.3).
 */
const props = withDefaults(
  defineProps<{
    open: boolean
    title: string
    confirmLabel?: string
    cancelLabel?: string
    loading?: boolean
    /** Rode bevestigknop voor een actie die niet ongedaan gemaakt kan worden. */
    danger?: boolean
    testid?: string
  }>(),
  {
    confirmLabel: 'Bevestigen',
    cancelLabel: 'Terug',
    loading: false,
    danger: false,
    testid: 'confirm-dialog',
  },
)

const emit = defineEmits<{ confirm: []; cancel: [] }>()

const dialog = ref<HTMLDialogElement | null>(null)
const titleId = useId()

watch(
  () => props.open,
  async (open) => {
    await nextTick()
    const element = dialog.value
    if (!element) return
    if (open && !element.open) element.showModal?.()
    if (!open && element.open) element.close?.()
  },
  { immediate: true },
)

/** Escape of de terugknop: het venster sluit zonder actie. */
function onCancel(event?: Event) {
  event?.preventDefault()
  if (!props.loading) emit('cancel')
}
</script>

<template>
  <dialog
    ref="dialog"
    :data-testid="testid"
    :aria-labelledby="titleId"
    class="m-auto w-[min(32rem,calc(100%-2rem))] rounded-xl border border-gray-300 bg-white p-6 text-gray-900 shadow-lg backdrop:bg-black/50"
    @cancel="onCancel"
  >
    <h2 :id="titleId" class="text-lg font-semibold">{{ title }}</h2>

    <div class="mt-3 space-y-3 text-sm text-gray-800">
      <slot />
    </div>

    <div class="mt-6 flex flex-col-reverse gap-3 sm:flex-row sm:justify-end">
      <button
        type="button"
        :data-testid="`${testid}-cancel`"
        :disabled="loading"
        class="inline-flex min-h-11 items-center justify-center rounded-md border border-gray-400 bg-white px-4 py-2 text-sm font-medium text-gray-900 hover:bg-gray-100 focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-blue-700 disabled:cursor-not-allowed disabled:opacity-60"
        @click="onCancel()"
      >
        {{ cancelLabel }}
      </button>
      <button
        type="button"
        :data-testid="`${testid}-confirm`"
        :disabled="loading"
        :aria-busy="loading"
        class="inline-flex min-h-11 items-center justify-center rounded-md px-4 py-2 text-sm font-medium text-white focus-visible:outline-2 focus-visible:outline-offset-2 disabled:cursor-not-allowed disabled:bg-slate-400 disabled:text-slate-950"
        :class="
          danger
            ? 'bg-red-700 hover:bg-red-800 focus-visible:outline-red-700'
            : 'bg-blue-700 hover:bg-blue-800 focus-visible:outline-blue-700'
        "
        @click="emit('confirm')"
      >
        {{ loading ? 'Bezig...' : confirmLabel }}
      </button>
    </div>
  </dialog>
</template>
