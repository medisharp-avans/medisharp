import type { SpecialistScheduleInterval } from '@/types/appointment'
import { toDateInputValue, toDutchDateKey } from '@/utils/DateTime'

export interface CalendarCell {
  dateKey: string
  day: number
  intervals: SpecialistScheduleInterval[]
}

function groupByDay(
  intervals: SpecialistScheduleInterval[],
): Map<string, SpecialistScheduleInterval[]> {
  const map = new Map<string, SpecialistScheduleInterval[]>()
  for (const interval of intervals) {
    const key = toDutchDateKey(interval.startTime)
    const list = map.get(key)
    if (list) list.push(interval)
    else map.set(key, [interval])
  }
  return map
}

export function buildCalendarCells(
  visibleMonth: Date,
  intervals: SpecialistScheduleInterval[] | null,
): Array<CalendarCell | null> {
  const year = visibleMonth.getFullYear()
  const month = visibleMonth.getMonth()
  const firstDayOffset = (new Date(year, month, 1).getDay() + 6) % 7
  const daysInMonth = new Date(year, month + 1, 0).getDate()
  const intervalsByDay = groupByDay(intervals ?? [])

  const cells: Array<CalendarCell | null> = Array.from({ length: firstDayOffset }, () => null)

  for (let day = 1; day <= daysInMonth; day += 1) {
    const dateKey = toDateInputValue(new Date(year, month, day))
    cells.push({ dateKey, day, intervals: intervalsByDay.get(dateKey) ?? [] })
  }

  while (cells.length % 7 !== 0) cells.push(null)

  return cells
}
