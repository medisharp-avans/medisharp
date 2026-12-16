import 'vue-router'
import type { UserRole } from '@/types/authentication'

declare module 'vue-router' {
  interface RouteMeta {
    /** Browser tab title (WCAG 2.4.2), see router/index.ts. */
    title?: string
    requiresAuth?: boolean
    roles?: UserRole[]
    hideLayout?: boolean
  }
}
