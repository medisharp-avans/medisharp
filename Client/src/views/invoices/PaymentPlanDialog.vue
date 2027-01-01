<script setup lang="ts">
import { computed, onMounted, ref, useId } from 'vue'
import BaseButton from '@/components/elements/BaseButton.vue'
import BaseInput from '@/components/elements/BaseInput.vue'
import ConfirmDialog from '@/components/elements/ConfirmDialog.vue'
import TextAreaField from '@/components/forms/TextAreaField.vue'
import { messageOf } from '@/composables/api/types'
import { invoiceService } from '@/services/invoiceService'
import { formatAmount } from '@/utils/numberformat'

const props = defineProps<{
  invoiceId: number
  patientName: string
  invoiceAmount: number
  readOnly?: boolean
  alreadySent?: boolean
}>()
const emit = defineEmits<{ cancel: []; saved: [] }>()
const termsId = useId()
const count = ref('')
const amount = ref('')
const startDate = ref('')
const terms = ref('')
const loading = ref(true)
const loaded = ref(false)
const hasSavedPlan = ref(false)
const saving = ref(false)
const error = ref('')
const countError = ref('')
const amountError = ref('')
const hasFieldError = computed(() => Boolean(countError.value || amountError.value))
const invoiceCents = computed(() => Math.round(props.invoiceAmount * 100))
const maxInstallments = 32_767
const maxInstallmentCents = 9_999_999_999
const installmentCountFormat = new Intl.NumberFormat('nl-NL')
const maxInstallmentsForInvoice = computed(() => {
  const total = invoiceCents.value
  for (let count = Math.min(maxInstallments, total); count >= 1; count--) {
    if (total % count === 0 && total / count <= maxInstallmentCents) return count
  }
  return 0
})
const countLimitError = computed(() => {
  const limit = maxInstallmentsForInvoice.value
  return limit === 0
    ? 'Voor deze nota is geen betalingsregeling mogelijk.'
    : `Voor deze nota zijn maximaal ${installmentCountFormat.format(limit)} termijnen mogelijk.`
})
const invalidAmount =
  'Vul een termijnbedrag groter dan nul in, met maximaal acht cijfers vóór de komma en twee decimalen.'

function validateCount(value: string): number | undefined {
  const parsed = Number(value)
  if (!/^\d+$/.test(value.trim()) || parsed < 1) {
    countError.value = 'Vul een heel aantal termijnen groter dan nul in.'
    return
  }
  if (parsed > maxInstallmentsForInvoice.value) {
    countError.value = countLimitError.value
    return
  }
  return parsed
}

function parseAmountInCents(value: string): number | undefined {
  const text = value.trim()
  if (!/^\d{1,8}([,.]\d{1,2})?$/.test(text)) return
  const cents = Math.round(Number(text.replace(',', '.')) * 100)
  if (cents > 0) return cents
}

function formatInstallment(cents: number): string {
  return (cents / 100).toFixed(2).replace('.', ',')
}

function updateCount(value: string) {
  count.value = value
  amount.value = ''
  error.value = ''
  countError.value = ''
  amountError.value = ''
  if (!value.trim()) return
  const termCount = validateCount(value)
  if (termCount === undefined) return

  const termCents = invoiceCents.value / termCount
  if (Number.isInteger(termCents) && termCents >= 1 && termCents <= maxInstallmentCents) {
    amount.value = formatInstallment(termCents)
  } else {
    countError.value =
      'Het notabedrag kan niet exact over dit aantal gelijke termijnen worden verdeeld.'
  }
}

function updateAmount(value: string) {
  amount.value = value
  count.value = ''
  error.value = ''
  countError.value = ''
  amountError.value = ''
  const termCents = parseAmountInCents(value)
  if (termCents === undefined) {
    if (value.trim()) amountError.value = invalidAmount
    return
  }

  const termCount = invoiceCents.value / termCents
  if (!Number.isInteger(termCount) || termCount < 1) {
    amountError.value = 'Dit termijnbedrag past niet exact een heel aantal keer in het notabedrag.'
  } else if (termCount > maxInstallmentsForInvoice.value) {
    amountError.value = countLimitError.value
  } else {
    count.value = String(termCount)
  }
}

