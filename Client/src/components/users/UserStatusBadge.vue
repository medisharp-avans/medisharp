<script setup lang="ts">
import { computed } from 'vue'
import type { UserAccount } from '@/types/user'

const props = defineProps<{ user: Pick<UserAccount, 'isActive' | 'isLockedOut'> }>()

const status = computed(() => {
  if (!props.user.isActive)
    return { label: 'Gedeactiveerd', classes: 'bg-gray-100 text-gray-800 border-gray-300' }
  if (props.user.isLockedOut)
    return { label: 'Geblokkeerd', classes: 'bg-amber-100 text-amber-900 border-amber-300' }
  return { label: 'Actief', classes: 'bg-green-100 text-green-900 border-green-200' }
})
</script>

<template>
  <span
    class="inline-flex items-center rounded-full border px-2.5 py-0.5 text-xs font-medium whitespace-nowrap"
    :class="status.classes"
  >
    {{ status.label }}
  </span>
</template>
