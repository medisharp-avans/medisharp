<script setup lang="ts">
import { computed } from 'vue'
import BaseButton from '@/components/elements/BaseButton.vue'

const props = withDefaults(
  defineProps<{
    itemKey: string | number
    expanded: boolean
    expandLabel?: string
    collapseLabel?: string
  }>(),
  {
    expandLabel: 'Details tonen',
    collapseLabel: 'Details verbergen',
  },
)

const emit = defineEmits<{
  toggle: [key: string | number]
}>()

const panelId = computed(() => `expandable-panel-${String(props.itemKey)}`)
const triggerId = computed(() => `expandable-trigger-${String(props.itemKey)}`)
</script>

<template>
  <article class="overflow-hidden rounded-xl border border-gray-300 bg-white shadow-xs">
    <div
      class="flex flex-col justify-between gap-3 px-4 py-3.5 sm:flex-row sm:items-center sm:px-5"
    >
      <div class="min-w-0 flex-1">
        <slot name="summary" :expanded="expanded"></slot>
      </div>

      <div class="flex shrink-0 items-center justify-end gap-2">
        <slot name="badge" :expanded="expanded"></slot>

        <BaseButton
          :id="triggerId"
          type="button"
          variant="secondary"
          :aria-expanded="expanded"
          :aria-controls="panelId"
          @click="emit('toggle', itemKey)"
        >
          <span>{{ expanded ? collapseLabel : expandLabel }}</span>
          <span aria-hidden="true" class="font-bold">{{ expanded ? '−' : '+' }}</span>
        </BaseButton>
      </div>
    </div>

    <div
      v-show="expanded"
      :id="panelId"
      role="region"
      :aria-labelledby="triggerId"
      class="border-t border-gray-200 bg-gray-50 px-4 py-4 text-sm text-gray-900 sm:px-5"
    >
      <slot name="details" :expanded="expanded"></slot>
    </div>
  </article>
</template>
