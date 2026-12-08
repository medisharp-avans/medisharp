import { computed, ref } from 'vue'
import { isAxiosError } from 'axios'
import { appointmentService } from '@/services/appointmentService'
import { messageOf } from '@/composables/api/types'
import { slotLabel } from '@/utils/appointmentFormat'
import type {
  AppointmentOverviewItem,
  AvailableSlot,
  RescheduleAppointmentResult,
} from '@/types/appointmentOverview'

/**
 * De stappen van het verzetten van een afspraak (AFS-04b):
 * 1. `start(item)` opent het venster en haalt de vrije tijdsloten van dezelfde specialist op.
 * 2. De gebruiker kiest een tijdslot (`selectedStart`).
 * 3. `confirm()` verzet de afspraak. Is het tijdslot net door iemand anders geboekt (409), dan blijft
 *    de afspraak staan, verschijnt een melding en worden de tijdsloten opnieuw opgehaald (AC-AFS-04b_2).
 */
export function useRescheduleAppointment(
  onRescheduled: (result: RescheduleAppointmentResult) => void | Promise<void>,
) {
  const target = ref<AppointmentOverviewItem | null>(null)
  const slots = ref<AvailableSlot[]>([])
  const selectedStart = ref<string>('')
  const loadingSlots = ref(false)
  const saving = ref(false)
  const error = ref<string | null>(null)

  const isOpen = computed(() => target.value !== null)
  const slotOptions = computed(() =>
    slots.value.map((slot) => ({ value: slot.startTime, label: slotLabel(slot) })),
  )

  async function loadSlots() {
    if (!target.value) return
    loadingSlots.value = true
    try {
      slots.value = await appointmentService.getAvailableSlots(target.value.id)
    } catch (err) {
      slots.value = []
      error.value = messageOf(err)
    } finally {
      loadingSlots.value = false
    }
  }

  async function start(item: AppointmentOverviewItem) {
    target.value = item
    slots.value = []
    selectedStart.value = ''
    error.value = null
    await loadSlots()
  }

  function close() {
    if (saving.value) return
    target.value = null
    error.value = null
  }

  async function confirm() {
    if (!target.value || saving.value) return
    if (!selectedStart.value) {
      error.value = 'Kies een nieuw tijdslot.'
      return
    }

    saving.value = true
    error.value = null
    try {
      const result = await appointmentService.rescheduleAppointment(
        target.value.id,
        selectedStart.value,
      )
      target.value = null
      await onRescheduled(result)
    } catch (err) {
      error.value = messageOf(err)
      if (isAxiosError(err) && err.response?.status === 409) {
        // Het gekozen tijdslot is weg: de lijst bijwerken zodat de gebruiker een ander kan kiezen.
        selectedStart.value = ''
        await loadSlots()
      }
    } finally {
      saving.value = false
    }
  }

  return {
    target,
    isOpen,
    slots,
    slotOptions,
    selectedStart,
    loadingSlots,
    saving,
    error,
    start,
    close,
    confirm,
  }
}
