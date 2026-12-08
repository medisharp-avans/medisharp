<script setup lang="ts">
import BaseButton from './BaseButton.vue'

withDefaults(
  defineProps<{
    type?: 'submit' | 'button' | 'reset'
    loading?: boolean
    loadingLabel?: string
    disabled?: boolean
  }>(),
  {
    type: 'submit',
    loading: false,
    loadingLabel: 'Bezig...',
    disabled: false,
  },
)
</script>

<template>
  <BaseButton :type="type" :disabled="disabled || loading">
    <span v-if="$slots.icon" class="shrink-0" aria-hidden="true">
      <slot name="icon" />
    </span>

    <template v-if="loading">
      {{ loadingLabel }}
    </template>
    <slot v-else>Opslaan</slot>
  </BaseButton>
</template>
