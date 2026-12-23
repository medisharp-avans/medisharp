/**
 * Formats an ISO date-time string into a localized Dutch date and time string
 * (medium date format and short time format, e.g., "22 dec 2026, 23:52").
 *
 * @param isoString - An ISO 8601 date-time string parseable by `Date`.
 * @returns The formatted date and time string in `nl-NL` locale, or `null` when missing or invalid.
 */
export function formatDate(isoString?: string | null): string | null {
  if (!isoString) return null

  const date = new Date(isoString)
  if (Number.isNaN(date.getTime())) return null

  return new Intl.DateTimeFormat('nl-NL', {
    dateStyle: 'medium',
    timeStyle: 'short',
  }).format(date)
}

/**
 * Formats a byte count into a human-readable file size string using binary units
 * (`B`, rounded `KB`, or one-decimal `MB`).
 *
 * @param bytes - The size in bytes.
 * @returns A human-readable size string such as `"512 B"`, `"42 KB"`, or `"1.5 MB"`.
 */
export function formatSize(bytes: number) {
  if (bytes < 1024) return `${bytes} B`
  const kb = bytes / 1024
  if (kb < 1024) return `${Math.round(kb)} KB`
  return `${(kb / 1024).toFixed(1)} MB`
}
