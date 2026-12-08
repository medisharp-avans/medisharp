import { afterEach, beforeEach, expect, it, vi } from 'vitest'
import { createPinia, setActivePinia } from 'pinia'
import { useAuthStore } from '@/stores/auth'
import { getSpecialisms, getTreatments } from '../treatmentCatalog'
import { resetApiTransport, useApiTransport } from './mockApiTransport'

beforeEach(() => {
  setActivePinia(createPinia())
  const auth = useAuthStore()
  auth.token = 'test-token'
  auth.expiresAt = new Date(Date.now() + 120_000).toISOString()
})
afterEach(resetApiTransport)

it('haalt de specialismen op via de bestaande API-client', async () => {
  const request = vi.fn<typeof fetch>().mockResolvedValue(new Response(JSON.stringify(['KNO'])))
  useApiTransport(request)
  expect(await getSpecialisms()).toEqual(['KNO'])
  expect(request).toHaveBeenCalledWith(
    '/api/treatments/specialties',
    expect.objectContaining({ method: 'GET' }),
  )
  expect(new Headers(request.mock.lastCall?.[1]?.headers).get('Authorization')).toBe(
    'Bearer test-token',
  )
})

it('haalt codes voor het gekozen specialisme op en behoudt verschillende codes met dezelfde omschrijving', async () => {
  const choices = [
    { code: 'Z0005', description: 'Consult oren', durationInQuarters: 3 },
    { code: 'Z0072', description: 'Consult oren', durationInQuarters: 4 },
  ]
  const request = vi.fn<typeof fetch>().mockResolvedValue(new Response(JSON.stringify(choices)))
  useApiTransport(request)
  const signal = new AbortController().signal
  expect(await getTreatments('KNO', signal)).toEqual(choices)
  expect(request).toHaveBeenCalledWith(
    '/api/treatments?specialism=KNO',
    expect.objectContaining({ signal }),
  )
  expect(new Headers(request.mock.lastCall?.[1]?.headers).get('Authorization')).toBe(
    'Bearer test-token',
  )
})

it('meldt aan de aanroeper dat de behandelcatalogus onbereikbaar is', async () => {
  useApiTransport(vi.fn<typeof fetch>().mockResolvedValue(new Response(null, { status: 500 })))
  await expect(getTreatments('KNO')).rejects.toMatchObject({ response: { status: 500 } })
})
