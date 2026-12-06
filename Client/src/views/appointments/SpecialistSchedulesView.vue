<script setup lang="ts">
import { computed, ref, watch } from 'vue'
import ContentCard from '@/components/Layout/ContentCard.vue'
import SelectField from '@/components/forms/SelectField.vue'
import { useFetch } from '@/composables/api/useFetch'
import { messageOf } from '@/composables/api/types'
import api from '@/services/api'
import { Specialism, type Specialist, type SpecialistScheduleInterval } from '@/types/appointment'
import { buildCalendarCells } from '@/utils/calendarCells'
import { formatTime, toDateInputValue } from '@/utils/DateTime'
import { enumToOptions } from '@/utils/enumToOptions'

const specialism = ref<number | ''>('')
const specialistId = ref<number | ''>('')
const visibleMonth = ref(new Date(new Date().getFullYear(), new Date().getMonth(), 1))
const from = computed(() =>
  toDateInputValue(new Date(visibleMonth.value.getFullYear(), visibleMonth.value.getMonth(), 1)),
)
const to = computed(() =>
  toDateInputValue(
    new Date(visibleMonth.value.getFullYear(), visibleMonth.value.getMonth() + 1, 0),
  ),
)
const monthLabel = computed(() =>
  new Intl.DateTimeFormat('nl-NL', { month: 'long', year: 'numeric' }).format(visibleMonth.value),
)
const monthKey = computed(
  () =>
    `${visibleMonth.value.getFullYear()}-${String(visibleMonth.value.getMonth() + 1).padStart(2, '0')}`,
)
const weekdays = ['Ma', 'Di', 'Wo', 'Do', 'Vr', 'Za', 'Zo']

const specialismOptions = enumToOptions(Specialism)
const specialistParams = computed(() => ({
  specialism: specialism.value === '' ? '' : Specialism[specialism.value],
}))

const {
  data: specialists,
  loading: specialistsLoading,
  error: specialistsError,
} = useFetch<Specialist[]>(
  'Planning/search/specialists',
  specialistParams,
  computed(() => specialism.value !== ''),
)

watch(specialism, () => {
  specialistId.value = ''
})

const specialistOptions = computed(() =>
  (specialists.value ?? []).flatMap((specialist) =>
    specialist.specialistId === null
      ? []
      : [
          {
            value: specialist.specialistId,
            label: specialist.specialistFullName ?? `Specialist ${specialist.specialistId}`,
          },
        ],
  ),
)

const unavailableIntervals = ref<SpecialistScheduleInterval[] | null>(null)
const scheduleLoading = ref(false)
const scheduleError = ref<string | null>(null)
const scheduleEnabled = computed(() => specialistId.value !== '')
const calendarCells = computed(() =>
  buildCalendarCells(visibleMonth.value, unavailableIntervals.value),
)

let scheduleController: AbortController | null = null

watch(
  [specialistId, from, to],
  async ([selectedSpecialistId, startDate, endDate]) => {
    scheduleController?.abort()

    if (selectedSpecialistId === '' || !startDate || !endDate || startDate > endDate) {
      unavailableIntervals.value = null
      scheduleLoading.value = false
      scheduleError.value = null
      return
    }

    const controller = new AbortController()
    scheduleController = controller
    scheduleLoading.value = true
    scheduleError.value = null

    try {
      const response = await api.get<SpecialistScheduleInterval[]>(
        `Planning/schedule/specialist/${selectedSpecialistId}`,
        {
          params: { startDate, endDate },
          signal: controller.signal,
        },
      )
      unavailableIntervals.value = response.data
    } catch (error) {
      if (controller.signal.aborted) return
      scheduleError.value = messageOf(error)
    } finally {
      if (!controller.signal.aborted) scheduleLoading.value = false
    }
  },
  { immediate: true },
)

function changeMonth(offset: number): void {
  visibleMonth.value = new Date(
    visibleMonth.value.getFullYear(),
    visibleMonth.value.getMonth() + offset,
    1,
  )
}
</script>

