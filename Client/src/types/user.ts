import type { UserRole } from '@/types/authentication'
import { Specialism } from '@/types/appointment'

export type SpecialismName = keyof typeof Specialism

export const specialismOptions = (Object.keys(Specialism) as string[])
  .filter((key) => Number.isNaN(Number(key)))
  .map((key) => ({ value: key as SpecialismName, label: key }))

export interface UserAccount {
  id: number
  firstName: string
  lastName: string
  email: string
  role: UserRole
  /** Only for a specialist. */
  specialism: SpecialismName | null
  isActive: boolean
  deactivatedAt: string | null
  isLockedOut: boolean
  lastLoginAt: string | null
}

/** The answer to creating an account: the first password is shown once. */
export interface CreatedUser {
  user: UserAccount
  temporaryPassword: string
}

/** What the administrator fills in to create or change an account. */
export interface UserForm {
  firstName: string
  lastName: string
  email: string
  role: UserRole | ''
  specialism: SpecialismName | ''
}

export const ROLE_REQUIRED_MESSAGE = 'Een rol is verplicht. Kies de rol van de gebruiker.'

/** Columns GET api/users can sort on (case-insensitive). */
export type UserSortField = 'Name' | 'Email' | 'Role' | 'Status' | 'LastLoginAt'

/** Query of GET api/users. Empty values are not sent. */
export interface UserQuery {
  search?: string
  role?: UserRole
  isActive?: boolean
  sortBy?: UserSortField
  sortDescending?: boolean
  page: number
  pageSize: number
}

/**
 * Roles an administrator can give a new account. Patient is missing on purpose: a patient account belongs to a
 * patient record with a BSN, so it is not made here (the server refuses it as well).
 */
export const STAFF_ROLES: UserRole[] = [
  'Huisarts',
  'Specialist',
  'Ziekenhuismedewerker',
  'Administratiemedewerker',
  'Systeembeheerder',
]

/** Request body for POST and PUT api/users: a specialism only for a specialist, no empty strings. */
export function toUserRequest(form: UserForm) {
  return {
    firstName: form.firstName.trim(),
    lastName: form.lastName.trim(),
    email: form.email.trim(),
    role: form.role === '' ? null : form.role,
    specialism: form.role === 'Specialist' && form.specialism !== '' ? form.specialism : null,
  }
}
