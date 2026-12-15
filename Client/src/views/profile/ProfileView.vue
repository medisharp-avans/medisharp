<script lang="ts" setup>
import { useAuthStore } from '@/stores/auth'
import ContentCard from '@/components/Layout/ContentCard.vue'
import CalendarSyncView from './CalendarSyncView.vue'
import { Feature, isFeatureEnabled } from '@/features'

const authStore = useAuthStore()
</script>

<template>
  <div class="mx-auto w-full max-w-2xl px-6 py-8">
    <ContentCard max-width="4xl">
      <template #title>Profiel</template>
      <template #description
        >Beheer hier je persoonlijke instellingen en profiel informatie</template
      >
    </ContentCard>

    <div
      v-if="authStore.user?.role === 'Specialist' && isFeatureEnabled(Feature.CalendarSync)"
      class="mt-6"
    >
      <ContentCard max-width="4xl">
        <template #title>Agenda koppeling</template>
        <template #description> Koppel je persoonlijke agenda aan het systeem </template>
        <CalendarSyncView />
      </ContentCard>
    </div>
  </div>
</template>
