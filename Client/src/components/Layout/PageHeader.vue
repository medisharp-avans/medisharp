<script setup lang="ts">
// The top of every page: the one h1 of the page and a short explanation below it.
// The section around it points at the title with aria-labelledby (titleId). Extra content under the
// explanation (for example a notice) goes in the default slot; a badge next to the title in the badge slot.
defineProps<{
  title: string
  /** Id of the h1, for the aria-labelledby of the section around the header. */
  titleId: string
  description?: string
}>()
</script>

<template>
  <header class="space-y-2">
    <div class="flex flex-wrap items-center gap-3">
      <h1 :id="titleId" class="text-2xl leading-tight font-semibold sm:text-3xl">{{ title }}</h1>
      <slot name="badge" />
    </div>
    <p v-if="description" class="max-w-2xl leading-6 text-gray-600">{{ description }}</p>
    <slot />
  </header>
</template>
