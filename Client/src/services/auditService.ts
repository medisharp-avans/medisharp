import api from '@/services/api'
import type { AuditLogEntry, AuditLogQuery } from '@/types/auditLog'
import type { PagedResult } from '@/types/pagination'

/** API calls for the audit trail (PRI-02). Only the system administrator may call this. */
export const auditService = {
  /** One page of the audit trail. Pass a signal to cancel an older request. */
  async getLogs(query: AuditLogQuery, signal?: AbortSignal): Promise<PagedResult<AuditLogEntry>> {
    const { data } = await api.get<PagedResult<AuditLogEntry>>('auditlogs', {
      params: query,
      signal,
    })
    return data
  },
}
