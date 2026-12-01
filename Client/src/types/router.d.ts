import 'vue-router'
import type { UserRole } from '@/types/authentication'

declare module 'vue-router' {
  interface RouteMeta {
    requiresAuth?: boolean
    roles?: UserRole[]
    hideLayout?: boolean
  }
}
