import { screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import type { AuthProvider, CurrentUser } from './api/auth'
import { AppRoutes } from './App'
import { renderWithProviders, signedInAs } from './test/render'

vi.mock('./api/useLiveSensorReadings', () => ({ useLiveSensorReadings: () => 'live' }))

let me: CurrentUser | null
let providers: AuthProvider[]
let sessionEnded: boolean
let forbidden: boolean
let fetchMock: ReturnType<typeof vi.fn>

const json = (body: unknown, status = 200) => new Response(JSON.stringify(body), { status })
const unauthorized = () => json({ title: 'Unauthorized', status: 401 }, 401)

beforeEach(() => {
  me = signedInAs('Admin')
  providers = []
  sessionEnded = false
  forbidden = false
  // A tiny fake Api: who is signed in, and empty answers for the pages; every call answers 401 once the session ended.
  fetchMock = vi.fn(async (url: string, init?: RequestInit) => {
    const path = new URL(url).pathname
    if (path === '/api/v1/auth/logout') {
      me = null
      return new Response(null, { status: 204 })
    }
    if (path === '/api/v1/auth/providers') return json(providers)
    if (sessionEnded || (path === '/api/v1/auth/me' && me === null)) return unauthorized()
    if (path === '/api/v1/auth/me') return json(me)
    if (forbidden) return json({ title: 'Forbidden', status: 403 }, 403)
    if (path === '/api/v1/heating/status') return json({ enabled: false, boilerOn: false, reason: 'Off', zones: [] })
    if (path === '/api/v1/heating/settings') return json({ enabled: false })
    if (init?.method) return json({})
    return json([])
  })
  vi.stubGlobal('fetch', fetchMock)
  // A desktop screen, where the navigation drawer stays open.
  vi.stubGlobal('matchMedia', (query: string) => ({
    matches: query.includes('min-width'),
    media: query,
    onchange: null,
    addEventListener: () => {},
    removeEventListener: () => {},
    addListener: () => {},
    removeListener: () => {},
    dispatchEvent: () => false,
  }))
})

afterEach(() => vi.unstubAllGlobals())

/** Renders the app asking the fake Api who is signed in, as it does when it starts. */
const renderApp = (route = '/') => renderWithProviders(<AppRoutes />, { me: undefined, route })

const navLinks = () => within(screen.getByRole('navigation', { name: 'Main' })).getAllByRole('link').map(l => l.textContent)

describe('App sign-in', () => {
  it('shows the login screen when nobody is signed in', async () => {
    me = null
    renderApp()

    expect(await screen.findByRole('heading', { name: 'Sign in' })).toBeInTheDocument()
    expect(screen.queryByRole('navigation', { name: 'Main' })).not.toBeInTheDocument()
  })

  it('tells a pending account to wait, checks again, and lets it in once approved', async () => {
    me = signedInAs(null, { displayName: 'Mara' })
    renderApp()

    expect(await screen.findByRole('heading', { name: 'Waiting for approval' })).toBeInTheDocument()
    expect(screen.getByText('Mara')).toBeInTheDocument()
    expect(screen.getByText('An administrator has to approve your account and give it a role.')).toBeInTheDocument()
    expect(screen.queryByRole('navigation', { name: 'Main' })).not.toBeInTheDocument()

    me = signedInAs('Guest', { displayName: 'Mara' })
    await userEvent.click(screen.getByRole('button', { name: 'Check again' }))

    expect(await screen.findByRole('navigation', { name: 'Main' })).toBeInTheDocument()
  })

  it('signs a pending account out', async () => {
    me = signedInAs(null)
    renderApp()

    await userEvent.click(await screen.findByRole('button', { name: 'Sign out' }))

    expect(await screen.findByRole('heading', { name: 'Sign in' })).toBeInTheDocument()
  })

  it('shows the login screen once the session ends', async () => {
    renderApp()
    await screen.findByRole('heading', { name: 'Dashboard' })

    sessionEnded = true
    await userEvent.click(screen.getByRole('button', { name: 'Reload values' }))

    expect(await screen.findByRole('heading', { name: 'Sign in' })).toBeInTheDocument()
  })

  it('follows a role an admin changed meanwhile, once a call is refused', async () => {
    me = signedInAs('User')
    renderApp()
    await screen.findByRole('heading', { name: 'Dashboard' })
    expect(navLinks()).toContain('Schedule')

    // Demoted to Guest: calls now answer 403, and the app reads who it is again.
    me = signedInAs('Guest')
    forbidden = true
    await userEvent.click(screen.getByRole('button', { name: 'Reload values' }))

    await waitFor(() => expect(navLinks()).toEqual(['Dashboard', 'Heating']))
  })
})

describe('App navigation', () => {
  it('shows a guest only the Dashboard and the Heating page', async () => {
    me = signedInAs('Guest')
    renderApp()

    await screen.findByRole('navigation', { name: 'Main' })
    expect(navLinks()).toEqual(['Dashboard', 'Heating'])
  })

  it('does not open a page the role may not see, even by its address', async () => {
    me = signedInAs('Guest')
    renderApp('/schedule')

    expect(await screen.findByRole('heading', { name: 'Page not found' })).toBeInTheDocument()
    expect(screen.queryByRole('heading', { name: 'Schedule' })).not.toBeInTheDocument()
  })

  it('shows a user the house, but not the accounts', async () => {
    me = signedInAs('User')
    renderApp('/users')

    await screen.findByRole('navigation', { name: 'Main' })
    expect(navLinks()).toEqual(['Dashboard', 'Heating', 'Schedule', 'Devices', 'Actuators'])
    expect(await screen.findByRole('heading', { name: 'Page not found' })).toBeInTheDocument()
  })

  it('shows an administrator the Users page too', async () => {
    renderApp('/users')

    await screen.findByRole('navigation', { name: 'Main' })
    expect(navLinks()).toEqual(['Dashboard', 'Heating', 'Schedule', 'Devices', 'Actuators', 'Users'])
    expect(await screen.findByRole('heading', { name: 'Users' })).toBeInTheDocument()
  })
})

describe('App account menu', () => {
  it('shows who is signed in, and signs out', async () => {
    me = signedInAs('User', { displayName: 'Ana', email: 'ana@example.com', logins: ['Local', 'Google'] })
    renderApp('/heating')

    await userEvent.click(await screen.findByRole('button', { name: 'Account' }))
    const menu = within(await screen.findByRole('menu'))
    expect(menu.getByText('Ana')).toBeInTheDocument()
    expect(menu.getByText('ana@example.com')).toBeInTheDocument()
    expect(menu.getByText('User')).toBeInTheDocument()
    expect(menu.getByText('Signed in with: Local, Google')).toBeInTheDocument()

    await userEvent.click(menu.getByRole('menuitem', { name: 'Sign out' }))

    expect(await screen.findByRole('heading', { name: 'Sign in' })).toBeInTheDocument()
    expect(fetchMock.mock.calls.some(([url, init]) => url.endsWith('/api/v1/auth/logout') && init?.method === 'POST')).toBe(true)
  })

  it('offers to connect the providers the account does not use yet', async () => {
    providers = [
      { name: 'Google', displayName: 'Google' },
      { name: 'GitHub', displayName: 'GitHub' },
    ]
    me = signedInAs('User', { logins: ['Local', 'Google'] })
    renderApp('/heating')

    await userEvent.click(await screen.findByRole('button', { name: 'Account' }))

    const connect = await screen.findByRole('menuitem', { name: 'Connect GitHub' })
    const returnUrl = encodeURIComponent(`${window.location.origin}/heating`)
    expect(connect).toHaveAttribute(
      'href',
      `http://localhost:5080/api/v1/auth/external/GitHub?returnUrl=${returnUrl}&link=true`,
    )
    expect(screen.queryByRole('menuitem', { name: 'Connect Google' })).not.toBeInTheDocument()
  })

  it('says why connecting a provider failed', async () => {
    renderApp('/heating?loginError=That%20GitHub%20account%20belongs%20to%20another%20account.')

    expect(await screen.findByText('That GitHub account belongs to another account.')).toBeInTheDocument()
  })
})
