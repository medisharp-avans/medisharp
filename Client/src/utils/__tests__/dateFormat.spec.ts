import { describe, expect, it, vi } from 'vitest'
import {
  formatDate,
  formatTime,
  formatDateTime,
  toDateInputValue,
  toDutchDateKey,
  formatDutchTime,
} from '../dateFormat'

vi.mock('@/composables/general/useDateNavigation', () => ({
  useDateNavigation: () => ({
    isValidDate: (value: string) => value === '2026-12-08',
  }),
}))

describe('formatTime', () => {
  it('formats a time into hours and minutes', () => {
    const result = formatTime('2026-12-08T09:05:00')

    expect(result).toBe('09:05')
  })

  it('formats single-digit hours and minutes correctly', () => {
    const result = formatTime('2026-12-08T08:03:00')

    expect(result).toBe('08:03')
  })
})

describe('formatDate', () => {
  it('formats a valid date in the Dutch date format', () => {
    const result = formatDate('2026-12-08')

    expect(result).toBe('8 december 2026')
  })

  it('returns a dash for a null value', () => {
    const result = formatDate(null)

    expect(result).toBe('—')
  })

  it('returns a dash for an invalid date', () => {
    const result = formatDateTime('ongeldige-datum')

    expect(result).toBe('—')
  })

  it('returns a dash for an invalid month', () => {
    const result = formatDate('2026-13-08')

    expect(result).toBe('—')
  })

  it('returns a dash for an invalid day', () => {
    const result = formatDate('2026-12-32')

    expect(result).toBe('—')
  })
})

describe('formatDateTime', () => {
  it('formats a valid date and time together', () => {
    const result = formatDateTime('2026-12-08T09:05:00')

    expect(result).toBe('8 december 2026 09:05')
  })

  it('returns a dash for a null value', () => {
    const result = formatDateTime(null)

    expect(result).toBe('—')
  })

  it('returns a dash for an invalid date', () => {
    const result = formatDateTime('ongeldige-datum')

    expect(result).toBe('—')
  })
})

describe('toDateInputValue', () => {
  it('converts a Date object into a YYYY-MM-DD string', () => {
    const date = new Date(2026, 11, 8)
    expect(toDateInputValue(date)).toBe('2026-12-08')
  })
})

describe('toDutchDateKey', () => {
  it('converts a date to the dutch date format', () => {
    expect(toDutchDateKey('2026-12-06T23:30:00Z')).toBe('2026-12-07')
  })
})

describe('formatDutchTime', () => {
  it('formats the time to Dutch time', () => {
    expect(formatDutchTime('2026-12-08T14:30:00Z')).toBe('15:30')
  })
})
