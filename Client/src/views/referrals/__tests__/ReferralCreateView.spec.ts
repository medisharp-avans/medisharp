import { chooseOption } from '@/components/forms/__tests__/chooseOption'
import { afterEach, expect, it, vi } from 'vitest'
import { flushPromises, mount } from '@vue/test-utils'
import { createPinia } from 'pinia'
import { useAuthStore } from '@/stores/auth'
import { resetApiTransport, useApiTransport } from '@/services/__tests__/mockApiTransport'
import ReferralCreateView from '../ReferralCreateView.vue'
import { toast } from 'vue-sonner'

const push = vi.fn<(to: unknown) => Promise<void>>()
vi.mock('vue-router', async (importOriginal) => ({
  ...(await importOriginal<typeof import('vue-router')>()),
  useRouter: () => ({ push }),
}))
const savedAs = (referralSaved: 'planned' | 'open') => ({
  name: 'Referrals',
  state: { referralSaved },
})

afterEach(() => {
  push.mockReset()
  resetApiTransport()
  vi.unstubAllGlobals()
})

async function setup(status = 201, delayed = false, skipList?: string) {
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
      if (url.startsWith('/api/referrals/specialists?')) {
        const specialist = url.endsWith('=KNO')
          ? { id: 7, name: 'Dr. KNO' }
          : { id: 8, name: 'Dr. Oogheelkunde' }
        return Promise.resolve(Response.json([specialist]))
      }
      return Promise.resolve(
        new Response(
          JSON.stringify(
            url.includes('specialties')
              ? ['KNO', 'Oogheelkunde']
              : [
                  {
                    code: url.endsWith('=Oogheelkunde') ? 'Z0004' : 'Z0005',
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
  for (const input of wrapper.findAll('input:not([type=file]):not([role=combobox]), textarea')) {
    const values: Record<string, string> = {
      'patient-bsn': '000000000',
      'patient-name-prefix': '',
      'patient-postal-code': '1234 AB',
      'patient-phone': '0612345678',
      'patient-email': 'test@example.invalid',
    }
    await input.setValue(values[input.attributes('id') ?? ''] ?? 'Fictief')
  }
  if (skipList !== 'medication')
    await wrapper.get('#referral-medication').setValue('Geen medicatie')
  if (skipList !== 'allergies') {
    await wrapper.get('#referral-allergies').setValue('Geen bekende allergieën')
  }
  return { wrapper, post, finish: () => finish?.() }
}

it('zoekt tijdens het typen op naam en vult de gekozen patiënt in', async () => {
  const { wrapper } = await setup()
  const fetchMock = vi.mocked(fetch)
  const patient = {
    bsn: '999994396',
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
      JSON.stringify({
        patients: [patient, { ...patient, bsn: '999993653', patientPostalCode: '5678 CD' }],
        hasMore: false,
      }),
    ),
  )

  const search = wrapper.get('#patient-name')
  await search.setValue('Sam')
  await search.setValue('Sam Dal')

  await vi.waitFor(() =>
    expect(fetchMock).toHaveBeenLastCalledWith(
      '/api/referrals/patient-lookup',
      expect.objectContaining({ body: JSON.stringify({ query: 'Sam Dal' }), method: 'POST' }),
    ),
  )
  expect(
    fetchMock.mock.calls.filter(([url]) => url === '/api/referrals/patient-lookup'),
  ).toHaveLength(1)
  const value = (id: string) => wrapper.get<HTMLInputElement>(id).element.value
  const matches = wrapper
    .findAll('[role="option"]')
    .filter((option) => option.text().includes('Sam van Dalen'))
  expect(matches).toHaveLength(2)
  await matches[1]!.trigger('click')
  expect(value('#patient-bsn')).toBe('999993653')
  expect(value('#patient-first-name')).toBe('Sam')
  expect(value('#patient-name-prefix')).toBe('van')
  expect(value('#patient-last-name')).toBe('Dalen')
  expect(value('#patient-postal-code')).toBe('5678 CD')
  expect(value('#patient-house-number')).toBe('12A')
  expect(value('#patient-phone')).toBe('')
  expect(value('#patient-email')).toBe('patient@example.test')
  wrapper.unmount()
})

it('behoudt de patiëntgegevens als de BSN van de gekozen patiënt wordt aangepast', async () => {
  const { wrapper } = await setup()
  vi.mocked(fetch).mockResolvedValueOnce(
    new Response(
      JSON.stringify({
        patients: [
          {
            bsn: '999994396',
            patientFirstName: 'Sam',
            patientNamePrefix: 'van',
            patientLastName: 'Dalen',
            patientPostalCode: '1234 AB',
            patientHouseNumber: '12A',
            patientPhoneNumber: null,
            patientEmailAddress: 'patient@example.test',
          },
        ],
        hasMore: false,
      }),
    ),
  )
  await wrapper.get('#patient-name').setValue('Sam Dal')
  await vi.waitFor(() =>
    expect(wrapper.findAll('[role="option"]').some((o) => o.text().includes('Sam van Dalen'))).toBe(
      true,
    ),
  )
  await wrapper
    .findAll('[role="option"]')
    .find((option) => option.text().includes('Sam van Dalen'))!
    .trigger('click')
  const value = (id: string) => wrapper.get<HTMLInputElement>(id).element.value
  expect(value('#patient-bsn')).toBe('999994396')

  await wrapper.get('#patient-bsn').setValue('999994931')

  expect(value('#patient-bsn')).toBe('999994931')
  expect(value('#patient-first-name')).toBe('Sam')
  expect(value('#patient-name-prefix')).toBe('van')
  expect(value('#patient-last-name')).toBe('Dalen')
  expect(value('#patient-postal-code')).toBe('1234 AB')
  expect(value('#patient-house-number')).toBe('12A')
  expect(value('#patient-email')).toBe('patient@example.test')
  expect(wrapper.text()).not.toContain('Patiënt gekozen')
  wrapper.unmount()
})

it('laat een huisarts zonder zoekresultaten handmatig doorgaan', async () => {
  const { wrapper, post } = await setup()
  vi.mocked(fetch).mockResolvedValueOnce(
    new Response(JSON.stringify({ patients: [], hasMore: false })),
  )

  await wrapper.get('#patient-name').setValue('Onbekend')
  await vi.waitFor(() => expect(wrapper.text()).toContain('Geen patiënt gevonden'))

  await wrapper.get('#patient-last-name').setValue('Nieuwe testpatiënt')
  await wrapper.get('form').trigger('submit')
  await flushPromises()
  expect(post).toHaveBeenCalledOnce()
  wrapper.unmount()
})

it('toont vijf patiënten en vraagt om gerichter te zoeken als er meer zijn', async () => {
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
      JSON.stringify({
        patients: Array.from({ length: 5 }, (_, index) => ({
          ...patient,
          bsn: String(index + 1).padStart(9, '0'),
          patientFirstName: 'Sam',
        })),
        hasMore: true,
      }),
    ),
  )
  requests.mockResolvedValueOnce(
    new Response(
      JSON.stringify({
        patients: [{ ...patient, bsn: '123456782', patientFirstName: 'Noor' }],
        hasMore: false,
      }),
    ),
  )

  const search = wrapper.get('#patient-name')
  await search.setValue('Dalen')
  await vi.waitFor(() => expect(wrapper.text()).toContain('De eerste 5 resultaten'))
  expect(
    wrapper.findAll('[role="option"]').filter((option) => option.text().includes('Sam Dalen')),
  ).toHaveLength(5)

  await search.setValue('Noor Dalen')
  await vi.waitFor(() => expect(wrapper.text()).toContain('Noor Dalen'))
  expect(requests).toHaveBeenLastCalledWith(
    '/api/referrals/patient-lookup',
    expect.objectContaining({ body: JSON.stringify({ query: 'Noor Dalen' }) }),
  )
  expect(wrapper.text()).not.toContain('De eerste 5 resultaten')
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
  expect(push).toHaveBeenCalledWith(savedAs('open'))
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
  expect(push).toHaveBeenCalledWith(savedAs('open'))
  wrapper.unmount()
})

it('stuurt de gekozen voorkeursspecialist als een numeriek ID mee', async () => {
  const { wrapper } = await setup()
  const requests = vi.mocked(fetch)
  expect(requests.mock.calls.map(([url]) => url)).toContain(
    '/api/referrals/specialists?specialism=KNO',
  )
  await chooseOption(wrapper, '#referral-preferred-specialist', '7')
  await wrapper.get('form').trigger('submit')
  await flushPromises()

  const request = requests.mock.calls.find(([, options]) => options?.method === 'POST')?.[1]
  expect(JSON.parse(String(request?.body))).toMatchObject({ preferredSpecialistId: 7 })
  wrapper.unmount()
})

it('gaat na opslaan terug en geeft door dat de afspraak is ingepland', async () => {
  const { wrapper, post } = await setup()
  post.mockResolvedValue(
    new Response(
      JSON.stringify({ id: 3, status: 'Ingepland', createdAtUtc: '2026-12-09T19:47:07Z' }),
      {
        status: 201,
      },
    ),
  )
  await wrapper.get('form').trigger('submit')
  await flushPromises()
  expect(push).toHaveBeenCalledWith(savedAs('planned'))
  wrapper.unmount()
})

it('gaat na opslaan terug en geeft door dat de verwijzing open blijft', async () => {
  const { wrapper, post } = await setup()
  post.mockResolvedValue(
    new Response(JSON.stringify({ id: 4, status: 'Open', createdAtUtc: '2026-12-09T19:47:07Z' }), {
      status: 201,
    }),
  )
  await wrapper.get('form').trigger('submit')
  await flushPromises()
  expect(push).toHaveBeenCalledWith(savedAs('open'))
  wrapper.unmount()
})

it('weigert een ongeldige postcode en accepteert kleine letters zonder spatie', async () => {
  const { wrapper, post } = await setup()
  const postcode = wrapper.get('#patient-postal-code')
  await postcode.setValue('t')
  await wrapper.get('form').trigger('submit')
  expect(wrapper.get('#patient-postal-code-error').text()).toContain('4 cijfers en 2 letters')
  expect(toast.error).not.toHaveBeenCalled()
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
  const choices = (id: string) =>
    wrapper.findAll(`#${id}-listbox [role="option"]`).map((option) => option.text())
  // 'Geen bekende allergieën' is already chosen by the setup, so it is no longer offered
  expect(choices('referral-allergies')).toContain('Pinda')
  expect(choices('referral-allergies')).not.toContain('Onbekend')
  expect(choices('referral-medication')).toContain('Onbekend')
  const result = wrapper
    .findAll('#referral-medication-listbox [role="option"]')
    .find((option) => option.text() === 'Paracetamol')
  expect(result).toBeDefined()
  await result!.trigger('click')
  await medication.setValue('Metformine')
  const custom = wrapper.get('#referral-allergies')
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

it.each([
  [400, 'Controleer het veld BSN.'],
  [409, 'Dit BSN hoort al bij een patiënt met andere gegevens.'],
])('toont bij status %s de fout bij het veld en behoudt de invoer', async (status, text) => {
  const { wrapper } = await setup(status)
  await wrapper.get('form').trigger('submit')
  await flushPromises()
  expect(wrapper.get('#patient-bsn-error').text()).toContain(text)
  expect(wrapper.get('#patient-bsn').attributes('aria-invalid')).toBe('true')
  expect(toast.error).not.toHaveBeenCalled()
  expect((wrapper.get('#patient-first-name').element as HTMLInputElement).value).toBe('Fictief')
  expect(wrapper.get('fieldset').attributes('disabled')).toBeUndefined()
  wrapper.unmount()
})

it('toont bij status 500 een toast, omdat geen veld de oorzaak is', async () => {
  const { wrapper } = await setup(500)
  await wrapper.get('form').trigger('submit')
  await flushPromises()
  expect(toast.error).toHaveBeenCalledWith(
    expect.any(String),
    expect.objectContaining({ testId: 'referral-save-error' }),
  )
  expect(wrapper.find('[aria-invalid="true"]').exists()).toBe(false)
  expect((wrapper.get('#patient-first-name').element as HTMLInputElement).value).toBe('Fictief')
  wrapper.unmount()
})

it('weigert witruimte en wist de behandeling en voorkeur bij een ander specialisme', async () => {
  const { wrapper, post } = await setup()
  const preferredSpecialist = wrapper.get('#referral-preferred-specialist')
  await chooseOption(wrapper, '#referral-preferred-specialist', '7')
  expect(preferredSpecialist.text()).toBe('Dr. KNO')
  await wrapper.get('#patient-first-name').setValue('   ')
  await wrapper.get('form').trigger('submit')
  expect(post).not.toHaveBeenCalled()
  expect(wrapper.get('#patient-first-name-error').text()).toBe('Vul de voornaam in.')
  await wrapper.get('#referral-specialty').setValue('Oogheelkunde')
  await flushPromises()
  expect((wrapper.get('#referral-treatment').element as HTMLInputElement).value).toBe('')
  expect(preferredSpecialist.text()).toBe('Geen voorkeur')
  await preferredSpecialist.trigger('click')
  const listbox = wrapper.get(`#${preferredSpecialist.attributes('aria-controls')}`)
  expect(listbox.findAll('[role="option"]').map((option) => option.text())).toEqual([
    'Geen voorkeur',
    'Dr. Oogheelkunde',
  ])
  await wrapper.get('#patient-first-name').setValue('Fictief')
  await wrapper.get('#referral-treatment').setValue('Z0004')
  await wrapper.get('form').trigger('submit')
  await flushPromises()
  const request = vi.mocked(fetch).mock.calls.find(([, options]) => options?.method === 'POST')?.[1]
  expect(JSON.parse(String(request?.body))).not.toHaveProperty('preferredSpecialistId')
  wrapper.unmount()
})

it.each(['1234', '1234567890'])('zoekt niet op BSN en weigert BSN %s', async (bsn) => {
  const { wrapper, post } = await setup()
  const requests = vi.mocked(fetch)
  requests.mockClear()
  const bsnInput = wrapper.get('#patient-bsn')
  await bsnInput.setValue(bsn)
  await bsnInput.trigger('focusout')
  expect(wrapper.get('#patient-bsn-error').text()).toBe('Vul een BSN van 9 cijfers in.')
  expect(bsnInput.attributes('maxlength')).toBeUndefined()
  await wrapper.get('form').trigger('submit')
  expect(wrapper.get('#patient-bsn-error').text()).toBe('Vul een BSN van 9 cijfers in.')
  expect(post).not.toHaveBeenCalled()
  expect(requests).not.toHaveBeenCalled()
  await bsnInput.setValue('999994396')
  expect(wrapper.find('#patient-bsn-error').exists()).toBe(false)
  wrapper.unmount()
})

it('annuleert een zoekopdracht bij een gewijzigde naam en laat een oude respons weg', async () => {
  const { wrapper } = await setup()
  const requests = vi.mocked(fetch)
  let complete: ((value: Response) => void) | undefined
  requests.mockImplementationOnce(
    () =>
      new Promise((resolve) => {
        complete = resolve
      }),
  )

  await wrapper.get('#patient-name').setValue('Dalen')
  await vi.waitFor(() => expect(wrapper.text()).toContain('Patiëntgegevens ophalen'))
  const options = requests.mock.lastCall?.[1]
  await wrapper.get('#patient-name').setValue('Bos')
  expect(options?.signal?.aborted).toBe(true)
  complete?.(
    new Response(
      JSON.stringify({
        patients: [
          {
            bsn: '999994931',
            patientFirstName: 'Verouderde',
            patientNamePrefix: null,
            patientLastName: 'Dalen',
            patientPostalCode: '1234 AB',
            patientHouseNumber: '12A',
            patientPhoneNumber: '0000000000',
            patientEmailAddress: 'patiënt@example.test',
          },
        ],
        hasMore: false,
      }),
    ),
  )
  await flushPromises()
  expect(wrapper.get<HTMLInputElement>('#patient-first-name').element.value).toBe('Fictief')
  expect(wrapper.text()).not.toContain('Verouderde')
  wrapper.unmount()
})

it('meldt een mislukte zoekactie en biedt opnieuw zoeken aan', async () => {
  const { wrapper } = await setup()
  vi.mocked(fetch).mockRejectedValueOnce(new Error('interne netwerkdetails'))
  await wrapper.get('#patient-name').setValue('Dalen')
  await vi.waitFor(() =>
    expect(wrapper.text()).toContain('De patiëntgegevens konden niet worden opgehaald.'),
  )
  expect(wrapper.text()).not.toContain('interne netwerkdetails')
  vi.mocked(fetch).mockResolvedValueOnce(
    new Response(JSON.stringify({ patients: [], hasMore: false })),
  )
  const retry = wrapper.findAll('button').find((button) => button.text() === 'Opnieuw zoeken')
  expect(retry).toBeDefined()
  await retry!.trigger('click')
  await vi.waitFor(() => expect(wrapper.text()).toContain('Geen patiënt gevonden'))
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
  expect(wrapper.get('#referral-attachments-error').text()).toContain('PDF-, JPG- of PNG-bestanden')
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
  expect(wrapper.get<HTMLInputElement>('#referral-treatment').element.disabled).toBe(false)
  wrapper.unmount()
})

it('verstuurt de gekozen urgentie', async () => {
  const { wrapper, post } = await setup()
  const urgency = wrapper.get('#referral-urgency')
  expect(urgency.text()).toBe('Regulier')

  await chooseOption(wrapper, '#referral-urgency', 'Urgent')
  expect(urgency.text()).toBe('Urgent')
  await wrapper.get('form').trigger('submit')
  await flushPromises()
  expect(post).toHaveBeenCalledOnce()
  const request = vi.mocked(fetch).mock.calls.find(([, options]) => options?.method === 'POST')?.[1]
  expect(JSON.parse(String(request?.body))).toMatchObject({ urgency: 'Urgent' })
  wrapper.unmount()
})

it.each([
  ['medication', 'Vul de medicatie in, of geef aan dat er geen medicatie is.'],
  ['allergies', 'Vul de allergieën in, of geef aan dat er geen allergieën bekend zijn.'],
])('toont bij een leeg veld %s de fout bij het veld', async (field, text) => {
  // Skip the fill of the two lists in setup: leave the one under test empty.
  const { wrapper, post } = await setup(201, false, field)
  await wrapper.get('form').trigger('submit')
  expect(wrapper.get(`#referral-${field}-error`).text()).toBe(text)
  expect(wrapper.get(`#referral-${field}`).attributes('aria-invalid')).toBe('true')
  expect(post).not.toHaveBeenCalled()
  wrapper.unmount()
})
