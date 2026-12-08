import { describe, expect, it } from 'vitest'
import { toDateInputValue, toDutchDateKey, formatTime } from '@/utils/DateTime'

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

describe('formatTime', () => {
  it('formats the time to Dutch time', () => {
    expect(formatTime('2026-12-08T14:30:00Z')).toBe('15:30')
  })
})
