<script setup lang="ts">
// Coloured pill with a status or label, used in tables and lists. The caller picks the colours with
// `tone` (Tailwind classes, for example from a `...StatusClasses` map). Text and an optional icon go in the slot.
// Attributes such as data-testid end up on the <span>.
withDefaults(
  defineProps<{
    /** Colour classes (background, text and border). */
    tone?: string
    /** Let long text wrap instead of staying on one line. */
    wrap?: boolean
  }>(),
  { tone: 'bg-gray-100 text-gray-800 border-gray-200', wrap: false },
)
</script>

<template>
  <span
    class="inline-flex items-center gap-1 rounded-full border px-2 py-1 text-xs font-semibold"
    :class="[wrap ? 'whitespace-normal' : 'whitespace-nowrap', tone]"
  >
    <slot />
  </span>
</template>
