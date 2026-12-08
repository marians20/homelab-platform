import { screen, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { renderWithProviders } from '../../test/render'
import { DevicesPage } from './DevicesPage'
import { devices } from './testDevices'

const list = [devices.tv, devices.fridge, devices.thermometer, devices.plug, devices.addOn, devices.amp]

beforeEach(() => {
  vi.stubGlobal('fetch', vi.fn(async () => new Response(JSON.stringify(list), { status: 200 })))
})

afterEach(() => vi.unstubAllGlobals())

describe('DevicesPage', () => {
  it('groups the devices by area and hides system devices', async () => {
    renderWithProviders(<DevicesPage />)

    const sections = await screen.findAllByRole('region')
    expect(sections.map(s => s.getAttribute('aria-label'))).toEqual(['Kitchen', 'Living Room', 'Office', 'No area'])
    expect(screen.getByText('5 of 6')).toBeInTheDocument()
    expect(screen.queryByRole('article', { name: 'Terminal & SSH' })).not.toBeInTheDocument()
    expect(within(screen.getByRole('article', { name: 'Family Room TV' })).getByLabelText('TV')).toBeInTheDocument()
  })

  it('shows system devices on request', async () => {
    renderWithProviders(<DevicesPage />)
    await screen.findAllByRole('region')

    await userEvent.click(screen.getByRole('switch', { name: 'Show system' }))

    expect(screen.getByRole('article', { name: 'Terminal & SSH' })).toBeInTheDocument()
    expect(screen.getByText('6 of 6')).toBeInTheDocument()
  })

  it('searches by name, maker, model, area or kind', async () => {
    renderWithProviders(<DevicesPage />)
    await screen.findAllByRole('region')

    await userEvent.type(screen.getByRole('textbox', { name: 'Search devices' }), 'kitchen')

    expect(screen.getAllByRole('article').map(a => a.getAttribute('aria-label'))).toEqual([
      'Refrigerator',
      'Kitchen Thermometer',
    ])
  })

  it("opens a device's entities and their states in the side panel", async () => {
    renderWithProviders(<DevicesPage />)

    await userEvent.click(within(await screen.findByRole('article', { name: 'Kitchen Thermometer' })).getByRole('button'))

    const panel = await screen.findByRole('dialog')
    expect(within(panel).getByText('sensor.kitchen_temperature')).toBeInTheDocument()
    expect(within(panel).getByText('15')).toBeInTheDocument()
  })
})
