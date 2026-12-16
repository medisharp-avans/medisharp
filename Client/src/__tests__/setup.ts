import { beforeEach } from 'vitest'
import { Feature, features } from '@/features'

// Zoals in Development: alle features aan, tenzij een test ze zelf uitzet.
beforeEach(() => {
  for (const feature of Object.values(Feature)) features[feature] = true
})
