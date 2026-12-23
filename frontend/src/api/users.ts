import type { Role } from './auth'
import { request } from './http'

/** An account, as the administrators see it in GET /api/v1/users. */
export interface User {
  id: number
  email: string | null
  displayName: string
  /** null while the account waits for approval. */
  role: Role | null
  /** How the account signs in, e.g. ["Local", "Google"]. */
  logins: string[]
  createdAt: string
  lastLoginAt: string | null
}

export const usersQueryKey = ['users'] as const

export const getUsers = () => request<User[]>('/api/v1/users')

/** Gives an account a role, or takes it away (null: back to waiting for approval). */
export const setUserRole = (id: number, role: Role | null) =>
  request<User>(`/api/v1/users/${id}/role`, {
    method: 'PUT',
    headers: { 'Content-Type': 'application/json' },
    body: JSON.stringify({ role }),
  })

export const deleteUser = (id: number) => request<void>(`/api/v1/users/${id}`, { method: 'DELETE' })
