import api from '@/services/api'
import type { PagedResult } from '@/types/pagination'
import {
  toUserRequest,
  type CreatedUser,
  type UserAccount,
  type UserForm,
  type UserQuery,
} from '@/types/user'

export const userService = {
  /** One page of the overview. Pass a signal to cancel an older request. */
  async getPage(query: UserQuery, signal?: AbortSignal): Promise<PagedResult<UserAccount>> {
    const { data } = await api.get<PagedResult<UserAccount>>('users', { params: query, signal })
    return data
  },

  /** One account. */
  async get(id: number): Promise<UserAccount> {
    const { data } = await api.get<UserAccount>(`users/${id}`, { skipErrorRedirect: true })
    return data
  },

  /** Creates an account with a role; the answer holds the first password (shown once). */
  async create(form: UserForm): Promise<CreatedUser> {
    const { data } = await api.post<CreatedUser>('users', toUserRequest(form), {
      skipErrorRedirect: true,
    })
    return data
  },

  /** Changes name, email address, role or specialism. */
  async update(id: number, form: UserForm): Promise<UserAccount> {
    const { data } = await api.put<UserAccount>(`users/${id}`, toUserRequest(form), {
      skipErrorRedirect: true,
    })
    return data
  },

  /** Deactivates the account: no login any more, data is kept (AC-BEH-04_1). */
  async deactivate(id: number): Promise<UserAccount> {
    const { data } = await api.post<UserAccount>(`users/${id}/deactivate`, null, {
      skipErrorRedirect: true,
    })
    return data
  },

  /** Makes a deactivated account active again. */
  async activate(id: number): Promise<UserAccount> {
    const { data } = await api.post<UserAccount>(`users/${id}/activate`, null, {
      skipErrorRedirect: true,
    })
    return data
  },
}
