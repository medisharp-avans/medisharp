import { expect, it } from 'vitest'
import { createMemoryHistory, createRouter } from 'vue-router'
import routes from '@/router/routes'

// The menu highlights an item when the current route is that route or one of its children.
it.each([
  ['/afspraken/open', 'Appointments'],
  ['/afspraken/nieuw-specialist', 'Appointments'],
  ['/verwijsbrieven/open', 'Referrals'],
  ['/verwijsbrieven/nieuw', 'Referrals'],
])('%s hoort bij menu-item %s', (path, menuRoute) => {
  const router = createRouter({ history: createMemoryHistory(), routes })

  expect(router.resolve(path).matched.map((record) => record.name)).toContain(menuRoute)
})
