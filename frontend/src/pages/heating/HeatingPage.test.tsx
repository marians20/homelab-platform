import { screen, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import type { HeatingSettings, HeatingStatus, Zone, ZoneTarget } from '../../api/heating'
import { renderWithProviders, signedInAs } from '../../test/render'
import { HeatingPage } from './HeatingPage'

const inOneHour = new Date(Date.now() + 3_600_000).toISOString()

let settings: HeatingSettings
let status: HeatingStatus
let zones: Zone[]
let targets: ZoneTarget[]
let fetchMock: ReturnType<typeof vi.fn>

const zone = (id: number, name: string, extra: Partial<Zone> = {}): Zone => ({
  id,
  name,
  minimumTemperature: 16,
  sensorIds: [`${name.toLowerCase()}-temperature`],
  levelTemperatures: {},
  program: [],
  override: null,
  valveIds: [],
  ...extra,
})

const json = (body: unknown, statusCode = 200) => new Response(JSON.stringify(body), { status: statusCode })

beforeEach(() => {
  settings = {
    enabled: false,
    boilerActuatorId: null,
    timeZone: 'Europe/Bucharest',
    frostFloor: 5,
    turnOnBelow: 0.3,
    turnOffAbove: 0.2,
    minimumOnMinutes: 5,
    minimumOffMinutes: 5,
    guardMargin: 0.5,
    leadCeiling: 1.5,
    maximumRunMinutes: 240,
    staleAfterMinutes: 240,
  }
  status = {
    enabled: true,
    boilerOn: true,
    reason: 'On: Office is 15.8 °C, below its minimum 16.0 °C',
    lastSwitchedAt: new Date(Date.now() - 600_000).toISOString(),
    evaluatedAt: new Date().toISOString(),
    zones: [
      {
        zoneId: 1,
        name: 'Living Room',
        temperature: 21.2,
        minimumTemperature: 16,
        targetTemperature: 21,
        source: 'Program',
        level: 'Comfort',
        lead: true,
        leadDemand: false,
        guardDemand: false,
        evaluatedAt: new Date().toISOString(),
        valvesOpen: null,
      },
      {
        zoneId: 2,
        name: 'Office',
        temperature: 15.8,
        minimumTemperature: 16,
        targetTemperature: 18,
        source: 'Program',
        level: 'Eco',
        lead: false,
        leadDemand: false,
        guardDemand: true,
        evaluatedAt: new Date().toISOString(),
        valvesOpen: true,
      },
    ],
  }
  zones = [zone(1, 'Living Room'), zone(2, 'Office', { override: { kind: 'Boost', temperature: null, until: inOneHour }, valveIds: ['office-valve'] })]
  targets = [
    { zoneId: 1, name: 'Living Room', minimumTemperature: 16, target: { temperature: 21, level: 'Comfort', source: 'Program', lead: true, until: inOneHour } },
    { zoneId: 2, name: 'Office', minimumTemperature: 16, target: { temperature: 21, level: 'Comfort', source: 'Boost', lead: true, until: inOneHour } },
  ]

  // A tiny fake Api for the heating endpoints.
  fetchMock = vi.fn(async (url: string, init?: RequestInit) => {
    const path = new URL(url).pathname.replace('/api/v1/heating', '')
    const body = init?.body ? JSON.parse(init.body as string) : undefined
    if (init?.method === 'PUT' && path === '/enabled') {
      settings = { ...settings, enabled: body.enabled }
      return json(settings)
    }
    if (init?.method) return json(zones[0])
    const routes: Record<string, unknown> = { '/status': status, '/settings': settings, '/zones': zones, '/targets': targets }
    return json(routes[path])
  })
  vi.stubGlobal('fetch', fetchMock)
})

afterEach(() => vi.unstubAllGlobals())

const sent = (method: string) => fetchMock.mock.calls.filter(([, init]) => init?.method === method)

describe('HeatingPage', () => {
  it('shows the boiler, why it is on, and every zone', async () => {
    renderWithProviders(<HeatingPage />)

    const boiler = within(await screen.findByRole('region', { name: 'Boiler' }))
    expect(boiler.getByText('Boiler on')).toBeInTheDocument()
    expect(boiler.getByText('On: Office is 15.8 °C, below its minimum 16.0 °C')).toBeInTheDocument()

    const living = within(screen.getByRole('article', { name: 'Living Room' }))
    expect(living.getByLabelText('Temperature')).toHaveTextContent('21.2 °C')
    expect(living.getByLabelText('Target')).toHaveTextContent('Target 21.0 °C until')
    expect(living.getByText('Leads')).toBeInTheDocument()
    expect(living.getByText('Comfort')).toBeInTheDocument()

    const office = within(screen.getByRole('article', { name: 'Office' }))
    expect(office.getByText('Below minimum')).toBeInTheDocument()
    expect(office.getByText('Valve open')).toBeInTheDocument()
    expect(living.queryByText(/^Valves? (open|closed)$/)).not.toBeInTheDocument()
    expect(office.getByText(/^Boosted until/)).toBeInTheDocument()
  })

  it('turns the heating on', async () => {
    renderWithProviders(<HeatingPage />, { me: signedInAs('User') })

    await userEvent.click(await screen.findByRole('switch'))

    const [url, init] = sent('PUT')[0]
    expect(url).toMatch(/\/api\/v1\/heating\/enabled$/)
    expect(JSON.parse(init.body)).toEqual({ enabled: true })
    expect(await screen.findByText('Heating on')).toBeInTheDocument()
  })

  it('boosts a zone for an hour', async () => {
    renderWithProviders(<HeatingPage />)
    const living = within(await screen.findByRole('article', { name: 'Living Room' }))

    await userEvent.click(living.getByRole('button', { name: 'Boost' }))
    await userEvent.click(await screen.findByRole('menuitem', { name: 'Boost for 1 hour' }))

    const [url, init] = sent('PUT')[0]
    expect(url).toMatch(/\/api\/v1\/heating\/zones\/1\/boost$/)
    expect(JSON.parse(init.body)).toEqual({ minutes: 60 })
  })

  it('holds a zone at its target until the next change, from the side panel', async () => {
    renderWithProviders(<HeatingPage />)
    const living = within(await screen.findByRole('article', { name: 'Living Room' }))

    await userEvent.click(living.getByRole('button', { name: 'Hold' }))
    const panel = within(await screen.findByRole('dialog'))
    expect(panel.getByText('Hold Living Room')).toBeInTheDocument()
    await userEvent.click(panel.getByRole('button', { name: 'Hold' }))

    const [url, init] = sent('PUT')[0]
    expect(url).toMatch(/\/api\/v1\/heating\/zones\/1\/hold$/)
    const body = JSON.parse(init.body)
    expect(body.temperature).toBe(21)
    expect(Math.abs(new Date(body.until).getTime() - new Date(inOneHour).getTime())).toBeLessThan(60_000)
  })

  it('cancels a boost', async () => {
    renderWithProviders(<HeatingPage />)
    const office = within(await screen.findByRole('article', { name: 'Office' }))

    await userEvent.click(office.getByRole('button', { name: 'Cancel boost' }))

    const [url] = sent('DELETE')[0]
    expect(url).toMatch(/\/api\/v1\/heating\/zones\/2\/override$/)
  })

  it('says why a change was refused', async () => {
    fetchMock.mockImplementation(async (url: string, init?: RequestInit) => {
      const path = new URL(url).pathname.replace('/api/v1/heating', '')
      if (init?.method) return json({ title: 'Invalid heating change', detail: 'A hold must end in the future.' }, 400)
      return json({ '/status': status, '/settings': settings, '/zones': zones, '/targets': targets }[path])
    })
    renderWithProviders(<HeatingPage />)
    const living = within(await screen.findByRole('article', { name: 'Living Room' }))

    await userEvent.click(living.getByRole('button', { name: 'Boost' }))
    await userEvent.click(await screen.findByRole('menuitem', { name: 'Boost for 30 minutes' }))

    expect(await screen.findByText('A hold must end in the future.')).toBeInTheDocument()
  })
})

describe('HeatingPage while heating is off', () => {
  it('shows the frost floor, not a target, and offers no hold or boost', async () => {
    targets = targets.map(t => ({ ...t, target: { temperature: 5, level: null, source: 'Off', lead: true, until: null } }))
    zones = zones.map(z => ({ ...z, override: null }))
    renderWithProviders(<HeatingPage />)

    const living = within(await screen.findByRole('article', { name: 'Living Room' }))
    expect(living.getByLabelText('Target')).toHaveTextContent('Kept above 5.0 °C')
    expect(living.queryByText('Leads')).not.toBeInTheDocument()
    expect(living.queryByRole('button', { name: 'Hold' })).not.toBeInTheDocument()
    expect(living.getByText('Turn heating on to hold or boost.')).toBeInTheDocument()
  })
})

describe('HeatingPage for a guest', () => {
  it('only shows: the switch is disabled, and there is no hold, boost or cancel', async () => {
    renderWithProviders(<HeatingPage />, { me: signedInAs('Guest') })

    const living = within(await screen.findByRole('article', { name: 'Living Room' }))
    expect(screen.getByRole('switch')).toBeDisabled()
    expect(living.queryByRole('button', { name: 'Hold' })).not.toBeInTheDocument()
    expect(living.queryByRole('button', { name: 'Boost' })).not.toBeInTheDocument()
    const office = within(screen.getByRole('article', { name: 'Office' }))
    expect(office.getByText(/^Boosted until/)).toBeInTheDocument()
    expect(office.queryByRole('button', { name: 'Cancel boost' })).not.toBeInTheDocument()
  })
})
