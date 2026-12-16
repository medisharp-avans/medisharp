<script setup lang="ts" generic="T extends string | number">
import FormField from './FormField.vue'

// Attributen zoals data-testid en disabled komen op de <select> terecht.
defineOptions({ inheritAttrs: false })

const props = defineProps<{
  id: string
  label: string
  modelValue: T | ''
  options: { value: T; label: string }[]
  placeholder?: string
  /** Text of a selectable first option with value '', e.g. "Alle statussen". */
  emptyLabel?: string
  hint?: string
  error?: string
  optional?: boolean
  required?: boolean
}>()

const emit = defineEmits<{ 'update:modelValue': [value: T | ''] }>()

function onChange(event: Event) {
  const raw = (event.target as HTMLSelectElement).value
  const match = props.options.find((option) => String(option.value) === raw)
  emit('update:modelValue', match ? match.value : '')
}
</script>

<template>
  <FormField
    :id="id"
    :label="label"
    :hint="hint"
    :error="error"
    :optional="optional"
    v-slot="{ id: fieldId, describedBy, invalid }"
  >
    <select
      v-bind="$attrs"
      :id="fieldId"
      :value="modelValue"
      :required="required"
      :aria-describedby="describedBy"
      :aria-invalid="invalid || undefined"
      class="mt-1 w-full cursor-pointer rounded-md border bg-white px-3 py-2 aria-[invalid=true]:border-red-600 disabled:cursor-not-allowed disabled:bg-gray-100 disabled:text-gray-500"
      @change="onChange"
    >
      <option v-if="emptyLabel" value="">{{ emptyLabel }}</option>
      <option v-if="placeholder" value="" disabled>{{ placeholder }}</option>
      <option v-for="option in options" :key="option.value" :value="option.value">
        {{ option.label }}
      </option>
    </select>
  </FormField>
</template>
