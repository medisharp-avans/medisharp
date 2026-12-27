import { afterEach, beforeEach, expect, it, vi } from 'vitest'
import { createPinia, setActivePinia } from 'pinia'
import { Feature, features, isFeatureEnabled, loadFeatures, type FeatureName } from '@/features'
import router from '..'

router.addRoute({
  path: '/test-feature',
  name: 'TestFeature',
  component: { template: '<div />' },
  // Bestaat niet in de echte lijst; alleen voor deze test.
  meta: { feature: 'testFeature' as FeatureName },
})

beforeEach(async () => {
  setActivePinia(createPinia())
  for (const key of Object.keys(features)) delete features[key]
  await router.push('/400')
})

afterEach(() => vi.unstubAllGlobals())

it('stuurt een route achter een uitgeschakelde feature naar 404', async () => {
  await router.push('/test-feature')
  expect(router.currentRoute.value.name).toBe('404')
})

it('laat een route door als de feature aan staat', async () => {
  features.testFeature = true
  await router.push('/test-feature')
  expect(router.currentRoute.value.name).toBe('TestFeature')
})

it.each([
  ['/login', 'Login'],
  ['/wachtwoord-vergeten', '404'],
  ['/profiel', 'Login'],
  ['/afspraken', '404'],
  ['/afspraken/nieuw-specialist', '404'],
  ['/verwijsbrieven/open', '404'],
  ['/audit-trail', '404'],
  ['/declaraties', '404'],
  ['/gebruikers', '404'],
  ['/gebruikers/nieuw', '404'],
  ['/medisch-dossier/voorschrijvingen', '404'],
])('laat met de productieflags %s uitkomen op %s', async (path, expected) => {
  Object.assign(features, {
    [Feature.Login]: true,
    [Feature.TwoFactor]: true,
    [Feature.Profile]: true,
    [Feature.CalendarSync]: true,
  })
  await router.push(path)
  expect(router.currentRoute.value.name).toBe(expected)
})

it('neemt de flags van de backend over', async () => {
  vi.stubGlobal(
    'fetch',
    vi.fn().mockResolvedValue(new Response(JSON.stringify({ testFeature: true, anders: false }))),
  )
  await loadFeatures()
  expect(isFeatureEnabled('testFeature')).toBe(true)
  expect(isFeatureEnabled('anders')).toBe(false)
})

it('laat alles uit als het ophalen mislukt', async () => {
  vi.stubGlobal('fetch', vi.fn().mockRejectedValue(new TypeError('Failed to fetch')))
  await loadFeatures()
  expect(isFeatureEnabled('testFeature')).toBe(false)

  vi.stubGlobal('fetch', vi.fn().mockResolvedValue(new Response('', { status: 500 })))
  await loadFeatures()
  expect(isFeatureEnabled('testFeature')).toBe(false)
})
