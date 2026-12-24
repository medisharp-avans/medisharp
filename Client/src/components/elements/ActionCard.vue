<script setup lang="ts">
// Large clickable card that leads to another page: an icon (slot), a short link text and a description.
// The link text stays short (end-to-end tests find the links by their text);
// the stretched link (after:absolute) makes the whole card clickable.
// In a two-column grid a lone card takes the full width (sm:only:col-span-2); two cards share the row.
import { useId } from 'vue'
import { RouterLink, type RouteLocationRaw } from 'vue-router'

defineProps<{ to: RouteLocationRaw; title: string; description: string }>()

const descriptionId = useId()
</script>

<template>
  <article
    class="relative flex gap-4 sm:only:col-span-2 rounded-2xl border border-gray-200 bg-white p-5 shadow-xs transition hover:border-blue-300 hover:shadow-md has-[a:focus-visible]:ring-2 has-[a:focus-visible]:ring-blue-600 has-[a:focus-visible]:ring-offset-2 sm:p-6"
  >
    <span
      class="flex size-11 shrink-0 items-center justify-center rounded-xl bg-blue-50 text-blue-700"
      aria-hidden="true"
    >
      <slot name="icon" />
    </span>
    <div class="min-w-0 space-y-1">
      <RouterLink
        :to="to"
        class="text-lg font-semibold text-gray-900 after:absolute after:inset-0 after:rounded-2xl focus:outline-none"
        :aria-describedby="descriptionId"
      >
        {{ title }}
      </RouterLink>
      <p :id="descriptionId" class="text-sm leading-5 text-gray-600">{{ description }}</p>
    </div>
  </article>
</template>
