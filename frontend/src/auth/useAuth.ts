import { useQuery } from '@tanstack/react-query'
import { meQuery, type CurrentUser, type Role } from '../api/auth'

export interface Auth {
  /** The signed-in account; null when signed out, undefined while it is being read. */
  user: CurrentUser | null | undefined
  /** The account's role; null when signed out or waiting for approval. */
  role: Role | null
  /** Whether who is signed in is still being read. */
  isLoading: boolean
  /** Whether the account is signed in but waits for an administrator to give it a role. */
  isPending: boolean
  /** Whether the account may change things in the house: temperatures, schedules, switches (User or Admin). */
  canOperate: boolean
  /** Whether the account may set the house up and manage the accounts. */
  isAdmin: boolean
}

/** Who is signed in, and what they may do. */
export function useAuth(): Auth {
  const me = useQuery(meQuery)
  const user = me.data
  const role = user?.role ?? null
  return {
    user,
    role,
    isLoading: me.isPending,
    isPending: user != null && role === null,
    canOperate: role === 'User' || role === 'Admin',
    isAdmin: role === 'Admin',
  }
}
