import { screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { describe, expect, it, vi } from 'vitest'
import { renderWithProviders, signedInAs } from '../test/render'
import { SettingsPanel } from './SettingsPanel'

describe('SettingsPanel', () => {
  it('starts on Auto and switches the theme to dark', async () => {
    renderWithProviders(<SettingsPanel open onClose={() => {}} />)
    expect(screen.getByRole('button', { name: 'Auto' })).toHaveAttribute('aria-pressed', 'true')

    await userEvent.click(screen.getByRole('button', { name: 'Dark' }))

    expect(screen.getByRole('button', { name: 'Dark' })).toHaveAttribute('aria-pressed', 'true')
    expect(document.documentElement).toHaveClass('dark')
  })

  it('closes from the title bar', async () => {
    const onClose = vi.fn()
    renderWithProviders(<SettingsPanel open onClose={onClose} />)

    await userEvent.click(screen.getAllByRole('button', { name: 'Close' })[0])

    expect(onClose).toHaveBeenCalledOnce()
  })

  it('lets an administrator export and import the configuration', () => {
    renderWithProviders(<SettingsPanel open onClose={() => {}} />)

    expect(screen.getByRole('button', { name: 'Export' })).toBeInTheDocument()
    expect(screen.getByRole('button', { name: 'Import' })).toBeInTheDocument()
  })

  it('lets a user export, but not import', () => {
    renderWithProviders(<SettingsPanel open onClose={() => {}} />, { me: signedInAs('User') })

    expect(screen.getByRole('button', { name: 'Export' })).toBeInTheDocument()
    expect(screen.queryByRole('button', { name: 'Import' })).not.toBeInTheDocument()
  })

  it('offers a guest neither', () => {
    renderWithProviders(<SettingsPanel open onClose={() => {}} />, { me: signedInAs('Guest') })

    expect(screen.queryByRole('button', { name: 'Export' })).not.toBeInTheDocument()
    expect(screen.queryByRole('button', { name: 'Import' })).not.toBeInTheDocument()
  })
})
