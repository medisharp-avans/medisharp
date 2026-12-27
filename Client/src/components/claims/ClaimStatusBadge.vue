<script setup lang="ts">
// Coloured badge with the Dutch name of a claim status. Claims to review also get a warning icon.
import { HugeiconsIcon } from '@hugeicons/vue'
import { AlertCircleIcon } from '@hugeicons/core-free-icons'
import StatusBadge from '@/components/elements/StatusBadge.vue'
import { ClaimStatus, claimStatusClasses, claimStatusLabels } from '@/types/claim'

defineProps<{ status: ClaimStatus }>()
</script>

<template>
  <StatusBadge :tone="claimStatusClasses[status]">
    <HugeiconsIcon
      v-if="status === ClaimStatus.ToReview"
      :icon="AlertCircleIcon"
      class="w-4 h-4"
      aria-hidden="true"
    />
    {{ claimStatusLabels[status] }}
  </StatusBadge>
</template>
