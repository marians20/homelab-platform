import { screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { useLocation } from 'react-router'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { meQueryKey, type AuthProvider } from '../api/auth'
import { renderWithProviders, signedInAs } from '../test/render'
import { LoginPage } from './LoginPage'

let providers: AuthProvider[]
let reply: ((path: string, body: unknown) => Response | undefined) | undefined
let fetchMock: ReturnType<typeof vi.fn>

const json = (body: unknown, status = 200) => new Response(JSON.stringify(body), { status })

beforeEach(() => {
  providers = []
  reply = undefined
  // A tiny fake Api: the providers, and a login or registration that signs in.
  fetchMock = vi.fn(async (url: string, init?: RequestInit) => {
    const path = new URL(url).pathname
    const body = init?.body ? JSON.parse(init.body as string) : undefined
    const custom = reply?.(path, body)
    if (custom) return custom
    if (path === '/api/v1/auth/providers') return json(providers)
    if (path === '/api/v1/auth/login') return json(signedInAs('User', { email: body.email }))
    if (path === '/api/v1/auth/register') return json(signedInAs(null, { email: body.email, displayName: body.displayName }))
    return json({ title: 'Not found' }, 404)
  })
  vi.stubGlobal('fetch', fetchMock)
})

afterEach(() => vi.unstubAllGlobals())

/** Shows the router's query string, to see the login error taken out of it. */
function Search() {
  return <output aria-label="Search">{useLocation().search}</output>
}

const sent = (path: string) => fetchMock.mock.calls.filter(([url]) => new URL(url).pathname === path)

describe('LoginPage', () => {
  it('signs in with the email and password, then holds the account', async () => {
    const { queryClient } = renderWithProviders(<LoginPage />, { me: null })

    await userEvent.type(screen.getByLabelText(/^Email/), 'ana@example.com')
    await userEvent.type(screen.getByLabelText(/^Password/), 'correct horse')
    await userEvent.click(screen.getByRole('button', { name: 'Sign in' }))

    await waitFor(() => expect(queryClient.getQueryData(meQueryKey)).toMatchObject({ role: 'User' }))
    const [[, init]] = sent('/api/v1/auth/login')
    expect(init.method).toBe('POST')
    expect(init.credentials).toBe('include')
    expect(JSON.parse(init.body)).toEqual({ email: 'ana@example.com', password: 'correct horse' })
  })

  it('says why the sign-in failed', async () => {
    reply = path =>
      path === '/api/v1/auth/login' ? json({ title: 'Unauthorized', detail: 'Wrong email or password.' }, 401) : undefined
    const { queryClient } = renderWithProviders(<LoginPage />, { me: null })

    await userEvent.type(screen.getByLabelText(/^Email/), 'ana@example.com')
    await userEvent.type(screen.getByLabelText(/^Password/), 'wrong')
    await userEvent.click(screen.getByRole('button', { name: 'Sign in' }))

    expect(await screen.findByText('Wrong email or password.')).toBeInTheDocument()
    expect(queryClient.getQueryData(meQueryKey)).toBeNull()
  })

  it('creates an account, which then waits for approval', async () => {
    const { queryClient } = renderWithProviders(<LoginPage />, { me: null })

    await userEvent.click(screen.getByRole('button', { name: 'Create an account' }))
    expect(screen.getByRole('heading', { name: 'Create an account' })).toBeInTheDocument()
    await userEvent.type(screen.getByLabelText(/^Display name/), 'Ana')
    await userEvent.type(screen.getByLabelText(/^Email/), 'ana@example.com')
    await userEvent.type(screen.getByLabelText(/^Password/), 'a long passphrase')
    await userEvent.click(screen.getByRole('button', { name: 'Create account' }))

    await waitFor(() => expect(queryClient.getQueryData(meQueryKey)).toMatchObject({ role: null }))
    const [[, init]] = sent('/api/v1/auth/register')
    expect(JSON.parse(init.body)).toEqual({ email: 'ana@example.com', password: 'a long passphrase', displayName: 'Ana' })
  })

  it('says why the account could not be created', async () => {
    reply = path =>
      path === '/api/v1/auth/register' ? json({ title: 'Bad request', detail: 'That email is taken.' }, 400) : undefined
    renderWithProviders(<LoginPage />, { me: null })

    await userEvent.click(screen.getByRole('button', { name: 'Create an account' }))
    await userEvent.type(screen.getByLabelText(/^Display name/), 'Ana')
    await userEvent.type(screen.getByLabelText(/^Email/), 'ana@example.com')
    await userEvent.type(screen.getByLabelText(/^Password/), 'a long passphrase')
    await userEvent.click(screen.getByRole('button', { name: 'Create account' }))

    expect(await screen.findByText('That email is taken.')).toBeInTheDocument()
  })

  it('offers each configured provider, coming back to the page asked for', async () => {
    providers = [
      { name: 'Google', displayName: 'Google' },
      { name: 'GitHub', displayName: 'GitHub' },
    ]
    renderWithProviders(<LoginPage />, { me: null, route: '/heating' })

    const google = await screen.findByRole('link', { name: 'Continue with Google' })
    expect(google).toHaveAttribute(
      'href',
      `http://localhost:5080/api/v1/auth/external/Google?returnUrl=${encodeURIComponent(`${window.location.origin}/heating`)}`,
    )
    expect(screen.getByRole('link', { name: 'Continue with GitHub' })).toBeInTheDocument()
    expect(screen.queryByRole('link', { name: 'Continue with Facebook' })).not.toBeInTheDocument()
  })

  it('shows no providers when none is configured', async () => {
    renderWithProviders(<LoginPage />, { me: null })

    await waitFor(() => expect(sent('/api/v1/auth/providers')).toHaveLength(1))
    expect(screen.queryByText('or')).not.toBeInTheDocument()
    expect(screen.queryByRole('link', { name: /^Continue with/ })).not.toBeInTheDocument()
  })

  it('shows why an external sign-in failed, and takes it out of the address', async () => {
    renderWithProviders(
      <>
        <LoginPage />
        <Search />
      </>,
      { me: null, route: '/?loginError=The%20Google%20sign-in%20was%20cancelled.' },
    )

    expect(screen.getByText('The Google sign-in was cancelled.')).toBeInTheDocument()
    await waitFor(() => expect(screen.getByRole('status', { name: 'Search' })).toBeEmptyDOMElement())
  })
})
