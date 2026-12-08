import { describe, expect, it, vi } from 'vitest'
import { formatDate, formatTime } from '../dateFormat'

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

  it('returns a dash for an invalid date', () => {
    const result = formatDate('ongeldige-datum')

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
