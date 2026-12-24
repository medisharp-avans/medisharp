import { describe, expect, it } from 'vitest'
import { formatAmount } from '@/utils/numberformat'

describe('formatAmount', () => {
  it('formats a whole amount in euros', () => {
    const result = formatAmount(100)

    expect(result).toBe('€ 100,00')
  })

  it('formats an amount with decimal places', () => {
    const result = formatAmount(12.5)

    expect(result).toBe('€ 12,50')
  })

  it('formats zero as an amount in euros', () => {
    const result = formatAmount(0)

    expect(result).toBe('€ 0,00')
  })

  it('formats negative amounts correctly', () => {
    const result = formatAmount(-25.5)

    expect(result).toBe('€ -25,50')
  })

  it('formats large amounts with thousand separators', () => {
    const result = formatAmount(1234567.89)

    expect(result).toBe('€ 1.234.567,89')
  })
})
