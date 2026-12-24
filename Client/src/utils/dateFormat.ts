import { useDateNavigation } from '@/composables/general/useDateNavigation'

const { isValidDate } = useDateNavigation()

export function formatTime(dateTime: string): string {
  const parsed = new Date(dateTime)
  if (Number.isNaN(parsed.getTime())) {
    return '—'
  }

  return new Intl.DateTimeFormat('nl-NL', {
    hour: '2-digit',
    minute: '2-digit',
  }).format(parsed)
}

export function formatDate(value: string | null): string {
  if (!value) return '—'

  const date = value.split('T')[0]

  if (!date || !isValidDate(date)) return '—'

  const [year, month, day] = date.split('-').map(Number)

  if (!year || !month || !day) return '—'

  return new Intl.DateTimeFormat('nl-NL', {
    dateStyle: 'long',
  }).format(new Date(year, month - 1, day))
}

export function formatDateTime(value: string | null): string {
  if (!value) return '—'

  const formattedDate = formatDate(value)
  if (formattedDate === '—') return '—'

  return `${formattedDate} ${formatTime(value)}`
}
