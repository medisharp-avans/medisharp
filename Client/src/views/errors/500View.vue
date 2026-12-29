<script setup lang="ts">
import { computed, onBeforeUnmount, onMounted, ref } from 'vue'
import { useRoute, useRouter } from 'vue-router'
import ErrorTemplate from './ErrorTemplate.vue'
import { isServerReachable } from '@/services/serverStatus'

const POLL_INTERVAL_MS = 5000

const route = useRoute()
const router = useRouter()

const checking = ref(false)
const stillDown = ref(false)
let timer: ReturnType<typeof setInterval> | undefined

/** The page the user came from, as long as it is an internal path. */
const target = computed(() => {
  const redirect = route.query.redirect
  if (typeof redirect === 'string' && redirect.startsWith('/') && !redirect.startsWith('//')) {
    return redirect
  }
  return '/'
})

/** Goes back to the page the user came from once the server answers again. */
async function retry(): Promise<void> {
  if (checking.value) return

  checking.value = true
  const reachable = await isServerReachable()
  checking.value = false

  stillDown.value = !reachable
  if (reachable) await router.replace(target.value)
}

onMounted(() => {
  void retry()
  timer = setInterval(() => void retry(), POLL_INTERVAL_MS)
})

onBeforeUnmount(() => clearInterval(timer))
</script>

<template>
  <ErrorTemplate>
    <template #title> 500 - Interne Serverfout </template>
    <p>Er is aan onze kant iets misgegaan. We werken aan een oplossing!</p>
    <p class="mt-3 text-sm" role="status" data-testid="server-status">
      {{
        stillDown
          ? 'De server is nog niet bereikbaar. We proberen het automatisch opnieuw.'
          : 'We controleren of de server weer bereikbaar is...'
      }}
    </p>
    <template #actions>
      <button
        type="button"
        class="inline-flex items-center justify-center px-5 py-3 bg-blue-600 hover:bg-blue-700 text-white font-medium text-sm rounded-xl transition-all focus:outline-none focus-visible:ring-2 focus-visible:ring-blue-500 focus-visible:ring-offset-2 shadow-sm disabled:opacity-60"
        :disabled="checking"
        data-testid="return-to-home"
        @click="retry"
      >
        {{ checking ? 'Bezig met controleren...' : 'Opnieuw proberen' }}
      </button>
    </template>
  </ErrorTemplate>
</template>
