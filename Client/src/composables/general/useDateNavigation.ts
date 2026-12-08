import { ref } from 'vue'

function getLocalDate(): string {
  const today = new Date()
  const year = today.getFullYear()
  const month = String(today.getMonth() + 1).padStart(2, '0')
  const day = String(today.getDate()).padStart(2, '0')

  return `${year}-${month}-${day}`
}

export function useDateNavigation(initialDate = getLocalDate()) {
  const selectedDate = ref(initialDate)

  function isValidDate(value: string): boolean {
    if (!/^\d{4}-\d{2}-\d{2}$/.test(value)) return false

    const [year, month, day] = value.split('-').map(Number)

    if (!year || !month || !day) return false

    const date = new Date(year, month - 1, day)

    return date.getFullYear() === year && date.getMonth() === month - 1 && date.getDate() === day
  }

  function changeDay(amount: number): void {
    if (!isValidDate(selectedDate.value)) return

    const [year, month, day] = selectedDate.value.split('-').map(Number)

    const date = new Date(year!, month! - 1, day!)
    date.setDate(date.getDate() + amount)

    selectedDate.value = [
      date.getFullYear(),
      String(date.getMonth() + 1).padStart(2, '0'),
      String(date.getDate()).padStart(2, '0'),
    ].join('-')
  }

  return {
    selectedDate,
    getLocalDate,
    isValidDate,
    changeDay,
  }
}
