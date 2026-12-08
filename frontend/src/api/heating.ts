import { request } from './http'

export type HeatingLevel = 'Frost' | 'Night' | 'Eco' | 'Comfort'

/** What decided a zone's target, highest priority first. */
export type TargetSource = 'Off' | 'Hold' | 'Boost' | 'Holiday' | 'Program' | 'Default'

export interface HeatingSettings {
  enabled: boolean
  boilerActuatorId: string | null
  timeZone: string
  frostFloor: number
  turnOnBelow: number
  turnOffAbove: number
  minimumOnMinutes: number
  minimumOffMinutes: number
  guardMargin: number
  leadCeiling: number
  maximumRunMinutes: number
  staleAfterMinutes: number
}

/** A zone as the controller last saw it. */
export interface ZoneStatus {
  zoneId: number
  name: string
  /** null when no sensor gave a usable reading. */
  temperature: number | null
  minimumTemperature: number
  targetTemperature: number
  source: TargetSource
  level: HeatingLevel | null
  lead: boolean
  leadDemand: boolean
  guardDemand: boolean
  evaluatedAt: string
}

/** What the controller last decided about the boiler, as GET /api/v1/heating/status returns it. */
export interface HeatingStatus {
  enabled: boolean
  boilerOn: boolean
  reason: string
  lastSwitchedAt: string | null
  /** null until the controller first runs. */
  evaluatedAt: string | null
  zones: ZoneStatus[]
}

export interface ZoneOverride {
  kind: 'Hold' | 'Boost'
  /** The held temperature; null for a boost. */
  temperature: number | null
  until: string
}

export interface SwitchPoint {
  days: string[]
  time: string
  level: HeatingLevel
  lead: boolean
}

export interface Zone {
  id: number
  name: string
  minimumTemperature: number
  sensorIds: string[]
  levelTemperatures: Partial<Record<HeatingLevel, number>>
  program: SwitchPoint[]
  /** The hold or boost that is running, if any. */
  override: ZoneOverride | null
}

/** A zone's target right now, worked out live. */
export interface ZoneTarget {
  zoneId: number
  name: string
  minimumTemperature: number
  target: {
    temperature: number
    level: HeatingLevel | null
    source: TargetSource
    lead: boolean
    /** When the target next changes, if known. */
    until: string | null
  }
}

/** Every heating query starts with this key, so one invalidation refreshes them all. */
export const heatingQueryKey = ['heating'] as const
export const heatingStatusQueryKey = [...heatingQueryKey, 'status'] as const
export const heatingSettingsQueryKey = [...heatingQueryKey, 'settings'] as const
export const heatingZonesQueryKey = [...heatingQueryKey, 'zones'] as const
export const heatingTargetsQueryKey = [...heatingQueryKey, 'targets'] as const

export const getHeatingStatus = () => request<HeatingStatus>('/api/v1/heating/status')

export const getHeatingSettings = () => request<HeatingSettings>('/api/v1/heating/settings')

export const getHeatingZones = () => request<Zone[]>('/api/v1/heating/zones')

export const getHeatingTargets = () => request<ZoneTarget[]>('/api/v1/heating/targets')

const send = <T>(method: 'PUT' | 'DELETE', path: string, body?: unknown) =>
  request<T>(path, {
    method,
    headers: body === undefined ? undefined : { 'Content-Type': 'application/json' },
    body: body === undefined ? undefined : JSON.stringify(body),
  })

export const updateHeatingSettings = (settings: HeatingSettings) =>
  send<HeatingSettings>('PUT', '/api/v1/heating/settings', settings)

export const holdZone = (id: number, temperature: number, until: string) =>
  send<Zone>('PUT', `/api/v1/heating/zones/${id}/hold`, { temperature, until })

export const boostZone = (id: number, minutes: number) => send<Zone>('PUT', `/api/v1/heating/zones/${id}/boost`, { minutes })

export const clearZoneOverride = (id: number) => send<Zone>('DELETE', `/api/v1/heating/zones/${id}/override`)

export const targetSourceLabels: Record<TargetSource, string> = {
  Off: 'Heating off',
  Hold: 'Hold',
  Boost: 'Boost',
  Holiday: 'Holiday',
  Program: 'Program',
  Default: 'No program',
}
