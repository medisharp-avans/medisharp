import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { formatDate, formatSize } from '@/utils/formatters'

describe('formatDate', () => {
  beforeEach(() => {
    vi.stubEnv('TZ', 'Europe/Amsterdam')
  })

  afterEach(() => {
    vi.unstubAllEnvs()
  })

  it('formats a valid ISO string in nl-NL medium date and short time format', () => {
    const result = formatDate('2026-12-22T22:52:00.000Z')

    expect(result).toBe('22 dec 2026, 23:52')
  })

  it('accounts for summer time (CEST) when formatting an ISO string', () => {
    const result = formatDate('2026-07-15T10:05:00.000Z')

    expect(result).toBe('15 jul 2026, 12:05')
  })

  it('pads single-digit hours and minutes', () => {
    const result = formatDate('2026-01-05T08:03:00.000Z')

    expect(result).toBe('5 jan 2026, 09:03')
  })

  it('returns null when input is null, undefined, or empty', () => {
    expect(formatDate(null)).toBeNull()
    expect(formatDate(undefined)).toBeNull()
    expect(formatDate('')).toBeNull()
  })

  it('returns null for an invalid date string', () => {
    expect(formatDate('niet-een-datum')).toBeNull()
    expect(formatDate('2026-99-99T99:99:99Z')).toBeNull()
  })
})

describe('formatSize', () => {
  it('formats values below 1024 bytes in B', () => {
    expect(formatSize(0)).toBe('0 B')
    expect(formatSize(512)).toBe('512 B')
    expect(formatSize(1023)).toBe('1023 B')
  })

  it('formats values from 1024 bytes up to less than 1024 KB in rounded KB', () => {
    expect(formatSize(1024)).toBe('1 KB')
    expect(formatSize(1536)).toBe('2 KB')
    expect(formatSize(42 * 1024)).toBe('42 KB')
    expect(formatSize(1024 * 1024 - 1)).toBe('1024 KB')
  })

  it('formats values of 1 MB and above in MB with one decimal', () => {
    expect(formatSize(1024 * 1024)).toBe('1.0 MB')
    expect(formatSize(1.5 * 1024 * 1024)).toBe('1.5 MB')
    expect(formatSize(2.36 * 1024 * 1024)).toBe('2.4 MB')
  })
})
