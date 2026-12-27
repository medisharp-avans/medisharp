import type { UserRole } from '@/types/authentication'

export type AuditAction = 'Inzien' | 'Toevoegen' | 'Wijzigen' | 'Verwijderen'

export const AUDIT_ACTIONS: AuditAction[] = ['Inzien', 'Toevoegen', 'Wijzigen', 'Verwijderen']

/** Eén regel uit de audit trail. */
export interface AuditLogEntry {
  id: number
  timestamp: string
  userId: number
  userEmail: string
  userRole: UserRole
  action: AuditAction
  entityType: string
  entityId: string | null
  patientId: number | null
  details: string | null
}

/** Tailwind classes for the action badge, so every view shows an action in the same colour. */
export const auditActionClasses: Record<AuditAction, string> = {
  Inzien: 'bg-sky-100 text-sky-900 border-sky-200',
  Toevoegen: 'bg-green-100 text-green-900 border-green-200',
  Wijzigen: 'bg-amber-100 text-amber-900 border-amber-300',
  Verwijderen: 'bg-red-100 text-red-900 border-red-200',
}

/** Tailwind classes for the role badge: one colour per role. */
export const auditRoleClasses: Record<UserRole, string> = {
  Patient: 'bg-teal-100 text-teal-900 border-teal-200',
  Huisarts: 'bg-blue-100 text-blue-900 border-blue-200',
  Specialist: 'bg-indigo-100 text-indigo-900 border-indigo-200',
  Ziekenhuismedewerker: 'bg-pink-100 text-pink-900 border-pink-200',
  Systeembeheerder: 'bg-purple-100 text-purple-900 border-purple-200',
  Administratiemedewerker: 'bg-slate-100 text-slate-900 border-slate-300',
}

/** Kolommen waarop GET /api/auditlogs kan sorteren (PagedQuery.SortBy, hoofdletterongevoelig). */
export type AuditSortField = 'Timestamp' | 'User' | 'Role' | 'Action' | 'Entity' | 'Patient'

/** Zoekopdracht voor GET /api/auditlogs. Lege filters worden niet meegestuurd. */
export interface AuditLogQuery {
  /** Vrije tekst: gebruiker (naam of e-mailadres), soort gegeven of details. */
  search?: string
  patient?: string
  user?: string
  action?: AuditAction
  /** Vanaf dit moment (UTC, ISO 8601), inclusief. */
  from?: string
  /** Tot dit moment (UTC, ISO 8601), exclusief. */
  to?: string
  sortBy?: AuditSortField
  sortDescending?: boolean
  page: number
  pageSize: number
}
