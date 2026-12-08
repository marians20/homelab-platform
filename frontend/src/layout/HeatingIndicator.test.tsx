import { screen } from '@testing-library/react'
import { afterEach, describe, expect, it, vi } from 'vitest'
import type { HeatingStatus } from '../api/heating'
import { renderWithProviders } from '../test/render'
import { HeatingIndicator } from './HeatingIndicator'

function serve(status: Partial<HeatingStatus> | null) {
  vi.stubGlobal(
    'fetch',
    vi.fn(async () =>
      status === null
        ? new Response(JSON.stringify({ title: 'Down' }), { status: 500 })
        : new Response(
            JSON.stringify({
              enabled: true,
              boilerOn: false,
              reason: 'All zones at target.',
              lastSwitchedAt: null,
              evaluatedAt: '2026-12-08T10:00:00Z',
              zones: [],
              ...status,
            }),
            { status: 200 },
          ),
    ),
  )
}

afterEach(() => vi.unstubAllGlobals())

describe('HeatingIndicator', () => {
  it('shows Heating when the boiler is on, and links to the Heating page', async () => {
    serve({ boilerOn: true, reason: 'Living Room 19.6 °C, below 21 °C.' })
    renderWithProviders(<HeatingIndicator />)

    const chip = await screen.findByRole('link', { name: 'Heating: Heating' })
    expect(chip).toHaveAttribute('href', '/heating')
    expect(chip).toHaveClass('MuiChip-filled')
  })

  it('shows Idle when heating is on but the boiler is off', async () => {
    serve({ enabled: true, boilerOn: false })
    renderWithProviders(<HeatingIndicator />)

    expect(await screen.findByRole('link', { name: 'Heating: Idle' })).toHaveClass('MuiChip-outlined')
  })

  it('shows Off when heating is turned off', async () => {
    serve({ enabled: false, boilerOn: false })
    renderWithProviders(<HeatingIndicator />)

    expect(await screen.findByRole('link', { name: 'Heating: Off' })).toBeInTheDocument()
  })

  it('shows Unknown when the status cannot be read', async () => {
    serve(null)
    renderWithProviders(<HeatingIndicator />)

    expect(await screen.findByRole('link', { name: 'Heating: Unknown' })).toBeInTheDocument()
  })
})
