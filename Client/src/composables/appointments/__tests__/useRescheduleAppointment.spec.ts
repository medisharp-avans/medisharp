import { describe, it, expect, vi, beforeEach } from 'vitest'
import { AxiosError, AxiosHeaders } from 'axios'
import { useRescheduleAppointment } from '@/composables/appointments/useRescheduleAppointment'
import { appointmentService } from '@/services/appointmentService'
import type {
  AppointmentOverviewItem,
  RescheduleAppointmentResult,
} from '@/types/appointmentOverview'

vi.mock('@/services/appointmentService', () => ({
  appointmentService: {
    getAvailableSlots:
      vi.fn<typeof import('@/services/appointmentService').appointmentService.getAvailableSlots>(),
    rescheduleAppointment:
      vi.fn<
        typeof import('@/services/appointmentService').appointmentService.rescheduleAppointment
      >(),
  },
}))

const slotsMock = vi.mocked(appointmentService.getAvailableSlots)
const rescheduleMock = vi.mocked(appointmentService.rescheduleAppointment)

const item: AppointmentOverviewItem = {
  id: 7,
  startTime: '2027-01-12T10:00:00',
  endTime: '2027-01-12T11:00:00',
  status: 'Ingepland',
  patientName: 'Jan Jansen',
  specialistName: 'Dr. De Vries',
  specialism: 'KNO',
  location: 'Teststraat 1, Teststad',
  canCancel: true,
  canReschedule: true,
  cancellationIsLate: false,
}

const freeSlots = [
  { startTime: '2027-01-19T11:00:00', endTime: '2027-01-19T12:00:00' },
  { startTime: '2027-01-19T11:15:00', endTime: '2027-01-19T12:15:00' },
]

function httpError(status: number, data: unknown): AxiosError {
  const config = { headers: new AxiosHeaders() }
  return new AxiosError('Request failed', 'ERR_BAD_REQUEST', config, null, {
    status,
    statusText: '',
    headers: {},
    config,
    data,
  })
}

describe('useRescheduleAppointment', () => {
  beforeEach(() => {
    slotsMock.mockReset()
    rescheduleMock.mockReset()
    slotsMock.mockResolvedValue(freeSlots)
  })

  it('opens the dialog and loads the free slots of the appointment', async () => {
    const { start, isOpen, slotOptions } = useRescheduleAppointment(
      vi.fn<(r: RescheduleAppointmentResult) => void>(),
    )

    await start(item)

    expect(isOpen.value).toBe(true)
    expect(slotsMock).toHaveBeenCalledWith(7)
    expect(slotOptions.value).toHaveLength(2)
    expect(slotOptions.value[0]!.value).toBe('2027-01-19T11:00:00')
    expect(slotOptions.value[0]!.label).toContain('11:00 – 12:00')
  })

  it('asks to choose a slot before confirming', async () => {
    const { start, confirm, error } = useRescheduleAppointment(
      vi.fn<(r: RescheduleAppointmentResult) => void>(),
    )
    await start(item)

    await confirm()

    expect(error.value).toBe('Kies een nieuw tijdslot.')
    expect(rescheduleMock).not.toHaveBeenCalled()
  })

  it('moves the appointment to the chosen slot and reports the result (AC-AFS-04b_1)', async () => {
    // Arrange
    const result = { id: 7, startTime: '2027-01-19T11:00:00', endTime: '2027-01-19T12:00:00' }
    rescheduleMock.mockResolvedValue(result)
    const onRescheduled = vi.fn<(r: RescheduleAppointmentResult) => void>()
    const { start, confirm, selectedStart, isOpen } = useRescheduleAppointment(onRescheduled)
    await start(item)
    selectedStart.value = '2027-01-19T11:00:00'

    // Act
    await confirm()

    // Assert
    expect(rescheduleMock).toHaveBeenCalledWith(7, '2027-01-19T11:00:00')
    expect(onRescheduled).toHaveBeenCalledWith(result)
    expect(isOpen.value).toBe(false)
  })

  it('keeps the dialog open, shows the message and reloads the slots when the slot was taken (AC-AFS-04b_2)', async () => {
    // Arrange: iemand anders boekte het tijdslot net eerder
    rescheduleMock.mockRejectedValue(httpError(409, 'Dit tijdslot is niet meer beschikbaar.'))
    const onRescheduled = vi.fn<(r: RescheduleAppointmentResult) => void>()
    const { start, confirm, selectedStart, isOpen, error } = useRescheduleAppointment(onRescheduled)
    await start(item)
    selectedStart.value = '2027-01-19T11:00:00'
    slotsMock.mockResolvedValue([freeSlots[1]!])

    // Act
    await confirm()

    // Assert
    expect(isOpen.value).toBe(true)
    expect(error.value).toBe('Dit tijdslot is niet meer beschikbaar.')
    expect(selectedStart.value).toBe('')
    expect(slotsMock).toHaveBeenCalledTimes(2)
    expect(onRescheduled).not.toHaveBeenCalled()
  })

  it('shows other errors without reloading the slots', async () => {
    rescheduleMock.mockRejectedValue(httpError(400, 'Kies een tijdstip in de toekomst.'))
    const { start, confirm, selectedStart, error } = useRescheduleAppointment(
      vi.fn<(r: RescheduleAppointmentResult) => void>(),
    )
    await start(item)
    selectedStart.value = '2027-01-19T11:00:00'

    await confirm()

    expect(error.value).toBe('Kies een tijdstip in de toekomst.')
    expect(selectedStart.value).toBe('2027-01-19T11:00:00')
    expect(slotsMock).toHaveBeenCalledTimes(1)
  })

  it('shows an error when the slots cannot be loaded', async () => {
    slotsMock.mockRejectedValue(httpError(409, 'Deze afspraak is al geannuleerd.'))
    const { start, slots, error } = useRescheduleAppointment(
      vi.fn<(r: RescheduleAppointmentResult) => void>(),
    )

    await start(item)

    expect(slots.value).toEqual([])
    expect(error.value).toBe('Deze afspraak is al geannuleerd.')
  })

  it('closes and does nothing without a chosen appointment', async () => {
    const { start, close, confirm, isOpen } = useRescheduleAppointment(
      vi.fn<(r: RescheduleAppointmentResult) => void>(),
    )
    await start(item)

    close()
    await confirm()

    expect(isOpen.value).toBe(false)
    expect(rescheduleMock).not.toHaveBeenCalled()
  })
})
