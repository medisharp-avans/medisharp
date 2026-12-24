<script setup lang="ts" generic="T extends string">
// A short row of buttons of which exactly one is selected, for switching between views of the same data.
// Each option can carry its own data-testid for the tests.
defineProps<{
  options: { value: T; label: string; testid?: string }[]
  /** Accessible name of the group, for example "Weergave". */
  label: string
}>()

const model = defineModel<T>({ required: true })
</script>

<template>
  <div
    role="group"
    :aria-label="label"
    class="inline-flex max-w-full flex-wrap rounded-xl border border-gray-300 bg-white p-1 shadow-xs"
  >
    <button
      v-for="option in options"
      :key="option.value"
      type="button"
      :aria-pressed="model === option.value"
      :data-testid="option.testid"
      class="min-h-9 cursor-pointer rounded-lg px-3.5 py-1.5 text-sm font-medium transition-colors focus:outline-none focus-visible:ring-2 focus-visible:ring-blue-600 focus-visible:ring-offset-1"
      :class="
        model === option.value
          ? 'bg-blue-100 text-blue-900 ring-1 ring-inset ring-blue-500'
          : 'text-gray-700 hover:bg-gray-100'
      "
      @click="model = option.value"
    >
      {{ option.label }}
    </button>
  </div>
</template>
