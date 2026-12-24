import { beforeEach, vi } from 'vitest'
import { Feature, features } from '@/features'

// Toasts are not rendered in unit tests; tests check the calls on `toast` from 'vue-sonner'.
vi.mock('vue-sonner', async (importOriginal) => ({
  ...(await importOriginal<typeof import('vue-sonner')>()),
  toast: {
    success: vi.fn<(message: string, options?: object) => void>(),
    error: vi.fn<(message: string, options?: object) => void>(),
    dismiss: vi.fn<(id?: number | string) => void>(),
  },
}))

// Zoals in Development: alle features aan, tenzij een test ze zelf uitzet.
beforeEach(() => {
  vi.clearAllMocks()
  for (const feature of Object.values(Feature)) features[feature] = true
})
