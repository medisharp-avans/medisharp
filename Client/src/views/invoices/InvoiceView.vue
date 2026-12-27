<script setup lang="ts">
import { isAxiosError } from 'axios'
import { nextTick, onMounted, ref } from 'vue'
import BaseButton from '@/components/elements/BaseButton.vue'
import ConfirmDialog from '@/components/elements/ConfirmDialog.vue'
import PaginationControls from '@/components/elements/PaginationControls.vue'
import { messageOf } from '@/composables/api/types'
import { invoiceService, type InvoiceDraft } from '@/services/invoiceService'
import { formatAmount } from '@/utils/numberformat'

const reasons: Record<InvoiceDraft['reason'], string> = {
  NoInsurer: 'Geen zorgverzekeraar',
  LateCancellation: 'Te laat geannuleerd',
  NotReimbursed: 'Niet volledig vergoed',
}

const invoices = ref<InvoiceDraft[]>([])
const selected = ref<InvoiceDraft | null>(null)
const heading = ref<HTMLHeadingElement | null>(null)
const page = ref(1)
const totalPages = ref(0)
const loading = ref(false)
const sending = ref(false)
const loadError = ref('')
const sendError = ref('')
const success = ref('')

async function loadDrafts(nextPage = page.value) {
  loading.value = true
  loadError.value = ''
  try {
    const result = await invoiceService.getDrafts(nextPage)
    invoices.value = result.items
    page.value = result.page
    totalPages.value = result.totalPages
  } catch {
    loadError.value = 'De patiëntnota’s konden niet worden geladen.'
  } finally {
    loading.value = false
  }
}

async function sendInvoice() {
  const invoice = selected.value
  if (!invoice?.recipientEmail || sending.value) return

  success.value = ''
  sendError.value = ''
  sending.value = true
  try {
    await invoiceService.send(invoice.id, invoice.recipientEmail)
    success.value = 'De nota is per e-mail verstuurd.'
  } catch (error) {
    sendError.value = isAxiosError(error) && !error.response
      ? 'De verzending kon niet worden bevestigd. Controleer het overzicht voordat je het opnieuw probeert.'
      : messageOf(error)
  } finally {
    sending.value = false
    selected.value = null
  }
  await loadDrafts()
  await nextTick()
  heading.value?.focus()
}

onMounted(() => loadDrafts())
</script>

<template>
  <section class="mx-auto max-w-5xl space-y-5 p-2 text-gray-900 sm:p-6" aria-labelledby="invoice-title">
    <h1 id="invoice-title" ref="heading" tabindex="-1" class="text-2xl font-semibold">Patiëntnota’s</h1>
    <p v-if="success" role="status" class="text-green-800">{{ success }}</p>
    <p v-if="sendError" role="alert" class="text-red-700">{{ sendError }}</p>
    <p v-if="loading" role="status">Nota’s laden…</p>
    <div v-else-if="loadError" class="space-y-3">
      <p role="alert" class="text-red-700">{{ loadError }}</p>
      <BaseButton variant="secondary" @click="loadDrafts()">Opnieuw laden</BaseButton>
    </div>
    <p v-else-if="invoices.length === 0" class="rounded-xl border border-gray-200 bg-white p-5">
      Er staan geen patiëntnota’s klaar.
    </p>
    <ul v-else class="divide-y divide-gray-200 rounded-xl border border-gray-200 bg-white">
      <li v-for="invoice in invoices" :key="invoice.id" class="flex flex-col gap-3 p-4 sm:flex-row sm:items-center sm:justify-between">
        <div class="min-w-0">
          <h2 class="break-words font-semibold">{{ invoice.patientName }}</h2>
          <p class="text-sm text-gray-700">{{ reasons[invoice.reason] }} · {{ formatAmount(invoice.amount) }}</p>
          <p v-if="invoice.status === 'Sending'" class="mt-1 text-sm text-gray-700">
            Verzending bezig of nog niet bevestigd.
          </p>
          <p v-else-if="!invoice.recipientEmail" class="mt-1 text-sm text-gray-700">
            E-mailadres van de patiënt ontbreekt.
          </p>
        </div>
        <BaseButton
          v-if="invoice.status === 'Draft' && invoice.recipientEmail"
          variant="secondary"
          :disabled="sending"
          @click="selected = invoice"
        >Verstuur nota</BaseButton>
      </li>
    </ul>
    <PaginationControls
      v-if="!loadError"
      :page="page"
      :total-pages="totalPages"
      :loading="loading || sending"
      @update:page="loadDrafts"
    />

    <ConfirmDialog
      :open="selected !== null"
      title="Nota per e-mail versturen"
      confirm-label="Bevestig verzending"
      :loading="sending"
      @cancel="selected = null"
      @confirm="sendInvoice"
    >
      <dl v-if="selected" class="grid grid-cols-[auto_1fr] gap-x-4 gap-y-2">
        <dt class="font-medium">Patiënt</dt>
        <dd class="break-words">{{ selected.patientName }}</dd>
        <dt class="font-medium">Ontvanger</dt>
        <dd class="break-all">{{ selected.recipientEmail }}</dd>
        <dt class="font-medium">Reden</dt>
        <dd>{{ reasons[selected.reason] }}</dd>
        <dt class="font-medium">Bedrag</dt>
        <dd>{{ formatAmount(selected.amount) }}</dd>
      </dl>
    </ConfirmDialog>
  </section>
</template>
