<script setup lang="ts">
// Square icon button that clears the search box, filters and sorting of an overview.
// Attributes such as data-testid and @click end up on the <button>.
import { HugeiconsIcon } from '@hugeicons/vue'
import { FilterRemoveIcon } from '@hugeicons/core-free-icons'

withDefaults(
  defineProps<{
    /** Tooltip and accessible name, for example "Zoeken, statusfilter en sortering wissen". */
    label?: string
    disabled?: boolean
  }>(),
  { label: 'Zoeken, filters en sortering wissen', disabled: false },
)
</script>

<template>
  <button
    type="button"
    :disabled="disabled"
    class="inline-flex h-10 w-10 shrink-0 items-center justify-center rounded-xl border border-gray-300 bg-white text-gray-700 hover:bg-gray-100 cursor-pointer focus:outline-none focus-visible:ring-2 focus-visible:ring-blue-600 disabled:cursor-not-allowed disabled:opacity-40 disabled:hover:bg-white"
    :title="label"
    :aria-label="label"
  >
    <HugeiconsIcon :icon="FilterRemoveIcon" class="w-5 h-5" aria-hidden="true" />
  </button>
</template>
