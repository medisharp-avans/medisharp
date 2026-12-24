<script setup lang="ts">
import { computed } from 'vue'

const props = defineProps<{
  id: string
  label: string
  optional?: boolean
  hint?: string
  error?: string
}>()

defineSlots<{
  default(props: { id: string; describedBy?: string; invalid: boolean }): unknown
}>()

const hintId = computed(() => (props.hint ? `${props.id}-hint` : undefined))
const errorId = computed(() => (props.error ? `${props.id}-error` : undefined))
const describedBy = computed(
  () => [hintId.value, errorId.value].filter(Boolean).join(' ') || undefined,
)
</script>

<template>
  <div>
    <label :for="id" class="block text-sm font-medium">
      {{ label }}
      <span v-if="optional" class="font-normal text-gray-600">(optioneel)</span>
    </label>

    <p v-if="hint" :id="hintId" class="mt-0.5 text-sm text-gray-600">
      {{ hint }}
    </p>

    <slot v-bind="{ id, describedBy, invalid: !!error }" />
    <p v-if="error" :id="errorId" role="alert" class="mt-0.5 text-base text-red-700">{{ error }}</p>
  </div>
</template>
