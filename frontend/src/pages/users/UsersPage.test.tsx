import { screen, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import type { User } from '../../api/users'
import { renderWithProviders, signedInAs } from '../../test/render'
import { UsersPage } from './UsersPage'

let users: User[]
let reply: ((path: string, method: string) => Response | undefined) | undefined
let fetchMock: ReturnType<typeof vi.fn>

const user = (id: number, displayName: string, extra: Partial<User> = {}): User => ({
  id,
  email: `${displayName.toLowerCase()}@example.com`,
  displayName,
  role: 'User',
  logins: ['Local'],
  createdAt: '2026-12-01T08:00:00Z',
  lastLoginAt: '2026-12-20T18:30:00Z',
  ...extra,
})

const json = (body: unknown, status = 200) => new Response(JSON.stringify(body), { status })

beforeEach(() => {
  users = [
    user(1, 'Ana', { role: 'Admin' }),
    user(2, 'Bogdan', { role: 'Guest', logins: ['Google'] }),
    user(3, 'Mara', { role: null, logins: ['GitHub'], lastLoginAt: null }),
  ]
  reply = undefined
  // A tiny fake Api: GET lists the accounts, PUT .../role changes one and returns it, DELETE answers 204.
  fetchMock = vi.fn(async (url: string, init?: RequestInit) => {
    const path = new URL(url).pathname
    const method = init?.method ?? 'GET'
    const custom = reply?.(path, method)
    if (custom) return custom
    if (method === 'DELETE') return new Response(null, { status: 204 })
    if (method === 'PUT') {
      const id = Number(path.split('/')[4])
      const changed = { ...users.find(u => u.id === id)!, role: JSON.parse(init!.body as string).role }
      return json(changed)
    }
    return json(users)
  })
  vi.stubGlobal('fetch', fetchMock)
})

afterEach(() => vi.unstubAllGlobals())

const sent = (method: string) => fetchMock.mock.calls.filter(([, init]) => init?.method === method)
const rows = () => screen.getAllByRole('row').slice(1)
const row = (name: string) => within(screen.getByRole('row', { name }))

describe('UsersPage', () => {
  it('lists the accounts, those waiting for approval first', async () => {
    renderWithProviders(<UsersPage />, { me: signedInAs('Admin', { id: 1 }) })

    await screen.findByRole('row', { name: 'Mara' })
    expect(rows().map(r => r.getAttribute('aria-label'))).toEqual(['Mara', 'Ana', 'Bogdan'])
    const mara = row('Mara')
    expect(mara.getByText('Waiting for approval')).toBeInTheDocument()
    expect(mara.getByText('mara@example.com')).toBeInTheDocument()
    expect(mara.getByText('GitHub')).toBeInTheDocument()
    expect(mara.getByText('Never')).toBeInTheDocument()
    expect(mara.getByRole('combobox', { name: 'Role of Mara' })).toHaveTextContent('Pending')
    expect(row('Bogdan').getByRole('combobox', { name: 'Role of Bogdan' })).toHaveTextContent('Guest')
  })

  it('gives an account a role', async () => {
    renderWithProviders(<UsersPage />, { me: signedInAs('Admin', { id: 1 }) })

    await userEvent.click(await screen.findByRole('combobox', { name: 'Role of Mara' }))
    await userEvent.click(await screen.findByRole('option', { name: 'User' }))

    const [url, init] = sent('PUT')[0]
    expect(url).toMatch(/\/api\/v1\/users\/3\/role$/)
    expect(JSON.parse(init.body)).toEqual({ role: 'User' })
    expect(await screen.findByText('Mara is now User.')).toBeInTheDocument()
  })

  it('sends a null role to make an account wait for approval again', async () => {
    renderWithProviders(<UsersPage />, { me: signedInAs('Admin', { id: 1 }) })

    await userEvent.click(await screen.findByRole('combobox', { name: 'Role of Bogdan' }))
    await userEvent.click(await screen.findByRole('option', { name: 'Pending' }))

    expect(JSON.parse(sent('PUT')[0][1].body)).toEqual({ role: null })
  })

  it('does not let you change or delete your own account', async () => {
    renderWithProviders(<UsersPage />, { me: signedInAs('Admin', { id: 1 }) })

    await screen.findByRole('row', { name: 'Ana' })
    const ana = row('Ana')
    expect(ana.getByText('You')).toBeInTheDocument()
    expect(ana.getByRole('combobox', { name: 'Role of Ana' })).toHaveAttribute('aria-disabled', 'true')
    expect(ana.getByRole('button', { name: 'Delete account' })).toBeDisabled()
  })

  it('deletes an account only on the second click', async () => {
    renderWithProviders(<UsersPage />, { me: signedInAs('Admin', { id: 1 }) })
    await screen.findByRole('row', { name: 'Bogdan' })

    await userEvent.click(row('Bogdan').getByRole('button', { name: 'Delete account' }))
    expect(sent('DELETE')).toHaveLength(0)
    await userEvent.click(row('Bogdan').getByRole('button', { name: 'Click again to delete the account' }))

    expect(sent('DELETE')[0][0]).toMatch(/\/api\/v1\/users\/2$/)
    expect(await screen.findByText('Bogdan deleted.')).toBeInTheDocument()
  })

  it('says why the Api refused a change', async () => {
    reply = (_, method) =>
      method === 'PUT' ? json({ title: 'Bad request', detail: 'The last administrator cannot lose the role.' }, 400) : undefined
    users = [user(1, 'Ana', { role: 'Admin' }), user(4, 'Dan', { role: 'Admin' })]
    renderWithProviders(<UsersPage />, { me: signedInAs('Admin', { id: 1 }) })

    await userEvent.click(await screen.findByRole('combobox', { name: 'Role of Dan' }))
    await userEvent.click(await screen.findByRole('option', { name: 'Guest' }))

    expect(await screen.findByText('The last administrator cannot lose the role.')).toBeInTheDocument()
  })
})
