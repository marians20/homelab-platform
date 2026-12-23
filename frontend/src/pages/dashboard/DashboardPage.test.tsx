import { screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { afterEach, describe, expect, it, vi } from 'vitest'
import type { Sensor } from '../../api/sensors'
import { renderWithProviders, signedInAs } from '../../test/render'
import { DashboardPage } from './DashboardPage'

vi.mock('../../api/useLiveSensorReadings', () => ({ useLiveSensorReadings: () => 'live' }))

const sensors: Partial<Sensor>[] = [
  { id: 'kitchen', name: 'Kitchen Thermometer', area: 'Kitchen', value: 15, unit: '°C', status: 'Ok' },
  { id: 'bedroom', name: 'Bedroom Thermometer', area: 'Bedroom', value: 20.3, unit: '°C', status: 'Ok', estimated: true },
  { id: 'attic', name: 'Attic', area: null, value: null, unit: null, status: null, missing: true },
]

function mockApi(responses: Record<string, unknown>) {
  const fetchMock = vi.fn(async (url: string) => {
    const path = new URL(url).pathname
    return new Response(JSON.stringify(responses[path]), { status: path in responses ? 200 : 404 })
  })
  vi.stubGlobal('fetch', fetchMock)
  return fetchMock
}

const enabled = (s: Partial<Sensor>) => ({ enabled: true, missing: false, lastChanged: null, estimated: false, ...s })

afterEach(() => vi.unstubAllGlobals())

describe('DashboardPage', () => {
  it('shows the sensors grouped by area, areas sorted and "No area" last', async () => {
    mockApi({ '/api/v1/sensors': sensors.map(enabled) })

    renderWithProviders(<DashboardPage />)

    const sections = await screen.findAllByRole('region')
    expect(sections.map(s => s.getAttribute('aria-label'))).toEqual(['Bedroom', 'Kitchen', 'No area'])
    const kitchen = within(screen.getByRole('article', { name: 'Kitchen Thermometer' }))
    expect(kitchen.getByText('15')).toBeInTheDocument()
    expect(kitchen.queryByText('Estimated')).not.toBeInTheDocument()
    expect(within(screen.getByRole('article', { name: 'Bedroom Thermometer' })).getByText('Estimated')).toBeInTheDocument()
    expect(within(screen.getByRole('article', { name: 'Attic' })).getByText('Missing')).toBeInTheDocument()
  })

  it('runs a discovery and reports what changed', async () => {
    const fetchMock = mockApi({
      '/api/v1/sensors': [],
      '/api/v1/sensors/discover': { added: 2, updated: 0, missing: 1, total: 6 },
    })
    renderWithProviders(<DashboardPage />)
    await screen.findByText(/No sensors yet/)

    await userEvent.click(screen.getByRole('button', { name: 'Discover sensors' }))

    expect(await screen.findByText(/2 added, 0 updated, 1 missing, 6 sensors/)).toBeInTheDocument()
    await waitFor(() => expect(fetchMock.mock.calls.filter(([url]) => url.endsWith('/api/v1/sensors'))).toHaveLength(2))
  })

  it('shows the error the Api sent when the sensors cannot be read', async () => {
    vi.stubGlobal(
      'fetch',
      vi.fn(async () => new Response(JSON.stringify({ title: 'Home Assistant request failed', detail: 'boom' }), { status: 503 })),
    )

    renderWithProviders(<DashboardPage />)

    expect(await screen.findByText(/Could not load the sensors: boom/)).toBeInTheDocument()
  })
})

describe('DashboardPage for a user', () => {
  it('offers no discovery, which is for administrators', async () => {
    mockApi({ '/api/v1/sensors': [] })

    renderWithProviders(<DashboardPage />, { me: signedInAs('User') })

    expect(await screen.findByText(/An administrator has to run a discovery/)).toBeInTheDocument()
    expect(screen.queryByRole('button', { name: 'Discover sensors' })).not.toBeInTheDocument()
  })
})
