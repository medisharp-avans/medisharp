<script setup lang="ts">
const props = withDefaults(
  defineProps<{
    maxWidth?: 'md' | 'lg' | 'xl' | '2xl' | '4xl' | '6xl' | '7xl' | '8xl'
  }>(),
  {
    maxWidth: '2xl',
  },
)

const widthClasses: Record<NonNullable<typeof props.maxWidth>, string> = {
  md: 'max-w-md',
  lg: 'max-w-lg',
  xl: 'max-w-xl',
  '2xl': 'max-w-2xl',
  '4xl': 'max-w-4xl',
  '6xl': 'max-w-6xl',
  '7xl': 'max-w-7xl',
  '8xl': 'max-w-[90rem]',
}
</script>

<template>
  <div class="mx-auto my-6 w-full px-4 sm:my-8 sm:px-6" :class="widthClasses[props.maxWidth]">
    <section
      class="w-full rounded-none border-0 border-gray-200 bg-gray-100 p-4 text-gray-900 shadow-xs sm:rounded-xl sm:border sm:p-8"
    >
      <div class="mb-5 border-b border-gray-200 pb-4">
        <h2 class="text-lg font-semibold text-gray-900">
          <slot name="title"></slot>
        </h2>
        <p class="mt-1 text-sm text-gray-700">
          <slot name="description"></slot>
        </p>
      </div>

      <div>
        <slot></slot>
      </div>
    </section>
  </div>
</template>
