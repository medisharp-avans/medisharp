import { afterEach, expect, it, vi } from 'vitest'
import { flushPromises, mount } from '@vue/test-utils'
import { createPinia } from 'pinia'
import { useAuthStore } from '@/stores/auth'
import { resetApiTransport, useApiTransport } from '@/services/__tests__/mockApiTransport'
import ReferralCreateView from '../ReferralCreateView.vue'

afterEach(() => {
  resetApiTransport()
  vi.unstubAllGlobals()
})

async function setup(status = 201, delayed = false) {
  let finish: (() => void) | undefined
  const post = vi.fn<() => Promise<Response>>(() =>
    delayed
      ? new Promise<Response>((resolve) => {
          finish = () => resolve(new Response(null, { status }))
        })
      : Promise.resolve(new Response(JSON.stringify({ errors: { bsn: ['Invalid'] } }), { status })),
  )
  vi.stubGlobal(
    'fetch',
    vi.fn((url: string, options?: RequestInit) => {
      if (options?.method === 'POST') return post()
      if (url === '/api/referrals/options') {
        return Promise.resolve(
          new Response(
            JSON.stringify({
              medication: ['Paracetamol', 'Metformine'],
              allergies: ['Pinda'],
            }),
          ),
        )
      }
      return Promise.resolve(
        new Response(
          JSON.stringify(
            url.includes('specialties')
              ? ['KNO', 'Oogheelkunde']
              : [
                  {
                    code: 'Z0005',
                    description: 'Consult',
                    durationInQuarters: 3,
                  },
                ],
          ),
        ),
      )
    }),
  )
  useApiTransport(fetch)
  const pinia = createPinia()
  const auth = useAuthStore(pinia)
  auth.token = 'test-access-token'
  auth.expiresAt = new Date(Date.now() + 120_000).toISOString()
  const wrapper = mount(ReferralCreateView, {
    global: { plugins: [pinia], stubs: { RouterLink: { template: '<a><slot /></a>' } } },
  })
  await flushPromises()
  await wrapper.get('#referral-specialty').setValue('KNO')
  await flushPromises()
  await wrapper.get('#referral-treatment').setValue('Z0005')
  for (const input of wrapper.findAll(
    'input:not([type=file]):not([type=search]):not([data-pending-entry]), textarea',
  )) {
    const values: Record<string, string> = {
      'patient-bsn': '000000000',
      'patient-name-prefix': '',
      'patient-postal-code': '1234 AB',
      'patient-email': 'test@example.invalid',
    }
    await input.setValue(values[input.attributes('id') ?? ''] ?? 'Fictief')
  }
  await wrapper.get('#referral-medication').setValue('Geen medicatie')
  await wrapper.get('#referral-allergies').setValue('Geen bekende allergieën')
  return { wrapper, post, finish: () => finish?.() }
}

it('zoekt alleen op achternaam en vult de gekozen patiënt in', async () => {
  const { wrapper } = await setup()
  const fetchMock = vi.mocked(fetch)
  const patient = {
    bsn: '012345678',
    patientFirstName: 'Sam',
    patientNamePrefix: 'van',
    patientLastName: 'Dalen',
    patientPostalCode: '1234 AB',
    patientHouseNumber: '12A',
    patientPhoneNumber: null,
    patientEmailAddress: 'patient@example.test',
  }
  fetchMock.mockResolvedValueOnce(
    new Response(
      JSON.stringify([patient, { ...patient, bsn: '022345678', patientPostalCode: '5678 CD' }]),
    ),
  )

  const search = wrapper.get('#patient-last-name-search')
  await search.setValue('Dal')
  await search.trigger('keydown', { key: 'Enter' })
  await flushPromises()

  expect(fetchMock).toHaveBeenLastCalledWith(
    '/api/referrals/patient-lookup',
    expect.objectContaining({
      body: JSON.stringify({ lastName: 'Dal', offset: 0 }),
      method: 'POST',
    }),
  )
  const value = (id: string) => wrapper.get<HTMLInputElement>(id).element.value
  const matches = wrapper
    .findAll('button')
    .filter((button) => button.text().includes('Sam van Dalen'))
  expect(matches).toHaveLength(2)
  await matches[1]!.trigger('click')
  expect(value('#patient-bsn')).toBe('022345678')
  expect(value('#patient-first-name')).toBe('Sam')
  expect(value('#patient-name-prefix')).toBe('van')
  expect(value('#patient-last-name')).toBe('Dalen')
  expect(value('#patient-postal-code')).toBe('5678 CD')
  expect(value('#patient-house-number')).toBe('12A')
  expect(value('#patient-phone')).toBe('')
  expect(value('#patient-email')).toBe('patient@example.test')
  await wrapper.get('#patient-bsn').setValue('012345679')
  expect(value('#patient-first-name')).toBe('')
  expect(value('#patient-last-name')).toBe('')
  expect(value('#patient-email')).toBe('')
  wrapper.unmount()
})

