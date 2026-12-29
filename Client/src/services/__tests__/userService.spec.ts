import { describe, it, expect, vi, beforeEach } from 'vitest'

// The real api module imports the router; replace it with a simple mock.
vi.mock('@/services/api', () => ({
  default: {
    get: vi.fn<(...args: unknown[]) => unknown>(),
    post: vi.fn<(...args: unknown[]) => unknown>(),
    put: vi.fn<(...args: unknown[]) => unknown>(),
    delete: vi.fn<(...args: unknown[]) => unknown>(),
  },
}))

import api from '@/services/api'
import { userService } from '@/services/userService'
import { toUserRequest, type UserForm } from '@/types/user'

const get = vi.mocked(api.get)
const post = vi.mocked(api.post)
const put = vi.mocked(api.put)

const form: UserForm = {
  firstName: ' Sanne ',
  lastName: ' de Wit ',
  email: ' sanne@example.test ',
  role: 'Specialist',
  specialism: 'KNO',
}

describe('userService', () => {
  beforeEach(() => {
    get.mockReset()
    post.mockReset().mockResolvedValue({ data: {} })
    put.mockReset().mockResolvedValue({ data: {} })
  })

  it('gets one page with the query as parameters', async () => {
    const page = { items: [], page: 1, pageSize: 20, totalCount: 0, totalPages: 0 }
    get.mockResolvedValue({ data: page })
    const signal = new AbortController().signal
    const query = {
      search: 'de Wit',
      role: 'Huisarts' as const,
      isActive: false,
      page: 1,
      pageSize: 20,
    }

    await expect(userService.getPage(query, signal)).resolves.toEqual(page)
    expect(get).toHaveBeenCalledWith('users', { params: query, signal })
  })

  it('creates with a trimmed body and without the error redirect', async () => {
    await userService.create(form)

    expect(post).toHaveBeenCalledWith(
      'users',
      {
        firstName: 'Sanne',
        lastName: 'de Wit',
        email: 'sanne@example.test',
        role: 'Specialist',
        specialism: 'KNO',
      },
      { skipErrorRedirect: true },
    )
  })

  it('updates, deactivates and activates by id', async () => {
    await userService.update(7, form)
    await userService.deactivate(7)
    await userService.activate(7)

    expect(put).toHaveBeenCalledWith('users/7', expect.objectContaining({ role: 'Specialist' }), {
      skipErrorRedirect: true,
    })
    expect(post).toHaveBeenCalledWith('users/7/deactivate', null, { skipErrorRedirect: true })
    expect(post).toHaveBeenCalledWith('users/7/activate', null, { skipErrorRedirect: true })
  })

  it('has no way to delete an account (AC-BEH-04_3)', () => {
    expect(Object.keys(userService)).not.toContain('delete')
    expect(Object.keys(userService)).not.toContain('remove')
  })
})

describe('toUserRequest', () => {
  it('sends a specialism only for a specialist', () => {
    expect(toUserRequest({ ...form, role: 'Huisarts' }).specialism).toBeNull()
    expect(toUserRequest(form).specialism).toBe('KNO')
  })

  it('sends no role when none is chosen, so the server refuses it too (AC-BEH-02_2)', () => {
    expect(toUserRequest({ ...form, role: '' }).role).toBeNull()
  })
})
