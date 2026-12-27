// Single source of truth for the pages that Lighthouse and axe test:
// every static path from the Vue router (no params, no redirects).
import routes from '../src/router/routes.ts'
import type { UserRole } from '../src/types/authentication.ts'

// `vite preview` serves the production build on this port.
export const previewPort = 4173
export const baseUrl = `http://localhost:${previewPort}`

/** Role used for pages that need a login but do not limit the roles. */
const defaultRole: UserRole = 'Huisarts'

export interface TestPage {
  path: string
  /** The role to log in with first, or undefined for a public page. */
  role?: UserRole
}

// Child routes are pages too: their path is relative and their meta adds to that of the parent.
const allRoutes = routes.flatMap((route) => [
  route,
  ...(route.children ?? []).map((child) => ({
    ...child,
    path: `${route.path}/${child.path}`,
    meta: { ...route.meta, ...child.meta },
  })),
])

export const pages: TestPage[] = allRoutes
  .filter((route) => !('redirect' in route) && !route.path.includes(':'))
  .map((route) => {
    const roles = route.meta?.roles as UserRole[] | undefined
    const role = roles?.[0] ?? (route.meta?.requiresAuth ? defaultRole : undefined)
    return { path: route.path, role }
  })

/** File name (without extension) for the report of a page. */
export function reportName(path: string): string {
  return path === '/' ? 'home' : path.slice(1).replaceAll('/', '_')
}
