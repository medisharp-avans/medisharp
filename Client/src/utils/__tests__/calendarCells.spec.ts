import { describe, expect, it } from 'vitest'
import { buildCalendarCells } from '@/utils/calendarCells'
import type { SpecialistScheduleInterval } from '@/types/appointment'

describe('buildCalendarCells', () => {
  it('bouwt de kalender voor juni 2026 op met weekrijen van zeven cellen', () => {
    const cells = buildCalendarCells(new Date(2026, 5, 1), null)

    expect(cells).toHaveLength(35)
    expect(cells[0]).toEqual({
      dateKey: '2026-06-01',
      day: 1,
      intervals: [],
    })
    expect(cells.slice(30).every((cell) => cell === null)).toBe(true)
  })

  it('plaatst een interval op de juiste Nederlandse kalenderdag', () => {
    const interval: SpecialistScheduleInterval = {
      startTime: '2026-06-01T23:30:00Z',
      endTime: '2026-06-02T00:30:00Z',
    }

    const cells = buildCalendarCells(new Date(2026, 5, 1), [interval])

    expect(cells.find((cell) => cell?.dateKey === '2026-06-01')?.intervals).toHaveLength(0)
    expect(cells.find((cell) => cell?.dateKey === '2026-06-02')?.intervals).toEqual([interval])
  })
})
