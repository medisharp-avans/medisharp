import { afterEach, beforeEach, expect, it, vi } from 'vitest'
import { createPinia, setActivePinia } from 'pinia'
import { useAuthStore } from '@/stores/auth'
import type { ReferralDraft } from '@/types/referrals'
import { createReferral } from '../referrals'
import { resetApiTransport, useApiTransport } from './mockApiTransport'

afterEach(resetApiTransport)

beforeEach(() => {
  setActivePinia(createPinia())
  const auth = useAuthStore()
  auth.token = 'test-access-token'
  auth.expiresAt = new Date(Date.now() + 120_000).toISOString()
})

it('verstuurt bijlagen als multipart zonder een eigen boundary-header', async () => {
  const fetchMock = vi.fn<typeof fetch>().mockResolvedValue(new Response(null, { status: 201 }))
  useApiTransport(fetchMock)
  const file = new File(['%PDF-1.4\n%%EOF'], 'test.pdf', { type: 'application/pdf' })
  await createReferral(draft, [file])
  const [url, options] = fetchMock.mock.calls[0]!
  expect(url).toBe('/api/referrals/with-attachments')
  const headers = new Headers(options?.headers)
  expect(headers.has('Content-Type')).toBe(false)
  expect(headers.get('Authorization')).toBe('Bearer test-access-token')
  const form = options?.body as FormData
  expect(form.get('referral')).toBe(JSON.stringify(draft))
  expect(form.getAll('attachments')).toHaveLength(1)
})
const draft = {
  bsn: '000000001',
  patientFirstName: 'Fictieve',
  patientLastName: 'Patiënt',
} as ReferralDraft

it('verstuurt invoer in de body en accepteert uitsluitend 201 als bevestiging', async () => {
  const fetchMock = vi.fn<typeof fetch>().mockResolvedValue(new Response(null, { status: 201 }))
  useApiTransport(fetchMock)
  expect(await createReferral(draft)).toEqual({ saved: true, planned: false })
  expect(fetchMock).toHaveBeenCalledWith(
    '/api/referrals',
    expect.objectContaining({
      method: 'POST',
      body: JSON.stringify(draft),
    }),
  )
})

it('geeft door dat de server de afspraak heeft ingepland', async () => {
  const body = { id: 3, status: 'Ingepland', createdAtUtc: '2026-12-09T19:47:07Z' }
  useApiTransport(
    vi.fn<typeof fetch>().mockResolvedValue(new Response(JSON.stringify(body), { status: 201 })),
  )
  expect(await createReferral(draft)).toEqual({ saved: true, planned: true })
})

it('verstuurt geen gegevens wanneer de sessie verlopen is', async () => {
  useAuthStore().token = null
  useAuthStore().refreshToken = null
  const fetchMock = vi.fn<typeof fetch>()
  useApiTransport(fetchMock)

  const result = await createReferral(draft)
  expect(result.saved).toBe(false)
  expect(fetchMock).not.toHaveBeenCalled()
})

it('geeft veldnamen door zonder aangeleverde servertekst te tonen', async () => {
  useApiTransport(
    vi.fn().mockResolvedValue({
      status: 400,
      json: async () => ({ errors: { bsn: ['Technische of gevoelige servertekst'] } }),
    }),
  )
  expect(await createReferral(draft)).toEqual({
    saved: false,
    fields: ['bsn'],
    fieldMessages: {},
    message: 'Controleer de ingevulde gegevens.',
  })
})

it('toont wel de bekende servertekst bij een veld, en zet de veldnaam in kleine letters', async () => {
  useApiTransport(
    vi.fn().mockResolvedValue({
      status: 400,
      json: async () => ({
        errors: {
          PatientEmailAddress: ['Dit e-mailadres hoort al bij een andere patiënt'],
          Bsn: ['Technische of gevoelige servertekst'],
        },
      }),
    }),
  )
  expect(await createReferral(draft)).toEqual({
    saved: false,
    fields: ['patientEmailAddress', 'bsn'],
    fieldMessages: { patientEmailAddress: 'Dit e-mailadres hoort al bij een andere patiënt' },
    message: 'Controleer de ingevulde gegevens.',
  })
})

it.each([404, 500, 200])('behandelt status %s niet als opgeslagen', async (status) => {
  useApiTransport(vi.fn().mockResolvedValue({ status }))
  expect((await createReferral(draft)).saved).toBe(false)
})

it('meldt dat opslag onzeker is wanneer de verbinding wegvalt', async () => {
  useApiTransport(vi.fn().mockRejectedValue(new Error('Verbindingsdetails')))
  const result = await createReferral(draft)
  expect(result.saved).toBe(false)
  expect(JSON.stringify(result)).toContain('voordat je opnieuw verstuurt')
  expect(JSON.stringify(result)).not.toContain('Verbindingsdetails')
})

it('geeft een herkenbare melding bij een BSN-conflict', async () => {
  useApiTransport(vi.fn().mockResolvedValue(new Response(null, { status: 409 })))
  expect(await createReferral(draft)).toMatchObject({
    saved: false,
    fields: ['bsn'],
    fieldMessages: { bsn: expect.stringContaining('Zoek de patiënt op naam') },
    message: expect.stringContaining('Zoek de patiënt op naam'),
  })
})
