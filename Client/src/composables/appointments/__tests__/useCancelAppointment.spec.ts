import { describe, it, expect, vi, beforeEach } from 'vitest'
import { AxiosError, AxiosHeaders } from 'axios'
import { useCancelAppointment } from '@/composables/appointments/useCancelAppointment'
import { appointmentService } from '@/services/appointmentService'
import type { AppointmentOverviewItem, CancelAppointmentResult } from '@/types/appointmentOverview'

vi.mock('@/services/appointmentService', () => ({
  appointmentService: {
    cancelAppointment:
      vi.fn<typeof import('@/services/appointmentService').appointmentService.cancelAppointment>(),
  },
}))

const cancelMock = vi.mocked(appointmentService.cancelAppointment)

function item(overrides: Partial<AppointmentOverviewItem> = {}): AppointmentOverviewItem {
  return {
    id: 7,
    startTime: '2027-01-12T10:00:00',
    endTime: '2027-01-12T11:00:00',
    status: 'Ingepland',
    patientName: 'Jan Jansen',
    specialistName: 'Dr. De Vries',
    specialism: 'KNO',
    location: 'Teststraat 1, Teststad',
    canCancel: true,
    canReschedule: false,
    cancellationIsLate: false,
    ...overrides,
  }
}

function conflict(data: unknown): AxiosError {
  const config = { headers: new AxiosHeaders() }
  return new AxiosError('Conflict', 'ERR_BAD_REQUEST', config, null, {
    status: 409,
    statusText: 'Conflict',
    headers: {},
    config,
    data,
  })
}

describe('useCancelAppointment', () => {
  beforeEach(() => {
    cancelMock.mockReset()
  })

  it('opens the dialog for the chosen appointment', () => {
    const { start, isOpen, target, isLate } = useCancelAppointment(vi.fn())

    start(item())

    expect(isOpen.value).toBe(true)
    expect(target.value?.id).toBe(7)
    expect(isLate.value).toBe(false)
  })

  it('shows the cost warning straight away for an appointment within 24 hours (AC-AFS-04a_5)', () => {
    const { start, isLate } = useCancelAppointment(vi.fn())

    start(item({ cancellationIsLate: true }))

    expect(isLate.value).toBe(true)
  })

  it('cancels without confirmation for an on-time cancellation and reports the result', async () => {
    // Arrange
    const result = { id: 7, status: 'Geannuleerd' as const, costsForPatient: false }
    cancelMock.mockResolvedValue(result)
    const onCancelled = vi.fn<(result: CancelAppointmentResult) => void>()
    const { start, confirm, isOpen } = useCancelAppointment(onCancelled)
    start(item())

    // Act
    await confirm()

    // Assert
    expect(cancelMock).toHaveBeenCalledWith(7, false)
    expect(onCancelled).toHaveBeenCalledWith(result)
    expect(isOpen.value).toBe(false)
  })

  it('sends the confirmation along after the cost warning was shown', async () => {
    cancelMock.mockResolvedValue({ id: 7, status: 'TeLaatGeannuleerd', costsForPatient: true })
    const { start, confirm } = useCancelAppointment(vi.fn())
    start(item({ cancellationIsLate: true }))

    await confirm()

    expect(cancelMock).toHaveBeenCalledWith(7, true)
  })

  it('switches to the cost warning when the API asks for confirmation, without closing the dialog', async () => {
    // Arrange: de 24-uursgrens is net gepasseerd terwijl het venster open stond
    cancelMock.mockRejectedValue(conflict({ message: 'Bevestig', requiresConfirmation: true }))
    const onCancelled = vi.fn<(result: CancelAppointmentResult) => void>()
    const { start, confirm, isLate, isOpen, error } = useCancelAppointment(onCancelled)
    start(item())

    // Act
    await confirm()

    // Assert
    expect(isLate.value).toBe(true)
    expect(isOpen.value).toBe(true)
    expect(error.value).toBeNull()
    expect(onCancelled).not.toHaveBeenCalled()
  })

  it('shows the message of the API when cancelling is refused', async () => {
    cancelMock.mockRejectedValue(conflict('Deze afspraak is al geannuleerd.'))
    const { start, confirm, error, isOpen } = useCancelAppointment(vi.fn())
    start(item())

    await confirm()

    expect(error.value).toBe('Deze afspraak is al geannuleerd.')
    expect(isOpen.value).toBe(true)
  })

  it('does nothing when confirm is called without a chosen appointment', async () => {
    const { confirm } = useCancelAppointment(vi.fn())

    await confirm()

    expect(cancelMock).not.toHaveBeenCalled()
  })

  it('closes the dialog and clears the error', async () => {
    cancelMock.mockRejectedValue(conflict('Fout'))
    const { start, confirm, close, isOpen, error } = useCancelAppointment(vi.fn())
    start(item())
    await confirm()

    close()

    expect(isOpen.value).toBe(false)
    expect(error.value).toBeNull()
  })

  it('cannot be closed or confirmed twice while busy', async () => {
    // Arrange: een aanroep die nog niet klaar is
    let resolve!: (value: { id: number; status: 'Geannuleerd'; costsForPatient: boolean }) => void
    cancelMock.mockReturnValue(new Promise((r) => (resolve = r)))
    const { start, confirm, close, isOpen } = useCancelAppointment(vi.fn())
    start(item())

    // Act
    const pending = confirm()
    close()
    await confirm()

    // Assert
    expect(isOpen.value).toBe(true)
    expect(cancelMock).toHaveBeenCalledTimes(1)
    resolve({ id: 7, status: 'Geannuleerd', costsForPatient: false })
    await pending
    expect(isOpen.value).toBe(false)
  })
})
