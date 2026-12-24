<script setup lang="ts">
// Date picker with "previous day" and "next day" buttons, for the day table of a specialist.
// The parent loads the appointments: it listens to @previous, @next and @change.
import { HugeiconsIcon } from '@hugeicons/vue'
import { ArrowLeft01Icon, ArrowRight01Icon } from '@hugeicons/core-free-icons'
import BaseButton from '@/components/elements/BaseButton.vue'
import BaseInput from '@/components/elements/BaseInput.vue'
import { formatDate } from '@/utils/dateFormat'

const date = defineModel<string>({ required: true })

defineEmits<{ previous: []; next: []; change: [] }>()
</script>

<template>
  <div class="space-y-2">
    <div class="grid max-w-md grid-cols-[auto_minmax(0,1fr)_auto] items-end gap-2">
      <BaseButton
        variant="secondary"
        aria-label="Vorige dag"
        class="min-h-11 min-w-11 px-3"
        data-testid="appointments-previous-day"
        @click="$emit('previous')"
      >
        <HugeiconsIcon :icon="ArrowLeft01Icon" class="w-5 h-5" aria-hidden="true" />
      </BaseButton>

      <BaseInput
        v-model="date"
        label="Datum"
        type="date"
        data-testid="appointments-date"
        required
        @change="$emit('change')"
      />

      <BaseButton
        variant="secondary"
        aria-label="Volgende dag"
        class="min-h-11 min-w-11 px-3"
        data-testid="appointments-next-day"
        @click="$emit('next')"
      >
        <HugeiconsIcon :icon="ArrowRight01Icon" class="w-5 h-5" aria-hidden="true" />
      </BaseButton>
    </div>

    <p class="text-sm text-gray-700">
      Afspraken op
      <time :datetime="date" data-testid="appointments-selected-date">{{ formatDate(date) }}</time>
    </p>
  </div>
</template>
