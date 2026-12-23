import { screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import type { SettingsFile } from '../api/settingsTransfer'
import { renderWithProviders } from '../test/render'
import { ConfigurationTransfer } from './ConfigurationTransfer'

const exported: SettingsFile = {
  version: 1,
  exportedAt: '2026-12-08T10:00:00Z',
  heating: { timeZone: 'Europe/Bucharest' },
  levels: { Comfort: 21 },
  zones: [{ name: 'Living Room' }, { name: 'Bedroom' }],
  holidays: [{ name: 'Ski trip' }],
  sensors: [],
  actuators: [],
}

let fetchMock: ReturnType<typeof vi.fn>
let importAnswer: Response

beforeEach(() => {
  importAnswer = new Response(
    JSON.stringify({ zones: 2, holidays: 1, sensors: 0, actuators: 0, warnings: ["The sensor 'attic' is not here: it was skipped."] }),
  )
  fetchMock = vi.fn(async (url: string) =>
    new URL(url).pathname === '/api/v1/settings/export' ? new Response(JSON.stringify(exported)) : importAnswer,
  )
  vi.stubGlobal('fetch', fetchMock)
})

afterEach(() => vi.unstubAllGlobals())

const posts = () => fetchMock.mock.calls.filter(([, init]) => (init as RequestInit | undefined)?.method === 'POST')

const pickFile = (content: string) =>
  userEvent.upload(screen.getByTestId('settings-file'), new File([content], 'homelab-settings.json', { type: 'application/json' }))

describe('ConfigurationTransfer', () => {
  it('exports to a dated JSON file', async () => {
    // jsdom has no object URLs.
    const createObjectURL = vi.fn<(blob: Blob) => string>(() => 'blob:settings')
    URL.createObjectURL = createObjectURL
    URL.revokeObjectURL = vi.fn()
    const click = vi.spyOn(HTMLAnchorElement.prototype, 'click').mockImplementation(function (this: HTMLAnchorElement) {
      expect(this.download).toBe('homelab-settings-2026-12-08.json')
    })
    renderWithProviders(<ConfigurationTransfer canImport />)

    await userEvent.click(screen.getByRole('button', { name: 'Export' }))

    await vi.waitFor(() => expect(click).toHaveBeenCalledOnce())
    expect(JSON.parse(await createObjectURL.mock.calls[0][0].text())).toEqual(exported)
    click.mockRestore()
  })

  it('says what a file holds, and replaces the configuration only once confirmed', async () => {
    renderWithProviders(<ConfigurationTransfer canImport />)

    await pickFile(JSON.stringify(exported))

    expect(await screen.findByText(/2 zones, 1 holiday\./)).toBeInTheDocument()
    expect(posts()).toHaveLength(0)
    await userEvent.click(screen.getByRole('button', { name: 'Replace' }))

    expect(await screen.findByText(/Imported 2 zones and 1 holiday\./)).toBeInTheDocument()
    expect(screen.getByText("The sensor 'attic' is not here: it was skipped.")).toBeInTheDocument()
    expect(JSON.parse(posts()[0][1].body)).toEqual(exported)
    expect(screen.queryByRole('button', { name: 'Replace' })).not.toBeInTheDocument()
  })

  it('imports nothing when cancelled', async () => {
    renderWithProviders(<ConfigurationTransfer canImport />)

    await pickFile(JSON.stringify(exported))
    await userEvent.click(await screen.findByRole('button', { name: 'Cancel' }))

    expect(screen.queryByRole('button', { name: 'Replace' })).not.toBeInTheDocument()
    expect(posts()).toHaveLength(0)
  })

  it('refuses a file that is not an exported configuration', async () => {
    renderWithProviders(<ConfigurationTransfer canImport />)

    await pickFile('{"zones": "nope"}')
    expect(await screen.findByText('This file is not an exported configuration.')).toBeInTheDocument()
    await pickFile('not json')
    expect(await screen.findByText('This file is not JSON.')).toBeInTheDocument()

    expect(screen.queryByRole('button', { name: 'Replace' })).not.toBeInTheDocument()
  })

  it('shows why the Api refused the file', async () => {
    importAnswer = new Response(JSON.stringify({ detail: "There are two zones named 'Office'." }), { status: 400 })
    renderWithProviders(<ConfigurationTransfer canImport />)

    await pickFile(JSON.stringify(exported))
    await userEvent.click(await screen.findByRole('button', { name: 'Replace' }))

    expect(await screen.findByText("There are two zones named 'Office'.")).toBeInTheDocument()
  })
})
