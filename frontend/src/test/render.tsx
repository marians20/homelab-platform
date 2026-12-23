import { ThemeProvider } from '@mui/material/styles'
import { QueryClientProvider } from '@tanstack/react-query'
import { render } from '@testing-library/react'
import type { ReactElement } from 'react'
import { MemoryRouter } from 'react-router'
import { meQueryKey, type CurrentUser, type Role } from '../api/auth'
import { createQueryClient } from '../queryClient'
import { theme } from '../theme'

/** A signed-in account with a role (null: waiting for approval). */
export const signedInAs = (role: Role | null, extra: Partial<CurrentUser> = {}): CurrentUser => ({
  id: 1,
  email: 'ana@example.com',
  displayName: 'Ana',
  role,
  logins: ['Local'],
  ...extra,
})

interface RenderOptions {
  /** Who is signed in: an Admin unless said otherwise; null when signed out, undefined to ask the (fake) Api. */
  me?: CurrentUser | null | undefined
  /** The address the router starts at. */
  route?: string
}

/** Renders with the app's providers and a fresh query client that does not retry, signed in as an Admin by default. */
export function renderWithProviders(ui: ReactElement, options: RenderOptions = {}) {
  const queryClient = createQueryClient({ queries: { retry: false } })
  const me = 'me' in options ? options.me : signedInAs('Admin')
  if (me !== undefined) queryClient.setQueryData(meQueryKey, me)
  return {
    queryClient,
    ...render(
      <ThemeProvider theme={theme} defaultMode="system">
        <QueryClientProvider client={queryClient}>
          <MemoryRouter initialEntries={[options.route ?? '/']}>{ui}</MemoryRouter>
        </QueryClientProvider>
      </ThemeProvider>,
    ),
  }
}
