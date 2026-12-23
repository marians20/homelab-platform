import { queryOptions, type QueryClient } from '@tanstack/react-query'
import { apiUrl } from '../config'
import { ApiError, request } from './http'

/** What an account may do: Guest looks, User runs the house, Admin also sets it up and manages the accounts. */
export type Role = 'Admin' | 'User' | 'Guest'

/** The roles, most powerful first. */
export const roles: Role[] = ['Admin', 'User', 'Guest']

export type ExternalProvider = 'Google' | 'GitHub' | 'Facebook'

/** The signed-in account, as GET /api/v1/auth/me returns it. */
export interface CurrentUser {
  id: number
  email: string | null
  displayName: string
  /** null while the account waits for an administrator to approve it. */
  role: Role | null
  /** How the account signs in, e.g. ["Local", "Google"]. */
  logins: string[]
}

/** An external sign-in the server has configured. */
export interface AuthProvider {
  name: ExternalProvider
  displayName: string
}

export interface Registration {
  email: string
  password: string
  displayName: string
}

export const meQueryKey = ['auth', 'me'] as const
export const authProvidersQueryKey = ['auth', 'providers'] as const

/** The signed-in account, or null when signed out (the Api answers 401). */
export async function getMe(): Promise<CurrentUser | null> {
  try {
    return await request<CurrentUser>('/api/v1/auth/me')
  } catch (e) {
    if (e instanceof ApiError && e.status === 401) return null
    throw e
  }
}

/**
 * Who is signed in. It changes only by signing in or out, or when the session ends (an Api call answers 401, see
 * createQueryClient), so it is never refetched on its own.
 */
export const meQuery = queryOptions({ queryKey: meQueryKey, queryFn: getMe, staleTime: Infinity })

export const getAuthProviders = () => request<AuthProvider[]>('/api/v1/auth/providers')

const post = <T>(path: string, body?: unknown) =>
  request<T>(path, {
    method: 'POST',
    headers: body === undefined ? undefined : { 'Content-Type': 'application/json' },
    body: body === undefined ? undefined : JSON.stringify(body),
  })

export const signIn = (email: string, password: string) => post<CurrentUser>('/api/v1/auth/login', { email, password })

export const register = (registration: Registration) => post<CurrentUser>('/api/v1/auth/register', registration)

export const signOut = () => post<void>('/api/v1/auth/logout')

/**
 * Where to send the browser to sign in with an external provider, or, with link, to connect it to the signed-in
 * account. The server comes back to returnUrl, with ?loginError=... appended when it failed.
 */
export const externalSignInUrl = (provider: ExternalProvider, returnUrl: string, link = false) =>
  `${apiUrl}/api/v1/auth/external/${provider}?returnUrl=${encodeURIComponent(returnUrl)}${link ? '&link=true' : ''}`

/**
 * Starts afresh for a newly signed-in account, or for nobody (null): forgets everything read for the previous one,
 * so it cannot show for the next.
 */
export function setSession(queryClient: QueryClient, user: CurrentUser | null) {
  queryClient.removeQueries({ predicate: q => q.queryKey[0] !== meQueryKey[0] || q.queryKey[1] !== meQueryKey[1] })
  queryClient.setQueryData(meQueryKey, user)
}
