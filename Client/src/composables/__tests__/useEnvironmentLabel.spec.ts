import { describe, it, expect } from 'vitest'
import { getEnvironmentLabel } from '@/composables/useEnvironmentLabel'

describe('getEnvironmentLabel', () => {
  it('shows a blue Acceptance label on staging', () => {
    const label = getEnvironmentLabel('Staging')
    expect(label?.text).toBe('Acceptance')
    expect(label?.classes).toContain('blue')
  })

  it('shows a red Testing label on test', () => {
    const label = getEnvironmentLabel('Test')
    expect(label?.text).toBe('Testing')
    expect(label?.classes).toContain('red')
  })

  it('ignores case and surrounding spaces', () => {
    expect(getEnvironmentLabel(' staging ')?.text).toBe('Acceptance')
  })

  it('shows nothing on production or when the variable is missing', () => {
    expect(getEnvironmentLabel('Production')).toBeNull()
    expect(getEnvironmentLabel('')).toBeNull()
    expect(getEnvironmentLabel(undefined)).toBeNull()
  })
})
