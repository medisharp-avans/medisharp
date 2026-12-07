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

/** Eén pagina regels, nieuwste eerst. */
export interface AuditLogPage {
  items: AuditLogEntry[]
  page: number
  pageSize: number
  totalCount: number
}

/** Filters voor GET /api/auditlogs. Lege filters worden niet meegestuurd. */
export interface AuditLogQuery {
  patientId?: number
  userId?: number
  action?: AuditAction
  /** Vanaf dit moment (UTC, ISO 8601), inclusief. */
  from?: string
  /** Tot dit moment (UTC, ISO 8601), exclusief. */
  to?: string
  page: number
  pageSize: number
}
