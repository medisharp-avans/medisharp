import type { SpecialistScheduleInterval } from '@/types/appointment'
import { toDutchDateKey } from '@/utils/dateFormat'

const dutchTimeFormatter = new Intl.DateTimeFormat('en-GB', {
  timeZone: 'Europe/Amsterdam',
  hour: '2-digit',
  minute: '2-digit',
  second: '2-digit',
  hourCycle: 'h23',
})

export interface CalendarCell {
  dateKey: string
  day: number
  intervals: SpecialistScheduleInterval[]
}

function endsAtDutchMidnight(value: string): boolean {
  const parts = dutchTimeFormatter.formatToParts(new Date(value))
  return ['hour', 'minute', 'second'].every(
    (type) => parts.find((part) => part.type === type)?.value === '00',
  )
}

export function buildCalendarCells(
  visibleMonth: Date,
  intervals: SpecialistScheduleInterval[] | null,
): Array<CalendarCell | null> {
  const year = visibleMonth.getFullYear()
  const month = visibleMonth.getMonth()
  const firstDayOffset = (new Date(year, month, 1).getDay() + 6) % 7
  const daysInMonth = new Date(year, month + 1, 0).getDate()
  const datedIntervals = (intervals ?? []).map((interval) => ({
    interval,
    startDate: toDutchDateKey(interval.startTime),
    endDate: toDutchDateKey(interval.endTime),
    endAtMidnight: endsAtDutchMidnight(interval.endTime),
  }))

  const cells: Array<CalendarCell | null> = Array.from({ length: firstDayOffset }, () => null)

  for (let day = 1; day <= daysInMonth; day += 1) {
    const dateKey = `${year}-${String(month + 1).padStart(2, '0')}-${String(day).padStart(2, '0')}`
    const dayIntervals = datedIntervals
      .filter(
        ({ startDate, endDate, endAtMidnight }) =>
          startDate <= dateKey && (dateKey < endDate || (dateKey === endDate && !endAtMidnight)),
      )
      .map(({ interval }) => interval)

    cells.push({ dateKey, day, intervals: dayIntervals })
  }

  while (cells.length % 7 !== 0) cells.push(null)

  return cells
}
