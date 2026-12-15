<script setup lang="ts">
import { computed } from 'vue'
import FormField from './FormField.vue'

// Attributen zoals data-testid komen op de <textarea> terecht.
defineOptions({ inheritAttrs: false })

const props = withDefaults(
  defineProps<{
    id: string
    label: string
    modelValue: string
    hint?: string
    error?: string
    optional?: boolean
    required?: boolean
    rows?: number
    maxlength?: number
  }>(),
  { rows: 3 },
)

const emit = defineEmits<{ 'update:modelValue': [value: string] }>()
const fieldHint = computed(() => {
  const count = props.maxlength
    ? `${props.modelValue.length} / ${props.maxlength} tekens`
    : undefined
  return [props.hint, count].filter(Boolean).join(' · ') || undefined
})
</script>

<template>
  <FormField
    :id="id"
    :label="label"
    :hint="fieldHint"
    :error="error"
    :optional="optional"
    v-slot="{ id: fieldId, describedBy, invalid }"
  >
    <textarea
      v-bind="$attrs"
      :id="fieldId"
      :value="modelValue"
      :rows="rows"
      :maxlength="maxlength"
      :required="required"
      :aria-describedby="describedBy"
      :aria-invalid="invalid || undefined"
      class="mt-1 w-full rounded-md border bg-white px-3 py-2 aria-[invalid=true]:border-red-600"
      @input="emit('update:modelValue', ($event.target as HTMLTextAreaElement).value)"
    />
  </FormField>
</template>
