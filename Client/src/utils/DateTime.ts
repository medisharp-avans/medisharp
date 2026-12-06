const DUTCH_TIME_ZONE = 'Europe/Amsterdam'

export function toDateInputValue(date: Date): string {
  const y = date.getFullYear()
  const m = String(date.getMonth() + 1).padStart(2, '0')
  const d = String(date.getDate()).padStart(2, '0')
  return `${y}-${m}-${d}`
}

export function toDutchDateKey(value: string): string {
  return new Intl.DateTimeFormat('sv-SE', { timeZone: DUTCH_TIME_ZONE }).format(new Date(value))
}

export function formatTime(value: string): string {
  return new Intl.DateTimeFormat('nl-NL', {
    hour: '2-digit',
    minute: '2-digit',
    timeZone: DUTCH_TIME_ZONE,
  }).format(new Date(value))
}
