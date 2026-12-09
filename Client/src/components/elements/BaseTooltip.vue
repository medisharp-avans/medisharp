<script setup lang="ts">
// Shows a short explanation above the content on hover and keyboard focus, for example why a
// button is disabled. A disabled button cannot get focus itself, so the wrapper takes focus
// while there is a text. Without a text, only the content is shown.
// On small screens the content can sit anywhere in a row of buttons, so the tooltip spans the width
// of the nearest positioned parent (e.g. SelectionBar) and never sticks out of the screen.
// From sm up it opens to the left of the content, which sits on the right there.
const props = defineProps<{
  /** Text of the tooltip; empty or null shows no tooltip. */
  text?: string | null
  /** Id of the tooltip, so the content can refer to it with aria-describedby. */
  id: string
}>()
</script>

<template>
  <span
    class="group sm:relative inline-flex focus:outline-none focus-visible:ring-2 focus-visible:ring-blue-600 focus-visible:ring-offset-2 rounded-xl"
    :tabindex="props.text ? 0 : undefined"
    :aria-describedby="props.text ? props.id : undefined"
  >
    <slot />
    <span
      v-if="props.text"
      :id="props.id"
      role="tooltip"
      class="pointer-events-none absolute inset-x-0 sm:left-auto sm:right-0 bottom-full z-10 mb-2 sm:w-max sm:max-w-72 rounded-xl border border-gray-200 bg-white px-3 py-2 text-left text-sm text-gray-900 opacity-0 shadow-lg transition-opacity group-hover:opacity-100 group-focus-within:opacity-100"
      data-testid="tooltip"
    >
      {{ props.text }}
    </span>
  </span>
</template>
