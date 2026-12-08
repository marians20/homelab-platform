import { request } from './http'

/** An exported configuration, as GET /api/v1/settings/export returns it. Only the parts the UI reads are typed. */
export interface SettingsFile {
  version: number
  exportedAt: string
  zones: { name: string }[]
  holidays: unknown[]
  sensors: unknown[]
  actuators: unknown[]
  [part: string]: unknown
}

/** What an import changed, and what it left out. */
export interface SettingsImportResult {
  zones: number
  holidays: number
  sensors: number
  actuators: number
  warnings: string[]
}

export const exportSettings = () => request<SettingsFile>('/api/v1/settings/export')

export const importSettings = (file: SettingsFile) =>
  request<SettingsImportResult>('/api/v1/settings/import', {
    method: 'POST',
    headers: { 'Content-Type': 'application/json' },
    body: JSON.stringify(file),
  })

/** Reads a file picked by the user, refusing anything that is not an exported configuration. */
export async function readSettingsFile(file: Blob): Promise<SettingsFile> {
  let parsed: unknown
  try {
    parsed = JSON.parse(await file.text())
  } catch {
    throw new Error('This file is not JSON.')
  }

  const candidate = parsed as Partial<SettingsFile> | null
  if (typeof candidate?.version !== 'number' || !Array.isArray(candidate.zones) || !Array.isArray(candidate.holidays)) {
    throw new Error('This file is not an exported configuration.')
  }

  return candidate as SettingsFile
}
