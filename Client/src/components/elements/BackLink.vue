<script setup lang="ts">
// "Terug naar ..." button above a sub page. It is a link to the parent page, styled as a secondary button.
import { RouterLink, type RouteLocationRaw } from 'vue-router'
import { HugeiconsIcon } from '@hugeicons/vue'
import { ArrowLeft01Icon } from '@hugeicons/core-free-icons'

defineProps<{ to: RouteLocationRaw }>()
</script>

<template>
  <RouterLink
    :to="to"
    class="inline-flex min-h-11 items-center gap-2 rounded-xl border border-gray-300 bg-white px-4 py-2 text-sm font-medium text-gray-900 shadow-xs transition-colors hover:border-blue-300 hover:bg-blue-50 hover:text-blue-900 focus:outline-none focus-visible:ring-2 focus-visible:ring-blue-700 focus-visible:ring-offset-2"
  >
    <HugeiconsIcon :icon="ArrowLeft01Icon" class="w-5 h-5" aria-hidden="true" />
    <slot />
  </RouterLink>
</template>