<template>
  <div class="mx-auto max-w-6xl p-6">
    <ContentCard max-width="4xl">
      <template #title>Roosters van specialisten</template>
      <template #description>
        Bekijk wanneer een specialist bezet is. Privé-agendagegevens worden niet getoond.
      </template>

      <div class="space-y-5">
        <div class="grid gap-5 sm:grid-cols-2">
          <SelectField
            id="specialism"
            v-model="specialism"
            label="Specialisme"
            :options="specialismOptions"
            placeholder="Kies een specialisme"
            data-testid="specialism"
            required
          />

          <SelectField
            id="specialist"
            v-model="specialistId"
            label="Specialist"
            :options="specialistOptions"
            placeholder="Kies een specialist"
            :disabled="specialism === '' || specialistsLoading"
            data-testid="specialist"
            required
          />
        </div>

        <p v-if="specialism !== '' && specialistsLoading" role="status">Specialisten laden…</p>
        <p v-else-if="specialism !== '' && specialistsError" role="alert">
          {{ specialistsError }}
        </p>
        <p v-else-if="specialism !== '' && specialistOptions.length === 0" role="status">
          Geen specialisten gevonden voor dit specialisme.
        </p>

        <p v-if="scheduleLoading" role="status">Rooster laden…</p>
        <p v-else-if="scheduleEnabled && scheduleError" role="alert">
          {{ scheduleError }}
        </p>

        <section
          v-if="scheduleEnabled && !scheduleLoading && !scheduleError"
          aria-labelledby="calendar-month"
        >
          <div class="mb-4 flex items-center justify-between gap-4">
            <h2
              id="calendar-month"
              class="text-xl font-semibold capitalize"
              data-testid="calendar-month"
              :data-month="monthKey"
            >
              {{ monthLabel }}
            </h2>
            <div class="flex gap-2">
              <button
                type="button"
                aria-label="Vorige maand"
                data-testid="previous-month"
                class="rounded-md border border-gray-300 px-3 py-2 text-sm hover:bg-gray-50"
                @click="changeMonth(-1)"
              >
                Vorige
              </button>
              <button
                type="button"
                aria-label="Volgende maand"
                data-testid="next-month"
                class="rounded-md border border-gray-300 px-3 py-2 text-sm hover:bg-gray-50"
                @click="changeMonth(1)"
              >
                Volgende
              </button>
            </div>
          </div>

          <div class="overflow-x-auto">
            <div class="grid min-w-[42rem] grid-cols-7 border-l border-t border-gray-200">
              <div
                v-for="weekday in weekdays"
                :key="weekday"
                class="border-b border-r border-gray-200 bg-gray-50 px-2 py-2 text-center text-sm font-semibold"
              >
                {{ weekday }}
              </div>
              <div
                v-for="(cell, index) in calendarCells"
                :key="cell?.dateKey ?? `empty-${index}`"
                class="min-h-20 border-b border-r border-gray-200 bg-white p-2 sm:min-h-24"
              >
                <template v-if="cell">
                  <span class="text-sm font-medium">{{ cell.day }}</span>
                  <div v-if="cell.intervals.length" class="mt-2 space-y-1">
                    <div
                      v-for="interval in cell.intervals"
                      :key="`${interval.startTime}-${interval.endTime}`"
                      class="rounded bg-red-50 px-2 py-1 text-xs text-red-800"
                      data-testid="unavailable-interval"
                    >
                      <p class="font-semibold">Niet beschikbaar</p>
                      <p>
                        {{ formatTime(interval.startTime) }} –
                        {{ formatTime(interval.endTime) }}
                      </p>
                    </div>
                  </div>
                </template>
              </div>
            </div>
          </div>

          <p v-if="unavailableIntervals?.length === 0" class="mt-3" role="status">
            Geen blokkades gevonden deze maand.
          </p>
        </section>
      </div>
    </ContentCard>
  </div>
</template>
