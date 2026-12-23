import { screen, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import type { Actuator } from '../../api/actuators'
import { renderWithProviders, signedInAs } from '../../test/render'
import { ActuatorsPage } from './ActuatorsPage'

const actuator = (id: string, extra: Partial<Actuator>): Actuator => ({
  id,
  entityId: `switch.${id.replaceAll('-', '_')}`,
  name: id,
  area: null,
  kind: null,
  missing: false,
  firstSeenAt: '2026-12-01T08:00:00Z',
  lastSeenAt: '2026-12-01T08:00:00Z',
  state: 'Off',
  ...extra,
})

let list: Actuator[]
let heatingOn: boolean
let fetchMock: ReturnType<typeof vi.fn>

beforeEach(() => {
  list = [
    actuator('centrala', { name: 'Centrala', area: 'Kitchen', kind: 'Boiler' }),
    actuator('printer-plug', { name: 'Printer Plug', area: 'Office', state: 'On' }),
    actuator('old-plug', { name: 'Old Plug', missing: true, state: null }),
    actuator('upstairs-valve', { name: 'Upstairs Valve', kind: 'Valve' }),
    actuator('spare-valve', { name: 'Spare Valve', kind: 'Valve' }),
  ]
  heatingOn = false
  // A tiny fake Api: GET lists, PUT .../state and .../kind change one actuator and return it.
  fetchMock = vi.fn(async (url: string, init?: RequestInit) => {
    const path = new URL(url).pathname
    if (path === '/api/v1/heating/settings') {
      return new Response(JSON.stringify({ enabled: heatingOn, boilerActuatorId: null }), { status: 200 })
    }
    if (path === '/api/v1/heating/zones') {
      return new Response(JSON.stringify([{ id: 1, name: 'Bedroom', valveIds: ['upstairs-valve'] }]), { status: 200 })
    }
    if (init?.method === 'PUT') {
      const [, , , , id, what] = path.split('/')
      const body = JSON.parse(init.body as string)
      const index = list.findIndex(a => a.id === id)
      list[index] = what === 'state' ? { ...list[index], state: body.on ? 'On' : 'Off' } : { ...list[index], kind: body.kind }
      return new Response(JSON.stringify(list[index]), { status: 200 })
    }
    return new Response(JSON.stringify(list), { status: 200 })
  })
  vi.stubGlobal('fetch', fetchMock)
})

afterEach(() => vi.unstubAllGlobals())

describe('ActuatorsPage', () => {
  it('puts the boiler and the valves in a Heating section first, then the areas', async () => {
    renderWithProviders(<ActuatorsPage />)

    const sections = await screen.findAllByRole('region')
    expect(sections.map(s => s.getAttribute('aria-label'))).toEqual(['Heating', 'Office', 'No area'])
    expect(within(sections[0]).getByLabelText('Boiler')).toBeInTheDocument()
    expect(within(sections[0]).getAllByLabelText('Zone valve')).toHaveLength(2)
  })

  it('locks the valves of the zones while heating is on, but not a valve no zone uses', async () => {
    heatingOn = true
    renderWithProviders(<ActuatorsPage />)

    const used = within(await screen.findByRole('article', { name: 'Upstairs Valve' }))
    expect(await used.findByText('Controlled by heating')).toBeInTheDocument()
    expect(used.getByRole('switch')).toBeDisabled()
    expect(within(screen.getByRole('article', { name: 'Spare Valve' })).getByRole('switch')).toBeEnabled()
  })

  it('turns the boiler on', async () => {
    renderWithProviders(<ActuatorsPage />)

    await userEvent.click(await screen.findByRole('switch', { name: 'Turn Centrala on' }))

    expect(await screen.findByRole('switch', { name: 'Turn Centrala off' })).toBeChecked()
    const [url, init] = fetchMock.mock.calls.find(([, i]) => i?.method === 'PUT')!
    expect(url).toMatch(/\/api\/v1\/actuators\/centrala\/state$/)
    expect(JSON.parse(init.body)).toEqual({ on: true })
  })

  it('locks the boiler while heating is on, since the controller owns it', async () => {
    heatingOn = true
    renderWithProviders(<ActuatorsPage />)

    const card = within(await screen.findByRole('article', { name: 'Centrala' }))
    expect(await card.findByText('Controlled by heating')).toBeInTheDocument()
    expect(card.getByRole('switch')).toBeDisabled()
    expect(within(screen.getByRole('article', { name: 'Printer Plug' })).getByRole('switch')).toBeEnabled()
  })

  it('cannot switch a missing actuator', async () => {
    renderWithProviders(<ActuatorsPage />)

    const card = within(await screen.findByRole('article', { name: 'Old Plug' }))
    expect(card.getByRole('switch')).toBeDisabled()
    expect(card.getByText('Missing')).toBeInTheDocument()
  })

  it('marks a switch as the boiler', async () => {
    renderWithProviders(<ActuatorsPage />)
    const card = within(await screen.findByRole('article', { name: 'Printer Plug' }))

    await userEvent.click(card.getByRole('combobox', { name: 'Kind' }))
    await userEvent.click(await screen.findByRole('option', { name: 'Boiler' }))

    const [url, init] = fetchMock.mock.calls.find(([, i]) => i?.method === 'PUT')!
    expect(url).toMatch(/\/api\/v1\/actuators\/printer-plug\/kind$/)
    expect(JSON.parse(init.body)).toEqual({ kind: 'Boiler' })
    expect(within(await screen.findByRole('region', { name: 'Heating' })).getByText('Printer Plug')).toBeInTheDocument()
  })

  it('shows why switching failed', async () => {
    fetchMock.mockImplementation(async (_url: string, init?: RequestInit) =>
      init?.method === 'PUT'
        ? new Response(JSON.stringify({ title: 'Home Assistant request failed', detail: 'relay offline' }), { status: 502 })
        : new Response(JSON.stringify(list), { status: 200 }),
    )
    renderWithProviders(<ActuatorsPage />)

    await userEvent.click(await screen.findByRole('switch', { name: 'Turn Centrala on' }))

    expect(await screen.findByText('relay offline')).toBeInTheDocument()
  })
})

describe('ActuatorsPage for a user', () => {
  it('switches, but shows the kind instead of a select, and offers no discovery', async () => {
    renderWithProviders(<ActuatorsPage />, { me: signedInAs('User') })

    const boiler = within(await screen.findByRole('article', { name: 'Centrala' }))
    expect(boiler.getByRole('switch', { name: 'Turn Centrala on' })).toBeEnabled()
    expect(boiler.queryByRole('combobox')).not.toBeInTheDocument()
    expect(boiler.getByText('Boiler')).toBeInTheDocument()
    expect(screen.queryByRole('button', { name: 'Discover switches' })).not.toBeInTheDocument()
  })
})
