import { screen } from '@testing-library/react'
import { afterEach, describe, expect, it, vi } from 'vitest'
import { renderWithProviders } from '../../test/render'
import { SensorSparkline } from './SensorSparkline'

const now = Date.parse('2026-12-08T10:00:00Z')

function mockHistory(status: number, body: unknown) {
  const fetchMock = vi.fn(async () => new Response(JSON.stringify(body), { status }))
  vi.stubGlobal('fetch', fetchMock)
  return fetchMock
}

afterEach(() => vi.unstubAllGlobals())

describe('SensorSparkline', () => {
  it('asks for the last 24 hours and shows their low and high, leaving out unavailable times', async () => {
    const fetchMock = mockHistory(200, [
      { timestamp: '2026-12-07T10:30:00Z', value: 14.25 },
      { timestamp: '2026-12-07T18:00:00Z', value: null },
      { timestamp: '2026-12-08T06:00:00Z', value: 16.5 },
    ])

    renderWithProviders(<SensorSparkline sensorId="kitchen" unit="°C" now={now} />)

    expect(await screen.findByText('24h · low 14.3 °C · high 16.5 °C')).toBeInTheDocument()
    expect(fetchMock).toHaveBeenCalledWith(expect.stringMatching(/\/api\/v1\/sensors\/kitchen\/history\?hours=24$/), expect.anything())
  })

  it('says so when there are no values in the period', async () => {
    mockHistory(200, [{ timestamp: '2026-12-07T18:00:00Z', value: null }])

    renderWithProviders(<SensorSparkline sensorId="kitchen" unit="°C" now={now} />)

    expect(await screen.findByText('No values in the last 24 hours')).toBeInTheDocument()
  })

  it('shows why the history could not be loaded', async () => {
    mockHistory(503, { title: 'Home Assistant request failed', detail: 'timed out' })

    renderWithProviders(<SensorSparkline sensorId="kitchen" unit="°C" now={now} />)

    expect(await screen.findByText('No history: timed out')).toBeInTheDocument()
  })
})
