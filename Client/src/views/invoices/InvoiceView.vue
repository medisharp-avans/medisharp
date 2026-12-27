<script setup lang="ts">
import { isAxiosError } from 'axios'
import { nextTick, onMounted, ref } from 'vue'
import BaseButton from '@/components/elements/BaseButton.vue'
import ConfirmDialog from '@/components/elements/ConfirmDialog.vue'
import PaginationControls from '@/components/elements/PaginationControls.vue'
import { messageOf } from '@/composables/api/types'
import { invoiceService, type InvoiceOverview } from '@/services/invoiceService'
import { formatAmount } from '@/utils/numberformat'
import PaymentPlanDialog from './PaymentPlanDialog.vue'

const reasons: Record<InvoiceOverview['reason'], string> = {
  NoInsurer: 'Geen zorgverzekeraar',
  LateCancellation: 'Te laat geannuleerd',
  NotReimbursed: 'Niet volledig vergoed',
}
const modes = [
  { value: 'drafts', label: 'Conceptnota’s' },
  { value: 'sent', label: 'Verstuurde nota’s' },
] as const
const statusLabels = {
  Open: 'Onbetaald',
  Paid: 'Betaald',
  SentToCollection: 'In incasso',
  WrittenOff: 'Afgeschreven',
}

const invoices = ref<InvoiceOverview[]>([])
const selected = ref<InvoiceOverview | null>(null)
const planInvoice = ref<InvoiceOverview | null>(null)
const mode = ref<'drafts' | 'sent'>('drafts')
const heading = ref<HTMLHeadingElement | null>(null)
const page = ref(1)
const totalPages = ref(0)
const loading = ref(false)
const sending = ref(false)
const loadError = ref('')
const sendError = ref('')
const success = ref('')

async function loadInvoices(nextPage = page.value) {
  loading.value = true
  loadError.value = ''
  try {
    const result = await invoiceService.getOverview(mode.value, nextPage)
    invoices.value = result.items
    page.value = result.page
    totalPages.value = result.totalPages
  } catch {
    loadError.value = 'De patiëntnota’s konden niet worden geladen.'
  } finally {
    loading.value = false
  }
}

async function switchTo(nextMode: typeof mode.value) {
  if (nextMode === mode.value || loading.value) return
  mode.value = nextMode
  success.value = ''
  sendError.value = ''
  await loadInvoices(1)
}

function canEditPaymentPlan(invoice: InvoiceOverview): boolean {
  return invoice.reason === 'NoInsurer' && (invoice.status === 'Draft' || invoice.status === 'Open')
}

async function onPlanSaved() {
  planInvoice.value = null
  sendError.value = ''
  success.value = 'De betalingsregeling is opgeslagen.'
  await loadInvoices()
  await nextTick()
  heading.value?.focus()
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
    sendError.value =
      isAxiosError(error) && !error.response
        ? 'De verzending kon niet worden bevestigd. Controleer het overzicht voordat je het opnieuw probeert.'
        : messageOf(error)
  } finally {
    sending.value = false
    selected.value = null
  }
  await loadInvoices()
  await nextTick()
  heading.value?.focus()
}

onMounted(() => loadInvoices())
</script>

<template>
  <section
    class="mx-auto max-w-5xl space-y-5 p-2 text-gray-900 sm:p-6"
    aria-labelledby="invoice-title"
  >
    <h1 id="invoice-title" ref="heading" tabindex="-1" class="text-2xl font-semibold">
      Patiëntnota’s
    </h1>
    <div
      class="inline-flex flex-wrap gap-1 rounded-lg border border-gray-200 p-1"
      role="group"
      aria-label="Soort nota"
    >
      <button
        v-for="option in modes"
        :key="option.value"
        type="button"
        class="rounded-md px-3 py-1.5 text-sm font-medium"
        :class="mode === option.value ? 'bg-blue-600 text-white' : 'text-gray-700'"
        :aria-pressed="mode === option.value"
        :disabled="loading"
        @click="switchTo(option.value)"
      >
        {{ option.label }}
      </button>
    </div>
    <p v-if="success" role="status" class="text-green-800">{{ success }}</p>
    <p v-if="sendError" role="alert" class="text-red-700">{{ sendError }}</p>
    <p v-if="loading" role="status">Nota’s laden…</p>
    <div v-else-if="loadError" class="space-y-3">
      <p role="alert" class="text-red-700">{{ loadError }}</p>
      <BaseButton variant="secondary" @click="loadInvoices()">Opnieuw laden</BaseButton>
    </div>
    <p v-else-if="invoices.length === 0" class="rounded-xl border border-gray-200 bg-white p-5">
      {{
        mode === 'drafts'
          ? 'Er staan geen patiëntnota’s klaar.'
          : 'Er zijn geen verstuurde patiëntnota’s.'
      }}
    </p>
    <ul v-else class="divide-y divide-gray-200 rounded-xl border border-gray-200 bg-white">
      <li
        v-for="invoice in invoices"
        :key="invoice.id"
        class="flex flex-col gap-3 p-4 sm:flex-row sm:items-center sm:justify-between"
      >
        <div class="min-w-0">
          <h2 class="break-words font-semibold">{{ invoice.patientName }}</h2>
          <p class="text-sm text-gray-700">
            {{ reasons[invoice.reason] }} · {{ formatAmount(invoice.amount) }}
          </p>
          <p v-if="invoice.status in statusLabels" class="mt-1 text-sm text-gray-700">
            {{ invoice.invoiceNumber }} ·
            {{ statusLabels[invoice.status as keyof typeof statusLabels] }}
          </p>
          <p v-if="invoice.status === 'Sending'" class="mt-1 text-sm text-gray-700">
            Verzending bezig of nog niet bevestigd.
          </p>
          <p
            v-else-if="invoice.status === 'Draft' && !invoice.recipientEmail"
            class="mt-1 text-sm text-gray-700"
          >
            E-mailadres van de patiënt ontbreekt.
          </p>
        </div>
        <div class="flex flex-wrap gap-2">
          <BaseButton
            v-if="
              invoice.reason === 'NoInsurer' &&
              (canEditPaymentPlan(invoice) || invoice.hasPaymentPlan)
            "
            variant="secondary"
            :disabled="sending"
            @click="planInvoice = invoice"
            >{{
              canEditPaymentPlan(invoice) ? 'Betalingsregeling' : 'Bekijk betalingsregeling'
            }}</BaseButton
          >
          <BaseButton
            v-if="invoice.status === 'Draft' && invoice.recipientEmail"
            variant="secondary"
            data-testid="send-invoice"
            :disabled="sending"
            @click="selected = invoice"
            >Verstuur nota</BaseButton
          >
        </div>
      </li>
    </ul>
    <PaginationControls
      v-if="!loadError"
      :page="page"
      :total-pages="totalPages"
      :loading="loading || sending"
      @update:page="loadInvoices"
    />

    <PaymentPlanDialog
      v-if="planInvoice"
      :invoice-id="planInvoice.id"
      :patient-name="planInvoice.patientName"
      :invoice-amount="planInvoice.amount"
      :read-only="!canEditPaymentPlan(planInvoice)"
      @cancel="planInvoice = null"
      @saved="onPlanSaved"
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
