<script setup lang="ts">
import { computed, ref, watch } from 'vue'
import ContentCard from '@/components/Layout/ContentCard.vue'
import SelectField from '@/components/forms/SelectField.vue'
import SpecialistScheduleCalendar from '@/components/appointments/SpecialistScheduleCalendar.vue'
import { appointmentService } from '@/services/appointmentService'
import { useFetch } from '@/composables/api/useFetch'
import { messageOf } from '@/composables/api/types'
import { Specialism, type Specialist, type SpecialistScheduleInterval } from '@/types/appointment'
import { toDateInputValue } from '@/utils/DateTime'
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

let scheduleController: AbortController | null = null

watch(
  [specialistId, from, to],
  async ([selectedSpecialistId, startDate, endDate]) => {
    scheduleController?.abort()

    if (selectedSpecialistId === '') {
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
      unavailableIntervals.value = await appointmentService.getSpecialistSchedule(
        selectedSpecialistId,
        startDate,
        endDate,
        controller.signal,
      )
    } catch (error) {
      if (controller.signal.aborted) return
      scheduleError.value = messageOf(error)
    } finally {
      if (!controller.signal.aborted) scheduleLoading.value = false
    }
  },
  { immediate: true },
)

function changeMonth(offset: -1 | 1): void {
  visibleMonth.value = new Date(
    visibleMonth.value.getFullYear(),
    visibleMonth.value.getMonth() + offset,
    1,
  )
}
</script>

<template>
  <div class="mx-auto p-3 sm:p-6">
    <ContentCard max-width="8xl">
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

        <p v-if="scheduleEnabled && scheduleError" role="alert">
          {{ scheduleError }}
        </p>

        <SpecialistScheduleCalendar
          v-else-if="scheduleEnabled"
          :visible-month="visibleMonth"
          :intervals="unavailableIntervals"
          :loading="scheduleLoading"
          @change-month="changeMonth"
        />
      </div>
    </ContentCard>
  </div>
</template>
