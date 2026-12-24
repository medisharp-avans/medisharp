<script setup lang="ts">
import { computed, ref, watch } from 'vue'
import { useCreate } from '@/composables/api/useCreate'
import { useDelete } from '@/composables/api/useDelete'
import { useFetch } from '@/composables/api/useFetch'
import { useToastOnChange } from '@/composables/general/useToastOnChange'
import type { ConnectIcalRequest, ConnectIcalResponse, CalendarStatus } from '@/types/calendar'
import BaseButton from '@/components/elements/BaseButton.vue'
import BaseInput from '@/components/elements/BaseInput.vue'
import PrimaryButton from '@/components/elements/PrimaryButton.vue'
import { HugeiconsIcon } from '@hugeicons/vue'
import { AlertCircleIcon, CheckmarkCircle02Icon } from '@hugeicons/core-free-icons'

// Bestaat er al een koppeling?
const { data: status, loading: isLoadingStatus } = useFetch<CalendarStatus>('calendar/status')

const isConnected = ref(false)

watch(
  status,
  (value) => {
    if (value) isConnected.value = value.connected
  },
  { immediate: true },
)

const {
  create: connectIcal,
  loading: isSubmitting,
  error: submitError,
} = useCreate<ConnectIcalResponse, ConnectIcalRequest>('calendar/connect', {
  skipErrorRedirect: true,
})

const {
  deleteItem: disconnectIcal,
  loading: isDisconnecting,
  error: disconnectError,
} = useDelete('calendar/disconnect', {
  skipErrorRedirect: true,
})

const icalUrl = ref<string>('')
const successMessage = ref<string>('')
// A problem with the link belongs to the iCal field and stays next to it; the other messages are toasts.
useToastOnChange(disconnectError, 'error', { testId: 'message' })
useToastOnChange(successMessage, 'success', { testId: 'message' })

// The link must be an address the server can fetch: the server also accepts webcal:// and turns it into https://.
const linkProblem = 'Vul een geldige link in, bijvoorbeeld https://calendar.google.com/…'
function validateUrl(value: string): string | null {
  const text = value.trim()
  if (!text) return 'Vul de iCal-link in.'
  try {
    const url = new URL(text)
    return ['https:', 'http:', 'webcal:'].includes(url.protocol) && url.hostname.includes('.')
      ? null
      : linkProblem
  } catch {
    return linkProblem
  }
}

// What the user sees under the field: a problem with the link itself (found right away), or the answer
// of the server to the link that was sent. Typing again removes the answer of the server.
const urlProblem = ref<string | null>(null)
const serverAnswerShown = ref(false)
const urlError = computed(
  () => urlProblem.value ?? (serverAnswerShown.value ? submitError.value : null) ?? undefined,
)

function checkUrl() {
  if (icalUrl.value.trim()) urlProblem.value = validateUrl(icalUrl.value)
}

watch(icalUrl, () => {
  serverAnswerShown.value = false
  if (urlProblem.value) urlProblem.value = validateUrl(icalUrl.value)
})

async function handleConnect(): Promise<void> {
  const trimmedUrl = icalUrl.value.trim()
  urlProblem.value = validateUrl(trimmedUrl)
  if (urlProblem.value) return

  successMessage.value = ''

  const result = await connectIcal({
    icalUrl: trimmedUrl,
  })
  serverAnswerShown.value = Boolean(result.error)

  if (!result.error && result.data) {
    successMessage.value = result.data.message || 'Agenda gekoppeld en gesynchroniseerd.'
    icalUrl.value = ''
    isConnected.value = true
  }
}

async function handleDisconnect(): Promise<void> {
  successMessage.value = ''

  const result = await disconnectIcal()

  if (!result.error) {
    successMessage.value = 'Agenda ontkoppeld en alle gegevens verwijderd.'
    isConnected.value = false
  }
}
</script>

<template>
  <div class="mt-5 max-w-xl space-y-4" data-testid="ical-section">
    <div
      class="flex gap-3 rounded-xl border border-amber-300 bg-amber-50 p-4 text-amber-900"
      data-testid="ical-privacy-warning"
    >
      <HugeiconsIcon :icon="AlertCircleIcon" class="mt-0.5 h-5 w-5 shrink-0" aria-hidden="true" />
      <p class="text-sm leading-6">
        Met het delen van deze iCal/ICS-link geef je het systeem toegang om in je persoonlijke
        agenda te kijken, inclusief mogelijke persoonlijke gegevens. Je kunt de agenda altijd weer
        ontkoppelen en de verkregen gegevens laten verwijderen.
      </p>
    </div>

    <p v-if="isLoadingStatus" class="text-gray-700">Status ophalen...</p>

    <!-- Gekoppeld -->
    <div v-else-if="isConnected" class="space-y-3">
      <p class="flex items-center gap-2 font-medium text-gray-900" data-testid="ical-connected">
        <HugeiconsIcon
          :icon="CheckmarkCircle02Icon"
          class="h-5 w-5 text-green-700"
          aria-hidden="true"
        />
        Je agenda is gekoppeld.
      </p>
      <BaseButton
        variant="secondary"
        data-testid="ical-disconnect"
        :disabled="isDisconnecting"
        @click="handleDisconnect"
      >
        {{ isDisconnecting ? 'Ontkoppelen...' : 'Ontkoppelen' }}
      </BaseButton>
    </div>

    <!-- Niet gekoppeld -->
    <form v-else class="space-y-3" novalidate @submit.prevent="handleConnect">
      <BaseInput
        id="ical-url"
        v-model="icalUrl"
        label="iCal-link"
        type="url"
        required
        placeholder="https://calendar.google.com/calendar/ical/…"
        hint="Plak de geheime iCal/ICS-link van je Google-, Outlook- of Apple-agenda."
        :disabled="isSubmitting"
        :error="urlError"
        @focusout="checkUrl"
      />
      <PrimaryButton
        data-testid="ical-submit"
        :loading="isSubmitting"
        loading-label="Koppelen..."
        :disabled="!icalUrl.trim()"
      >
        Koppelen
      </PrimaryButton>
    </form>
  </div>
</template>