async function loadPlan() {
  error.value = ''
  loading.value = true
  try {
    const plan = await invoiceService.getPaymentPlan(props.invoiceId)
    hasSavedPlan.value = plan !== null
    if (plan) {
      count.value = String(plan.numberOfInstallments)
      amount.value = formatInstallment(Math.round(plan.installmentAmount * 100))
      startDate.value = plan.startDate
      terms.value = plan.terms ?? ''
    }
    loaded.value = true
  } catch {
    error.value = 'De betalingsregeling kon niet worden geladen.'
  } finally {
    loading.value = false
  }
}

async function save() {
  if (props.readOnly || !loaded.value || loading.value || saving.value || hasFieldError.value)
    return
  const termCount = validateCount(count.value)
  if (termCount === undefined) return
  const termCents = parseAmountInCents(amount.value)
  if (termCents === undefined) {
    amountError.value = invalidAmount
    return
  }
  if (!startDate.value) {
    error.value = 'Vul de startdatum in.'
    return
  }
  if (termCount * termCents !== invoiceCents.value) {
    error.value = 'De termijnen moeten samen precies gelijk zijn aan het notabedrag.'
    return
  }

  error.value = ''
  saving.value = true
  try {
    await invoiceService.savePaymentPlan(props.invoiceId, {
      numberOfInstallments: termCount,
      installmentAmount: termCents / 100,
      startDate: startDate.value,
      terms: terms.value.trim() || null,
    })
    emit('saved')
  } catch (failure) {
    error.value = messageOf(failure)
  } finally {
    saving.value = false
  }
}

onMounted(loadPlan)
</script>

<template>
  <ConfirmDialog
    open
    title="Betalingsregeling"
    confirm-label="Opslaan"
    cancel-label="Sluiten"
    :loading="saving"
    :confirm-disabled="!loaded || loading || hasFieldError"
    :show-confirm="!readOnly"
    testid="payment-plan-dialog"
    @confirm="save"
    @cancel="emit('cancel')"
  >
    <p class="font-medium">{{ patientName }} · {{ formatAmount(invoiceAmount) }}</p>
    <p v-if="error" role="alert" class="text-red-700">{{ error }}</p>
    <p v-if="loading" role="status">Betalingsregeling laden…</p>
    <BaseButton v-else-if="!loaded" variant="secondary" @click="loadPlan">
      Opnieuw laden
    </BaseButton>
    <form v-else class="space-y-3" @submit.prevent="save">
      <p v-if="!readOnly" class="text-sm text-gray-700">
        {{
          !alreadySent
            ? 'Als je deze regeling opslaat, staat het termijnschema op de PDF die de patiënt ontvangt.'
            : hasSavedPlan
              ? 'Geef wijzigingen in deze regeling zelf door aan de patiënt.'
              : 'Na opslaan ontvangt de patiënt een e-mail met de nota en het termijnschema.'
        }}
      </p>
      <p v-if="!readOnly" class="text-sm text-gray-700">
        Vul het aantal termijnen of het bedrag per termijn in. Het andere veld wordt berekend.
      </p>
      <BaseInput
        :model-value="count"
        label="Aantal termijnen"
        inputmode="numeric"
        :error="countError"
        :required="!readOnly"
        :disabled="saving || readOnly"
        @update:model-value="updateCount"
      />
      <BaseInput
        :model-value="amount"
        label="Bedrag per termijn (€)"
        inputmode="decimal"
        :error="amountError"
        :required="!readOnly"
        :disabled="saving || readOnly"
        @update:model-value="updateAmount"
      />
      <BaseInput
        v-model="startDate"
        label="Startdatum"
        type="date"
        :required="!readOnly"
        :disabled="saving || readOnly"
      />
      <TextAreaField
        :id="termsId"
        v-model="terms"
        label="Voorwaarden"
        optional
        :maxlength="500"
        :disabled="saving || readOnly"
      />
    </form>
  </ConfirmDialog>
</template>
