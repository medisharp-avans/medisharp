<script setup lang="ts">
// Algemene knop. variant bepaalt de kleur: primary (hoofdactie), secondary (alternatief),
// danger (verwijderen e.d.). size: md (standaard) of sm voor een knop in een lijst of kaart.
// Tekst via de default slot.
const props = withDefaults(
  defineProps<{
    variant?: 'primary' | 'secondary' | 'danger'
    size?: 'md' | 'sm'
    type?: 'button' | 'submit' | 'reset'
    disabled?: boolean
    ariaLabel?: string
  }>(),
  {
    variant: 'primary',
    size: 'md',
    type: 'button',
    disabled: false,
    ariaLabel: undefined,
  },
)

const sizeClasses = {
  md: 'px-5 py-3 text-sm',
  sm: 'min-h-9 px-3 py-1.5 text-xs',
}

const variantClasses = {
  primary:
    'bg-blue-600 hover:bg-blue-700 disabled:bg-blue-300 text-white focus-visible:ring-blue-500',
  secondary:
    'bg-white hover:bg-blue-50 hover:text-blue-900 hover:border-blue-300 disabled:bg-gray-100 disabled:text-gray-500 text-gray-900 border border-gray-300 focus-visible:ring-blue-700',
  // Soft red: the label (red-800 on red-50, 7.7:1) carries the meaning, so the button stays calm.
  danger:
    'bg-red-50 hover:bg-red-100 hover:border-red-400 disabled:bg-gray-100 disabled:text-gray-500 disabled:border-gray-300 text-red-800 border border-red-300 focus-visible:ring-red-500',
}
</script>

<template>
  <button
    :type="props.type"
    :disabled="props.disabled"
    :class="[
      'inline-flex items-center justify-center gap-2 font-medium rounded-xl transition-all shadow-sm cursor-pointer disabled:cursor-not-allowed focus:outline-none focus-visible:ring-2 focus-visible:ring-offset-2',
      sizeClasses[props.size],
      variantClasses[props.variant],
    ]"
    :aria-label="props.ariaLabel"
  >
    <slot></slot>
  </button>
</template>
