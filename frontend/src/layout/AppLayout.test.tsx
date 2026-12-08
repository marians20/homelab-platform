import { screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { renderWithProviders } from '../test/render'
import { AppLayout } from './AppLayout'

function setScreen(desktop: boolean) {
  vi.stubGlobal('matchMedia', (query: string) => ({
    matches: desktop && query.includes('min-width'),
    media: query,
    onchange: null,
    addEventListener: () => {},
    removeEventListener: () => {},
    addListener: () => {},
    removeListener: () => {},
    dispatchEvent: () => false,
  }))
  // The top bar polls the heating status.
  vi.stubGlobal('fetch', async () => new Response(JSON.stringify({ enabled: false, boilerOn: false, zones: [] })))
}

const drawer = () => document.querySelector('.MuiDrawer-root')

describe('AppLayout on desktop', () => {
  beforeEach(() => setScreen(true))
  afterEach(() => vi.unstubAllGlobals())

  it('starts pinned open', () => {
    renderWithProviders(<AppLayout />)

    expect(screen.getByRole('button', { name: 'Collapse navigation' })).toHaveAttribute('aria-expanded', 'true')
    expect(drawer()).toHaveAttribute('data-pinned', 'true')
  })

  it('collapses to icons, and remembers it', async () => {
    const { unmount } = renderWithProviders(<AppLayout />)

    await userEvent.click(screen.getByRole('button', { name: 'Collapse navigation' }))

    expect(drawer()).toHaveAttribute('data-pinned', 'false')
    expect(screen.getByRole('link', { name: 'Dashboard' })).toBeInTheDocument()
    unmount()
    renderWithProviders(<AppLayout />)
    expect(screen.getByRole('button', { name: 'Pin navigation open' })).toHaveAttribute('aria-expanded', 'false')
  })
})

describe('AppLayout on a phone', () => {
  beforeEach(() => setScreen(false))
  afterEach(() => vi.unstubAllGlobals())

  it('slides the navigation out from the menu button', async () => {
    renderWithProviders(<AppLayout />)
    expect(screen.queryByRole('link', { name: 'Dashboard' })).not.toBeInTheDocument()

    await userEvent.click(screen.getByRole('button', { name: 'Open navigation' }))

    expect(await screen.findByRole('link', { name: 'Dashboard' })).toBeInTheDocument()
  })
})
