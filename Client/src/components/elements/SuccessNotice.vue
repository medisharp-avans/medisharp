<script setup lang="ts">
// Green confirmation block with a check mark.
</script>

<template>
  <div
    role="status"
    class="flex items-start gap-3 rounded-xl border border-green-700 bg-green-50 p-5 text-green-900"
  >
    <svg
      viewBox="0 0 24 24"
      fill="none"
      stroke="currentColor"
      stroke-width="2"
      class="mt-0.5 size-5 shrink-0"
      aria-hidden="true"
    >
      <path stroke-linecap="round" stroke-linejoin="round" d="M5 13l4 4L19 7" />
    </svg>
    <div>
      <slot />
    </div>
  </div>
</template>
