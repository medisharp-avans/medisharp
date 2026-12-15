<script setup lang="ts">
import { computed } from 'vue'
import { VueDatePicker, type TimeModel } from '@vuepic/vue-datepicker'
import '@vuepic/vue-datepicker/dist/main.css'
import { nl } from 'date-fns/locale'
import FormField from './FormField.vue'

/**
 * Datum- en tijdkiezer die alleen toegestane momenten laat kiezen: tussen `minDate` en `maxDate`,
 * eventueel alleen op werkdagen, en per dag tussen `minTime` en `maxTime` in stappen van `minutesIncrement`.
 *
 * De waarde is een lokale tijd zonder tijdzone, zoals een `<input type="datetime-local">`: "2027-01-12T10:00".
 * Je kunt klikken of typen ("12-01-2027 10:00" en Enter).
 */
defineOptions({ inheritAttrs: false })

const props = withDefaults(
  defineProps<{
    id: string
    label: string
    modelValue: string
    hint?: string
    error?: string
    optional?: boolean
    required?: boolean
    minDate?: Date
    maxDate?: Date
    /** Vroegste starttijd op elke dag. */
    minTime?: TimeModel
    /** Laatste starttijd op elke dag. */
    maxTime?: TimeModel
    weekdaysOnly?: boolean
    minutesIncrement?: number
    placeholder?: string
  }>(),
  { minutesIncrement: 15, placeholder: 'dd-mm-jjjj uu:mm' },
)

const emit = defineEmits<{ 'update:modelValue': [value: string] }>()

/** Zelfde formaat als `datetime-local`, zodat de rest van het formulier niets hoeft te veranderen. */
const MODEL_FORMAT = "yyyy-MM-dd'T'HH:mm"
const INPUT_FORMAT = 'dd-MM-yyyy HH:mm'

const toMinutes = (t: TimeModel) => Number(t.hours) * 60 + Number(t.minutes)

/** Verberg de uren waarop je niet kunt beginnen, zodat de urenlijst alleen geldige keuzes toont. */
const hiddenHours = computed(() => {
  const first = props.minTime ? Number(props.minTime.hours) : 0
  const last = props.maxTime ? Number(props.maxTime.hours) : 23
  return Array.from({ length: 24 }, (_, h) => h).filter((h) => h < first || h > last)
})

const filters = computed(() => ({
  // 0 = zondag, 6 = zaterdag
  weekDays: props.weekdaysOnly ? [0, 6] : [],
  times: { hours: hiddenHours.value, minutes: [], seconds: [] },
}))

const timeConfig = computed(() => ({
  is24: true,
  enableSeconds: false,
  minutesIncrement: props.minutesIncrement,
  minutesGridIncrement: props.minutesIncrement,
  // Bij het openen staat de tijd op het vroegste toegestane moment, niet op "nu".
  startTime: props.minTime ?? { hours: 9, minutes: 0 },
}))

/** Als de laatste starttijd vóór de vroegste ligt, is er op geen enkele dag plek. */
const noTimeFits = computed(
  () => !!props.minTime && !!props.maxTime && toMinutes(props.maxTime) < toMinutes(props.minTime),
)

const ariaLabels = {
  toggleOverlay: 'Kalender openen of sluiten',
  menu: 'Kies een datum en tijd',
  input: 'Datum en tijd',
  openTimePicker: 'Tijd kiezen',
  closeTimePicker: 'Terug naar de kalender',
  nextMonth: 'Volgende maand',
  prevMonth: 'Vorige maand',
  openYearsOverlay: 'Jaar kiezen',
  openMonthsOverlay: 'Maand kiezen',
}
</script>

<template>
  <FormField
    :id="id"
    :label="label"
    :hint="hint"
    :error="error ?? (noTimeFits ? 'Deze behandeling past niet binnen een werkdag.' : undefined)"
    :optional="optional"
    v-slot="{ id: fieldId, describedBy, invalid }"
  >
    <VueDatePicker
      :model-value="modelValue || null"
      :model-type="MODEL_FORMAT"
      :locale="nl"
      :week-start="1"
      :min-date="minDate"
      :max-date="maxDate"
      :min-time="minTime"
      :max-time="maxTime"
      :filters="filters"
      :time-config="timeConfig"
      :formats="{ input: INPUT_FORMAT }"
      :text-input="{ format: INPUT_FORMAT, enterSubmit: true, tabSubmit: true }"
      :action-row="{ selectBtnLabel: 'Kiezen', cancelBtnLabel: 'Annuleren', showNow: false }"
      :aria-labels="ariaLabels"
      :disabled="noTimeFits"
      prevent-min-max-navigation
      arrow-navigation
      class="date-time-field mt-1"
      @update:model-value="emit('update:modelValue', ($event as string | null) ?? '')"
    >
      <!-- Eigen invoerveld: zo werken label, hint, foutmelding en data-testid zoals bij de andere velden. -->
      <template
        #dp-input="{
          value,
          onInput,
          onEnter,
          onTab,
          onBlur,
          onFocus,
          onKeypress,
          onPaste,
          openMenu,
        }"
      >
        <input
          v-bind="$attrs"
          :id="fieldId"
          :value="value"
          type="text"
          inputmode="numeric"
          autocomplete="off"
          :placeholder="placeholder"
          :required="required"
          :disabled="noTimeFits"
          :aria-describedby="describedBy"
          :aria-invalid="invalid || undefined"
          class="w-full cursor-pointer rounded-lg border border-gray-300 bg-white px-3 py-2 text-sm text-gray-900 focus:border-blue-500 focus:outline-none focus:ring-1 focus:ring-blue-500 disabled:cursor-not-allowed disabled:bg-gray-100 aria-[invalid=true]:border-red-600"
          @input="onInput"
          @keydown.enter.prevent="onEnter"
          @keydown.tab="onTab"
          @keypress="onKeypress"
          @paste="onPaste"
          @blur="onBlur"
          @focus="onFocus"
          @click="openMenu"
        />
      </template>
    </VueDatePicker>
  </FormField>
</template>

<style>
/* Kleuren en vormen van de kalender afgestemd op de rest van de formulieren (Tailwind blue-600). */
.date-time-field,
.dp__menu {
  --dp-font-family: inherit;
  --dp-border-radius: 0.5rem;
  --dp-cell-border-radius: 0.375rem;
  --dp-font-size: 0.875rem;
}

.dp__theme_light {
  --dp-primary-color: #2563eb;
  --dp-primary-text-color: #ffffff;
  --dp-hover-color: #eff6ff;
  --dp-disabled-color: #f3f4f6;
  --dp-disabled-color-text: #9ca3af;
}
</style>