it('laat een huisarts zonder zoekresultaten handmatig doorgaan', async () => {
  const { wrapper, post } = await setup()
  vi.mocked(fetch).mockResolvedValueOnce(new Response('[]'))

  await wrapper.get('#patient-last-name-search').setValue('Onbekend')
  await wrapper.get('#patient-lookup').trigger('click')
  await flushPromises()

  expect(wrapper.get('[role="status"]').text()).toContain('Geen patiënt gevonden')
  await wrapper.get('#patient-last-name').setValue('Nieuwe testpatiënt')
  await wrapper.get('form').trigger('submit')
  await flushPromises()
  expect(post).toHaveBeenCalledOnce()
  wrapper.unmount()
})

it('toont volgende patiënten met dezelfde achternaam', async () => {
  const { wrapper } = await setup()
  const requests = vi.mocked(fetch)
  const patient = {
    patientNamePrefix: null,
    patientLastName: 'Dalen',
    patientPostalCode: '1234 AB',
    patientHouseNumber: '12',
    patientPhoneNumber: null,
    patientEmailAddress: 'patient@example.test',
  }
  requests.mockResolvedValueOnce(
    new Response(
      JSON.stringify(
        Array.from({ length: 10 }, (_, index) => ({
          ...patient,
          bsn: String(index + 1).padStart(9, '0'),
          patientFirstName: 'Sam',
        })),
      ),
    ),
  )
  requests.mockResolvedValueOnce(
    new Response(JSON.stringify([{ ...patient, bsn: '000000011', patientFirstName: 'Noor' }])),
  )

  await wrapper.get('#patient-last-name-search').setValue('Dalen')
  await wrapper.get('#patient-lookup').trigger('click')
  await flushPromises()
  const more = wrapper.findAll('button').find((button) => button.text() === 'Meer resultaten')
  expect(more).toBeDefined()
  await more!.trigger('click')
  await flushPromises()

  expect(requests).toHaveBeenLastCalledWith(
    '/api/referrals/patient-lookup',
    expect.objectContaining({ body: JSON.stringify({ lastName: 'Dalen', offset: 10 }) }),
  )
  expect(wrapper.text()).toContain('Noor Dalen')
  expect(wrapper.text()).not.toContain('Meer resultaten')
  wrapper.unmount()
})

it('blokkeert dubbele verzending en wist de invoer na bevestiging', async () => {
  const { wrapper, post, finish } = await setup(201, true)
  await wrapper.get('form').trigger('submit')
  await wrapper.get('form').trigger('submit')
  expect(post).toHaveBeenCalledTimes(1)
  expect(wrapper.get('fieldset').attributes('disabled')).toBeDefined()
  finish()
  await flushPromises()
  expect(wrapper.text()).toContain('opgeslagen met status Open')
  expect(wrapper.find('form').exists()).toBe(false)
  wrapper.unmount()
})

it('slaat een verwijzing op zonder telefoonnummer', async () => {
  const { wrapper, post } = await setup()
  const phone = wrapper.get('#patient-phone')
  expect(phone.attributes('required')).toBeUndefined()
  await phone.setValue('')
  await wrapper.get('form').trigger('submit')
  await flushPromises()
  expect(post).toHaveBeenCalledTimes(1)
  expect(wrapper.text()).toContain('opgeslagen met status Open')
  wrapper.unmount()
})

