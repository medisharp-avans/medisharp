<script setup lang="ts">
import { computed } from 'vue'
import BaseField from './BaseField.vue'

/**
 * Multi-line text field for use with v-model.
 * With `maxlength` it shows a counter, so the user can see how much room is left.
 *
 * @example
 * <BaseTextarea v-model="values.note" label="Notitie" :maxlength="200" :error="errors.note" />
 */

// Extra attributes (rows, placeholder, ...) belong on the <textarea>, not on the outer wrapper.
defineOptions({ inheritAttrs: false })

const props = defineProps<{
  /** Visible text above the field. */
  label: string
  /** HTML id of the textarea. Generated automatically when left out. */
  id?: string
  /** Validation message shown below the field. */
  error?: string
  hint?: string
  /** Maximum number of characters. Also turns on the character counter. */
  maxlength?: number
}>()

// The text of the field, connected to the parent through v-model.
const model = defineModel<string>({ required: true })

// Passed to BaseField as hint, which also links it to the textarea for screen readers.
const characterCount = computed(() =>
  props.maxlength ? `${model.value.length} / ${props.maxlength} tekens` : undefined,
)
const fieldHint = computed(() => [props.hint, characterCount.value].filter(Boolean).join(' · '))
</script>

<template>
  <BaseField
    :id="id"
    v-slot="{ controlAttrs, controlClass }"
    :label="label"
    :error="error"
    :hint="fieldHint"
  >
    <!-- $attrs comes last, so the parent can override defaults such as rows. -->
    <textarea
      v-model="model"
      rows="4"
      :maxlength="maxlength"
      v-bind="{ ...controlAttrs, ...$attrs }"
      :class="[controlClass, 'px-3.5 py-2.5 text-gray-900 placeholder:text-gray-600']"
    ></textarea>
  </BaseField>
</template>
