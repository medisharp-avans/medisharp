<script setup lang="ts">
import { computed } from 'vue'
import type { SpecialistScheduleInterval } from '@/types/appointment'
import { buildCalendarCells, type CalendarCell } from '@/utils/calendarCells'
import { formatDutchTime } from '@/utils/dateFormat'

const props = defineProps<{
  visibleMonth: Date
  intervals: SpecialistScheduleInterval[] | null
  loading?: boolean
}>()

const emit = defineEmits<{
  (e: 'change-month', delta: -1 | 1): void
}>()

const weekdays = [
  { short: 'Ma', long: 'maandag' },
  { short: 'Di', long: 'dinsdag' },
  { short: 'Wo', long: 'woensdag' },
  { short: 'Do', long: 'donderdag' },
  { short: 'Vr', long: 'vrijdag' },
  { short: 'Za', long: 'zaterdag' },
  { short: 'Zo', long: 'zondag' },
]

const monthFormatter = new Intl.DateTimeFormat('nl-NL', { month: 'long', year: 'numeric' })
const dayLabelFormatter = new Intl.DateTimeFormat('nl-NL', {
  weekday: 'long',
  day: 'numeric',
  month: 'long',
  timeZone: 'Europe/Amsterdam',
})

const monthLabel = computed(() => monthFormatter.format(props.visibleMonth))
const monthKey = computed(
  () =>
    `${props.visibleMonth.getFullYear()}-${String(props.visibleMonth.getMonth() + 1).padStart(2, '0')}`,
)

const calendarCells = computed(() => buildCalendarCells(props.visibleMonth, props.intervals))

const calendarWeeks = computed(() => {
  const weeks: Array<Array<CalendarCell | null>> = []
  for (let i = 0; i < calendarCells.value.length; i += 7) {
    weeks.push(calendarCells.value.slice(i, i + 7))
  }
  return weeks
})

const daysWithIntervals = computed(() =>
  calendarCells.value.filter((cell): cell is CalendarCell => !!cell && cell.intervals.length > 0),
)

function formatDayLabel(dateKey: string): string {
  return dayLabelFormatter.format(new Date(`${dateKey}T12:00:00Z`))
}

function formatIntervalTime(interval: SpecialistScheduleInterval): string {
  const start = formatDutchTime(interval.startTime)
  const end = formatDutchTime(interval.endTime)

  if (start === '00:00' && end === '00:00') {
    return 'Hele dag'
  }

  return `${start} – ${end}`
}
</script>

<template>
  <section aria-labelledby="calendar-month" :aria-busy="loading">
    <!-- Maandnavigatie -->
    <div class="mb-4 flex flex-col gap-3 sm:flex-row sm:items-center sm:justify-between">
      <h2
        id="calendar-month"
        class="text-lg font-semibold capitalize sm:text-xl"
        data-testid="calendar-month"
        :data-month="monthKey"
        aria-live="polite"
      >
        {{ monthLabel }}
      </h2>
      <div class="flex gap-2">
        <button
          type="button"
          aria-label="Vorige maand"
          data-testid="previous-month"
          class="flex-1 rounded-md border border-gray-300 px-3 py-2 text-sm hover:bg-gray-50 focus-visible:outline-2 focus-visible:outline-offset-2 sm:flex-none"
          @click="emit('change-month', -1)"
        >
          Vorige
        </button>
        <button
          type="button"
          aria-label="Volgende maand"
          data-testid="next-month"
          class="flex-1 rounded-md border border-gray-300 px-3 py-2 text-sm hover:bg-gray-50 focus-visible:outline-2 focus-visible:outline-offset-2 sm:flex-none"
          @click="emit('change-month', 1)"
        >
          Volgende
        </button>
      </div>
    </div>

    <p v-if="loading" role="status">Rooster laden…</p>

    <template v-else>
      <!-- Desktop: tabel -->
      <div class="hidden overflow-x-auto md:block">
        <table class="w-full table-fixed border-collapse border-l border-t border-gray-200">
          <caption class="sr-only">
            {{
              monthLabel
            }}
            - rooster van de specialist
          </caption>
          <thead>
            <tr>
              <th
                v-for="weekday in weekdays"
                :key="weekday.short"
                scope="col"
                class="border-b border-r border-gray-200 bg-gray-50 px-2 py-2 text-center text-sm font-semibold"
              >
                <span aria-hidden="true">{{ weekday.short }}</span>
                <span class="sr-only">{{ weekday.long }}</span>
              </th>
            </tr>
          </thead>
          <tbody>
            <tr v-for="(week, weekIndex) in calendarWeeks" :key="weekIndex">
              <td
                v-for="(cell, cellIndex) in week"
                :key="cell?.dateKey ?? `empty-${weekIndex}-${cellIndex}`"
                class="min-h-24 border-b border-r border-gray-200 bg-white p-2 align-top"
              >
                <template v-if="cell">
                  <time :datetime="cell.dateKey" class="text-sm font-medium">
                    <span aria-hidden="true">{{ cell.day }}</span>
                    <span class="sr-only">{{ formatDayLabel(cell.dateKey) }}</span>
                  </time>
                  <ul v-if="cell.intervals.length" class="mt-2 space-y-1">
                    <li
                      v-for="interval in cell.intervals"
                      :key="`${interval.startTime}-${interval.endTime}`"
                      class="rounded bg-red-50 px-2 py-1 text-sm text-red-800"
                      data-testid="unavailable-interval"
                    >
                      <p class="font-semibold">Niet beschikbaar</p>
                      <p>
                        {{ formatIntervalTime(interval) }}
                      </p>
                    </li>
                  </ul>
                </template>
              </td>
            </tr>
          </tbody>
        </table>
      </div>

      <!-- Mobiel: lijst -->
      <div v-if="daysWithIntervals.length" class="space-y-3 md:hidden">
        <h3 class="font-semibold">Blokkades deze maand</h3>
        <ul class="space-y-2">
          <li
            v-for="cell in daysWithIntervals"
            :key="cell.dateKey"
            class="rounded-lg border border-gray-200 bg-white p-3"
          >
            <h4 class="text-sm font-semibold capitalize">{{ formatDayLabel(cell.dateKey) }}</h4>
            <ul class="mt-2 space-y-2">
              <li
                v-for="interval in cell.intervals"
                :key="`${interval.startTime}-${interval.endTime}`"
                class="flex flex-wrap items-center justify-between gap-x-3 gap-y-1 rounded-md bg-red-50 px-3 py-2 text-sm"
                data-testid="mobile-unavailable-interval"
              >
                <span class="font-semibold text-red-800">Niet beschikbaar</span>
                <span>
                  {{ formatIntervalTime(interval) }}
                </span>
              </li>
            </ul>
          </li>
        </ul>
      </div>

      <p v-if="intervals?.length === 0" class="mt-3 md:hidden" role="status">
        Geen blokkades gevonden deze maand.
      </p>
    </template>
  </section>
</template>