it('weigert een ongeldige postcode en accepteert kleine letters zonder spatie', async () => {
  const { wrapper, post } = await setup()
  const postcode = wrapper.get('#patient-postal-code')
  await postcode.setValue('t')
  await wrapper.get('form').trigger('submit')
  expect(wrapper.get('[role="alert"]').text()).toContain('4 cijfers en 2 letters')
  expect(postcode.attributes('aria-invalid')).toBe('true')
  expect(post).not.toHaveBeenCalled()

  await postcode.setValue('1234ab')
  await wrapper.get('form').trigger('submit')
  await flushPromises()
  expect(post).toHaveBeenCalledOnce()
  wrapper.unmount()
})

it('verstuurt meerdere medicijnen en een zelf toegevoegd allergeen met één verwijsbericht', async () => {
  const { wrapper } = await setup()
  const fetchMock = vi.mocked(fetch)
  const medication = wrapper.get('#referral-medication')
  const allergyChoices = wrapper
    .get('#referral-allergies')
    .findAll('option')
    .map((option) => option.text())
  expect(allergyChoices).toContain('Geen bekende allergieën')
  expect(allergyChoices).not.toContain('Onbekend')
  expect(medication.findAll('option').map((option) => option.text())).toContain('Onbekend')
  await wrapper.get('#referral-medication-search').setValue('para')
  const result = wrapper.findAll('button').find((button) => button.text() === 'Paracetamol')
  expect(result).toBeDefined()
  await result!.trigger('click')
  await medication.setValue('Metformine')
  const custom = wrapper.get('#referral-allergies-custom')
  await custom.setValue('Fictieve stof')
  expect((custom.element as HTMLInputElement).checkValidity()).toBe(false)
  await custom.trigger('keydown', { key: 'Enter' })
  await wrapper.get('#referral-reason').setValue('Reden: klachten. Vraag: onderzoek mogelijk?')
  await wrapper.get('form').trigger('submit')
  await flushPromises()

  const request = fetchMock.mock.calls.find(([, options]) => options?.method === 'POST')?.[1]
  expect(JSON.parse(String(request?.body))).toMatchObject({
    medication: 'Paracetamol\nMetformine',
    allergies: 'Fictieve stof',
    reasonForReferral: 'Reden: klachten. Vraag: onderzoek mogelijk?',
  })
  expect(JSON.parse(String(request?.body))).not.toHaveProperty('clinicalQuestion')
  wrapper.unmount()
})

it.each([400, 409, 500])('behoudt invoer bij status %s en toont een fout', async (status) => {
  const { wrapper } = await setup(status)
  await wrapper.get('form').trigger('submit')
  await flushPromises()
  expect(wrapper.get('[role="alert"]').text()).toBeTruthy()
  expect((wrapper.get('#patient-first-name').element as HTMLInputElement).value).toBe('Fictief')
  expect(wrapper.get('fieldset').attributes('disabled')).toBeUndefined()
  wrapper.unmount()
})

it('weigert witruimte en wist de behandeling bij een ander specialisme', async () => {
  const { wrapper, post } = await setup()
  await wrapper.get('#patient-first-name').setValue('   ')
  await wrapper.get('form').trigger('submit')
  expect(post).not.toHaveBeenCalled()
  expect(wrapper.get('[role="alert"]').text()).toContain('Voornaam')
  await wrapper.get('#referral-specialty').setValue('Oogheelkunde')
  await flushPromises()
  expect((wrapper.get('#referral-treatment').element as HTMLSelectElement).value).toBe('')
  wrapper.unmount()
})

it('zoekt alleen met een achternaam en bewaart geen ongeldig BSN', async () => {
  const { wrapper, post } = await setup()
  const requests = vi.mocked(fetch)
  requests.mockClear()
  await wrapper.get('#patient-bsn').setValue('1234')
  await wrapper.get('#patient-lookup').trigger('click')
  expect(wrapper.text()).toContain('Vul de achternaam in.')
  await wrapper.get('form').trigger('submit')
  expect(wrapper.get('[role="alert"]').text()).toContain('Vul een BSN van 9 cijfers in.')
  expect(post).not.toHaveBeenCalled()
  expect(requests).not.toHaveBeenCalled()
  wrapper.unmount()
})

