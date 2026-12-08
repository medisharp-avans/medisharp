import { describe, expect, it, vi, afterEach } from 'vitest'
import { useDateNavigation } from '../useDateNavigation'

describe('getLocalDate', () => {
  afterEach(() => {
    vi.useRealTimers()
  })

  it('returns the current local date in YYYY-MM-DD format', () => {
    vi.useFakeTimers()
    vi.setSystemTime(new Date(2026, 11, 8))

    const { getLocalDate } = useDateNavigation()

    expect(getLocalDate()).toBe('2026-12-08')
  })
})

describe('useDateNavigation', () => {
  it('uses the current local date as the initial selected date', () => {
    vi.useFakeTimers()
    vi.setSystemTime(new Date(2026, 11, 8))

    const { selectedDate } = useDateNavigation()

    expect(selectedDate.value).toBe('2026-12-08')

    vi.useRealTimers()
  })

  it('uses the provided initial date', () => {
    const { selectedDate } = useDateNavigation('2026-12-15')

    expect(selectedDate.value).toBe('2026-12-15')
  })

  describe('isValidDate', () => {
    const { isValidDate } = useDateNavigation()

    it('returns true for a valid date', () => {
      expect(isValidDate('2026-12-08')).toBe(true)
    })

    it('returns false for an invalid date format', () => {
      expect(isValidDate('08-12-2026')).toBe(false)
    })

    it('returns false for an invalid month', () => {
      expect(isValidDate('2026-13-08')).toBe(false)
    })

    it('returns false for an invalid day', () => {
      expect(isValidDate('2026-12-32')).toBe(false)
    })

    it('returns false for a non-existing date', () => {
      expect(isValidDate('2026-02-29')).toBe(false)
    })

    it('returns false for an empty value', () => {
      expect(isValidDate('')).toBe(false)
    })
  })

  describe('changeDay', () => {
    it('moves the selected date one day forward', () => {
      const { selectedDate, changeDay } = useDateNavigation('2026-12-08')

      changeDay(1)

      expect(selectedDate.value).toBe('2026-12-09')
    })

    it('moves the selected date one day backward', () => {
      const { selectedDate, changeDay } = useDateNavigation('2026-12-08')

      changeDay(-1)

      expect(selectedDate.value).toBe('2026-12-07')
    })

    it('moves to the next month when the current month ends', () => {
      const { selectedDate, changeDay } = useDateNavigation('2026-12-31')

      changeDay(1)

      expect(selectedDate.value).toBe('2027-01-01')
    })

    it('moves to the previous month when the current month starts', () => {
      const { selectedDate, changeDay } = useDateNavigation('2026-12-01')

      changeDay(-1)

      expect(selectedDate.value).toBe('2026-11-30')
    })

    it('does not change the date when the selected date is invalid', () => {
      const { selectedDate, changeDay } = useDateNavigation('invalid-date')

      changeDay(1)

      expect(selectedDate.value).toBe('invalid-date')
    })
  })
})
