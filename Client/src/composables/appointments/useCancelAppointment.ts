import { computed, ref } from 'vue'
import { appointmentService } from '@/services/appointmentService'
import { messageOf } from '@/composables/api/types'
import { isLateCancellationConfirmationRequired } from '@/utils/appointmentFormat'
import type { AppointmentOverviewItem, CancelAppointmentResult } from '@/types/appointmentOverview'

/**
 * De stappen van het annuleren van een afspraak (AFS-04a):
 * 1. `start(item)` opent het bevestigingsvenster; binnen 24 uur met de kostenwaarschuwing voor de patiënt.
 * 2. `confirm()` annuleert. Begint de afspraak inmiddels binnen 24 uur (de API vraagt om bevestiging),
 *    dan blijft het venster open met de waarschuwing, zodat de patiënt opnieuw kan kiezen.
 * 3. `onCancelled` krijgt het resultaat, zodat de view een melding kan tonen en de lijst kan verversen.
 */
export function useCancelAppointment(
  onCancelled: (result: CancelAppointmentResult) => void | Promise<void>,
) {
  const target = ref<AppointmentOverviewItem | null>(null)
  const isLate = ref(false)
  const loading = ref(false)
  const error = ref<string | null>(null)

  const isOpen = computed(() => target.value !== null)

  function start(item: AppointmentOverviewItem) {
    target.value = item
    isLate.value = item.cancellationIsLate
    error.value = null
  }

  function close() {
    if (loading.value) return
    target.value = null
    error.value = null
  }

  async function confirm() {
    if (!target.value || loading.value) return

    loading.value = true
    error.value = null
    try {
      const result = await appointmentService.cancelAppointment(target.value.id, isLate.value)
      target.value = null
      await onCancelled(result)
    } catch (err) {
      if (isLateCancellationConfirmationRequired(err)) {
        // De tijd is tijdens het kijken over de 24-uursgrens gegaan: eerst de waarschuwing tonen.
        isLate.value = true
      } else {
        error.value = messageOf(err)
      }
    } finally {
      loading.value = false
    }
  }

  return { target, isOpen, isLate, loading, error, start, close, confirm }
}