it('annuleert een zoekopdracht bij een gewijzigde achternaam en laat een oude respons weg', async () => {
  const { wrapper } = await setup()
  const requests = vi.mocked(fetch)
  let complete: ((value: Response) => void) | undefined
  requests.mockImplementationOnce(
    () =>
      new Promise((resolve) => {
        complete = resolve
      }),
  )

  await wrapper.get('#patient-last-name-search').setValue('Dalen')
  await wrapper.get('#patient-lookup').trigger('click')
  await flushPromises()
  expect(wrapper.text()).toContain('Patiëntgegevens ophalen')
  const options = requests.mock.lastCall?.[1]
  await wrapper.get('#patient-last-name-search').setValue('Bos')
  expect(options?.signal?.aborted).toBe(true)
  complete?.(
    new Response(
      JSON.stringify([
        {
          bsn: '012345679',
          patientFirstName: 'Verouderde',
          patientNamePrefix: null,
          patientLastName: 'Dalen',
          patientPostalCode: '1234 AB',
          patientHouseNumber: '12A',
          patientPhoneNumber: '0000000000',
          patientEmailAddress: 'patiënt@example.test',
        },
      ]),
    ),
  )
  await flushPromises()
  expect(wrapper.get<HTMLInputElement>('#patient-first-name').element.value).toBe('Fictief')
  expect(wrapper.text()).not.toContain('Verouderde')
  wrapper.unmount()
})

it('meldt een mislukte zoekactie op achternaam en biedt opnieuw zoeken aan', async () => {
  const { wrapper } = await setup()
  vi.mocked(fetch).mockRejectedValueOnce(new Error('interne netwerkdetails'))
  await wrapper.get('#patient-last-name-search').setValue('Dalen')
  await wrapper.get('#patient-lookup').trigger('click')
  await flushPromises()
  expect(wrapper.text()).toContain('De patiëntgegevens konden niet worden opgehaald.')
  expect(wrapper.text()).not.toContain('interne netwerkdetails')
  expect(wrapper.get<HTMLButtonElement>('#patient-lookup').element.disabled).toBe(false)
  wrapper.unmount()
})

it('weigert een ongeldige bijlage en laat herstel met een PDF toe', async () => {
  const { wrapper, post } = await setup()
  const input = wrapper.get<HTMLInputElement>('#referral-attachments')
  Object.defineProperty(input.element, 'files', {
    configurable: true,
    value: [new File(['test'], 'test.txt')],
  })
  await input.trigger('change')
  expect(wrapper.get('#attachment-error').text()).toContain('PDF-, JPG- of PNG-bestanden')
  await wrapper.get('form').trigger('submit')
  expect(post).not.toHaveBeenCalled()

  const pdf = new File(['%PDF-test\n%%EOF'], 'bewijs.pdf', { type: 'application/pdf' })
  Object.defineProperty(input.element, 'files', { configurable: true, value: [pdf] })
  await input.trigger('change')
  await wrapper.get('form').trigger('submit')
  await flushPromises()
  const [url, options] = vi.mocked(fetch).mock.lastCall ?? []
  expect(url).toBe('/api/referrals/with-attachments')
  const body = options?.body
  expect(body).toBeInstanceOf(FormData)
  expect((body as FormData).getAll('attachments')).toEqual([pdf])
  wrapper.unmount()
})

it('toont een fout bij behandelingen ophalen en herstelt na opnieuw proberen', async () => {
  const { wrapper } = await setup()
  vi.mocked(fetch).mockRejectedValueOnce(new Error('catalogus tijdelijk niet beschikbaar'))
  await wrapper.get('#referral-specialty').setValue('Oogheelkunde')
  await flushPromises()
  expect(wrapper.get('#treatment-choice-hint').text()).toContain(
    'De behandelingen konden niet worden geladen.',
  )
  await wrapper.get('#treatment-choice-hint button').trigger('click')
  await flushPromises()
  expect(wrapper.get<HTMLSelectElement>('#referral-treatment').element.disabled).toBe(false)
  wrapper.unmount()
})
