import { fireEvent, screen, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import type { HeatingSettings, Holiday, Zone } from '../../api/heating'
import { renderWithProviders, signedInAs } from '../../test/render'
import { SchedulePage } from './SchedulePage'

const weekdays: Zone['program'][number]['days'] = ['Monday', 'Tuesday', 'Wednesday', 'Thursday', 'Friday']

let zones: Zone[]
let holidays: Holiday[]
let settings: HeatingSettings
let reply: ((path: string, method: string) => Response | undefined) | undefined
let fetchMock: ReturnType<typeof vi.fn>

const json = (body: unknown, status = 200) => new Response(body === undefined ? null : JSON.stringify(body), { status })

beforeEach(() => {
  zones = [
    {
      id: 1,
      name: 'Living Room',
      minimumTemperature: 16,
      sensorIds: ['livingroom-thermometer-temperature'],
      levelTemperatures: {},
      program: [
        { days: weekdays, time: '06:30:00', level: 'Comfort', lead: true },
        { days: weekdays, time: '22:00:00', level: 'Night', lead: true },
      ],
      override: null,
      valveIds: ['upstairs-valve'],
    },
    { id: 2, name: 'Office', minimumTemperature: 16, sensorIds: [], levelTemperatures: { Comfort: 20 }, program: [], override: null, valveIds: [] },
  ]
  holidays = [
    { id: 7, name: 'Ski trip', start: '2027-01-10T08:00:00Z', end: '2027-01-14T16:00:00Z', level: 'Frost', priority: 0, zoneId: null },
  ]
  settings = {
    enabled: true,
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
  reply = undefined

  // A tiny fake Api: GETs answer from the variables above, every change answers 200 (204 for a delete).
  fetchMock = vi.fn(async (url: string, init?: RequestInit) => {
    const path = new URL(url).pathname
    const method = init?.method ?? 'GET'
    const custom = reply?.(path, method)
    if (custom) return custom
    if (method === 'DELETE') return new Response(null, { status: 204 })
    if (method !== 'GET') return json(JSON.parse(init!.body as string))
    const routes: Record<string, unknown> = {
      '/api/v1/heating/zones': zones,
      '/api/v1/heating/levels': { Comfort: 21, Eco: 18, Night: 17, Frost: 7 },
      '/api/v1/heating/holidays': holidays,
      '/api/v1/heating/settings': settings,
      '/api/v1/sensors': [
        { id: 'livingroom-thermometer-temperature', name: 'LivingRoom Thermometer', area: 'Living Room' },
        { id: 'office-thermometer-temperature', name: 'Office Thermometer', area: 'Office' },
      ],
      '/api/v1/actuators': [
        { id: 'centrala', entityId: 'switch.centrala', name: 'Centrala', kind: 'Boiler' },
        { id: 'upstairs-valve', entityId: 'switch.upstairs_valve', name: 'Upstairs Valve', kind: 'Valve' },
        { id: 'office-valve', entityId: 'switch.office_valve', name: 'Office Valve', kind: 'Valve' },
      ],
    }
    return json(routes[path])
  })
  vi.stubGlobal('fetch', fetchMock)
})

afterEach(() => vi.unstubAllGlobals())

const sent = (method: string) => fetchMock.mock.calls.filter(([, init]) => init?.method === method)
const bodyOf = (call: unknown[]) => JSON.parse((call[1] as RequestInit).body as string)

describe('SchedulePage', () => {
  it('shows each zone’s week, the levels and the holidays', async () => {
    renderWithProviders(<SchedulePage />)

    const living = within(await screen.findByRole('article', { name: 'Living Room' }))
    expect(living.getByRole('img', { name: /^Monday:/ })).toHaveAccessibleName(
      'Monday: Night 17.0 °C 00:00–06:30, leads; Comfort 21.0 °C 06:30–22:00, leads; Night 17.0 °C 22:00–24:00, leads',
    )
    const office = within(screen.getByRole('article', { name: 'Office' }))
    expect(office.getByText(/^No program: the zone sits at Frost/)).toBeInTheDocument()
    expect(office.getByText('Comfort 20.0 °C')).toBeInTheDocument()
    expect(office.getByText('0 sensors')).toBeInTheDocument()
    expect(within(screen.getByRole('region', { name: 'Holidays' })).getByText('Ski trip')).toBeInTheDocument()
  })

  it('edits a program in the side panel and saves the whole of it', async () => {
    renderWithProviders(<SchedulePage />)
    const living = within(await screen.findByRole('article', { name: 'Living Room' }))

    await userEvent.click(living.getByRole('button', { name: 'Edit program' }))
    const panel = within(await screen.findByRole('dialog'))
    await userEvent.click(panel.getByRole('button', { name: 'Remove point 2' }))
    const point = within(panel.getByRole('group', { name: 'Point 1' }))
    await userEvent.click(point.getByRole('button', { name: 'Saturday' }))
    fireEvent.change(point.getByLabelText('Time'), { target: { value: '07:15' } })
    await userEvent.click(panel.getByRole('button', { name: 'Save program' }))

    const [call] = sent('PUT')
    expect(call[0]).toMatch(/\/api\/v1\/heating\/zones\/1\/program$/)
    expect(bodyOf(call)).toEqual([{ days: [...weekdays, 'Saturday'], time: '07:15', level: 'Comfort', lead: true }])
    expect(await screen.findByText('Living Room: program saved.')).toBeInTheDocument()
  })

  it('will not save a program with two points at the same time', async () => {
    renderWithProviders(<SchedulePage />)
    const living = within(await screen.findByRole('article', { name: 'Living Room' }))

    await userEvent.click(living.getByRole('button', { name: 'Edit program' }))
    const panel = within(await screen.findByRole('dialog'))
    fireEvent.change(within(panel.getByRole('group', { name: 'Point 2' })).getByLabelText('Time'), { target: { value: '06:30' } })

    expect(panel.getByText('Two points switch on Monday at 06:30.')).toBeInTheDocument()
    expect(panel.getByRole('button', { name: 'Save program' })).toBeDisabled()
  })

  it('copies another zone’s program', async () => {
    renderWithProviders(<SchedulePage />)
    const office = within(await screen.findByRole('article', { name: 'Office' }))

    await userEvent.click(office.getByRole('button', { name: 'Edit program' }))
    const panel = within(await screen.findByRole('dialog'))
    await userEvent.click(panel.getByRole('combobox', { name: 'Copy the program of' }))
    await userEvent.click(await screen.findByRole('option', { name: 'Living Room' }))
    await userEvent.click(panel.getByRole('button', { name: 'Save program' }))

    expect(bodyOf(sent('PUT')[0])).toEqual([
      { days: weekdays, time: '06:30', level: 'Comfort', lead: true },
      { days: weekdays, time: '22:00', level: 'Night', lead: true },
    ])
  })

  it('adds a zone with the default minimum', async () => {
    renderWithProviders(<SchedulePage />)

    await userEvent.click(await screen.findByRole('button', { name: 'Add zone' }))
    const panel = within(await screen.findByRole('dialog'))
    await userEvent.type(panel.getByRole('textbox', { name: 'Name' }), 'Bathroom')
    await userEvent.click(panel.getByRole('button', { name: 'Add zone' }))

    const [call] = sent('POST')
    expect(bodyOf(call)).toEqual({ name: 'Bathroom', minimumTemperature: 16, sensorIds: [], levelTemperatures: {}, valveIds: [] })
  })

  it('gives a zone valves, shared with another zone, but never the boiler', async () => {
    renderWithProviders(<SchedulePage />)
    const office = within(await screen.findByRole('article', { name: 'Office' }))

    await userEvent.click(office.getByRole('button', { name: 'Edit zone' }))
    const panel = within(await screen.findByRole('dialog'))
    await userEvent.click(panel.getByRole('combobox', { name: 'Valves' }))
    expect(await screen.findByRole('option', { name: /Office Valve/ })).toBeInTheDocument()
    expect(screen.queryByRole('option', { name: /Centrala/ })).not.toBeInTheDocument()
    await userEvent.click(screen.getByRole('option', { name: /Upstairs Valve/ }))
    await userEvent.click(screen.getByRole('option', { name: /Office Valve/ }))
    await userEvent.keyboard('{Escape}')
    await userEvent.click(panel.getByRole('button', { name: 'Save zone' }))

    expect(bodyOf(sent('PUT')[0]).valveIds).toEqual(['upstairs-valve', 'office-valve'])
  })

  it('shows in the panel why the Api refused a zone', async () => {
    reply = (path, method) =>
      method === 'PUT' && path === '/api/v1/heating/zones/2'
        ? json({ title: 'Invalid heating change', detail: "There is already a zone named 'Living Room'." }, 400)
        : undefined
    renderWithProviders(<SchedulePage />)
    const office = within(await screen.findByRole('article', { name: 'Office' }))

    await userEvent.click(office.getByRole('button', { name: 'Edit zone' }))
    const panel = within(await screen.findByRole('dialog'))
    const name = panel.getByRole('textbox', { name: 'Name' })
    await userEvent.clear(name)
    await userEvent.type(name, 'Living Room')
    await userEvent.click(panel.getByRole('button', { name: 'Save zone' }))

    expect(await panel.findByText("There is already a zone named 'Living Room'.")).toBeInTheDocument()
    expect(bodyOf(sent('PUT')[0]).levelTemperatures).toEqual({ Comfort: 20 })
  })

  it('deletes a zone only on the second click', async () => {
    renderWithProviders(<SchedulePage />)
    const office = within(await screen.findByRole('article', { name: 'Office' }))

    await userEvent.click(office.getByRole('button', { name: 'Edit zone' }))
    const panel = within(await screen.findByRole('dialog'))
    await userEvent.click(panel.getByRole('button', { name: 'Delete zone' }))
    expect(sent('DELETE')).toHaveLength(0)
    await userEvent.click(panel.getByRole('button', { name: 'Click again to delete the zone' }))

    expect(sent('DELETE')[0][0]).toMatch(/\/api\/v1\/heating\/zones\/2$/)
    expect(await screen.findByText('Office deleted.')).toBeInTheDocument()
  })

  it('adds a holiday for every zone', async () => {
    renderWithProviders(<SchedulePage />)

    await userEvent.click(await screen.findByRole('button', { name: 'Add holiday' }))
    const panel = within(await screen.findByRole('dialog'))
    fireEvent.change(panel.getByLabelText('From'), { target: { value: '2027-02-01T08:00' } })
    fireEvent.change(panel.getByLabelText('Until'), { target: { value: '2027-02-03T18:00' } })
    await userEvent.click(panel.getByRole('button', { name: 'Add holiday' }))

    expect(bodyOf(sent('POST')[0])).toEqual({
      name: 'Away',
      start: new Date('2027-02-01T08:00').toISOString(),
      end: new Date('2027-02-03T18:00').toISOString(),
      level: 'Eco',
      priority: 0,
      zoneId: null,
    })
  })

  it('saves changed level temperatures', async () => {
    renderWithProviders(<SchedulePage />)
    const levels = within(await screen.findByRole('region', { name: 'Levels' }))
    expect(levels.getByRole('button', { name: 'Save levels' })).toBeDisabled()

    const comfort = levels.getByRole('spinbutton', { name: 'Comfort' })
    await userEvent.clear(comfort)
    await userEvent.type(comfort, '21.5')
    await userEvent.click(levels.getByRole('button', { name: 'Save levels' }))

    expect(bodyOf(sent('PUT')[0])).toEqual({ Comfort: 21.5, Eco: 18, Night: 17, Frost: 7 })
  })

  it('saves the controller settings, keeping the heating switch as it is', async () => {
    renderWithProviders(<SchedulePage />)

    await userEvent.click(await screen.findByRole('button', { name: 'Controller settings' }))
    const panel = within(await screen.findByRole('dialog'))
    const margin = panel.getByRole('spinbutton', { name: 'Start below target by' })
    await userEvent.clear(margin)
    await userEvent.type(margin, '0.5')
    await userEvent.click(panel.getByRole('button', { name: 'Save settings' }))

    expect(bodyOf(sent('PUT')[0])).toEqual({ ...settings, turnOnBelow: 0.5 })
  })
})

describe('SchedulePage for a user', () => {
  it('offers no controller settings, which are for administrators', async () => {
    renderWithProviders(<SchedulePage />, { me: signedInAs('User') })

    await screen.findByRole('article', { name: 'Living Room' })
    expect(screen.getByRole('button', { name: 'Add zone' })).toBeInTheDocument()
    expect(screen.queryByRole('button', { name: 'Controller settings' })).not.toBeInTheDocument()
  })
})
