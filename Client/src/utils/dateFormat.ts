import { useDateNavigation } from '@/composables/general/useDateNavigation'

const { isValidDate } = useDateNavigation()

export function formatTime(dateTime: string): string {
  return new Intl.DateTimeFormat('nl-NL', {
    hour: '2-digit',
    minute: '2-digit',
  }).format(new Date(dateTime))
}

export function formatDate(value: string): string {
  if (!isValidDate(value)) return '—'

  const [year, month, day] = value.split('-').map(Number)

  if (!year || !month || !day) return '—'

  return new Intl.DateTimeFormat('nl-NL', {
    dateStyle: 'long',
  }).format(new Date(year, month - 1, day))
}
