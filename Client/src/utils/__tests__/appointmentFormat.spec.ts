import { describe, it, expect } from 'vitest'
import { AxiosError, AxiosHeaders } from 'axios'
import {
  appointmentDescription,
  counterpartColumns,
  formatAppointmentDate,
  formatAppointmentTime,
  isLateCancellationConfirmationRequired,
  slotLabel,
  statusBadgeClass,
  statusLabel,
} from '@/utils/appointmentFormat'
import type { AppointmentOverviewItem } from '@/types/appointmentOverview'

function axiosError(status: number, data: unknown): AxiosError {
  const config = { headers: new AxiosHeaders() }
  return new AxiosError('Request failed', 'ERR_BAD_REQUEST', config, null, {
    status,
    statusText: '',
    headers: {},
    config,
    data,
  })
}

const item: AppointmentOverviewItem = {
  id: 1,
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
}

describe('statusLabel', () => {
  it('shows a readable label for every status', () => {
    expect(statusLabel('Ingepland')).toBe('Gepland')
    expect(statusLabel('Geannuleerd')).toBe('Geannuleerd')
    expect(statusLabel('Voltooid')).toBe('Afgerond')
    expect(statusLabel('TeLaatGeannuleerd')).toBe('Te laat geannuleerd')
  })
})

describe('statusBadgeClass', () => {
  it('uses a different colour for a late cancellation than for a normal cancellation', () => {
    expect(statusBadgeClass('TeLaatGeannuleerd')).not.toBe(statusBadgeClass('Geannuleerd'))
  })

  it('falls back to grey for an unknown status', () => {
    // Arrange: een status die de client (nog) niet kent
    const unknown = 'Onbekend' as never

    // Act & Assert
    expect(statusBadgeClass(unknown)).toBe('bg-gray-200 text-gray-900')
    expect(statusLabel(unknown)).toBe('Onbekend')
  })
})

describe('formatAppointmentDate and formatAppointmentTime', () => {
  it('formats the date in Dutch', () => {
    expect(formatAppointmentDate('2027-01-12T10:00:00')).toContain('12 jan')
  })

  it('formats the start and end time', () => {
    expect(formatAppointmentTime('2027-01-12T10:00:00', '2027-01-12T11:00:00')).toBe(
      '10:00 – 11:00',
    )
  })
})

describe('slotLabel', () => {
  it('shows date and time of a slot for the reschedule list', () => {
    const label = slotLabel({ startTime: '2027-01-19T11:00:00', endTime: '2027-01-19T12:00:00' })

    expect(label).toContain('19 jan')
    expect(label).toContain('11:00 – 12:00')
  })
})

describe('counterpartColumns', () => {
  it('shows the specialist to a patient', () => {
    expect(counterpartColumns('Patient')).toEqual(['specialist'])
  })

  it('shows the patient to a specialist', () => {
    expect(counterpartColumns('Specialist')).toEqual(['patient'])
  })

  it('shows both to a hospital employee', () => {
    expect(counterpartColumns('Ziekenhuismedewerker')).toEqual(['patient', 'specialist'])
  })
})

describe('appointmentDescription', () => {
  it('names date, time and specialist, so a screen reader knows which appointment a button is for', () => {
    const text = appointmentDescription(item)

    expect(text).toContain('12 jan')
    expect(text).toContain('10:00 – 11:00')
    expect(text).toContain('Dr. De Vries')
  })
})

describe('isLateCancellationConfirmationRequired', () => {
  it('is true for a 409 that asks for confirmation', () => {
    expect(
      isLateCancellationConfirmationRequired(
        axiosError(409, { message: 'Bevestig', requiresConfirmation: true }),
      ),
    ).toBe(true)
  })

  it('is false for a 409 without the confirmation flag', () => {
    expect(
      isLateCancellationConfirmationRequired(axiosError(409, 'Deze afspraak is al geannuleerd.')),
    ).toBe(false)
    expect(isLateCancellationConfirmationRequired(axiosError(409, { message: 'x' }))).toBe(false)
  })

  it('is false for other status codes and other errors', () => {
    expect(
      isLateCancellationConfirmationRequired(axiosError(403, { requiresConfirmation: true })),
    ).toBe(false)
    expect(isLateCancellationConfirmationRequired(new Error('netwerk'))).toBe(false)
  })
})
