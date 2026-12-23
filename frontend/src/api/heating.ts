import { queryOptions } from '@tanstack/react-query'
import { request } from './http'

export type HeatingLevel = 'Frost' | 'Night' | 'Eco' | 'Comfort'

/** The levels, warmest first. */
export const heatingLevels: HeatingLevel[] = ['Comfort', 'Eco', 'Night', 'Frost']

export type Weekday = 'Monday' | 'Tuesday' | 'Wednesday' | 'Thursday' | 'Friday' | 'Saturday' | 'Sunday'

/** The days of the week, Monday first. */
export const weekdays: Weekday[] = ['Monday', 'Tuesday', 'Wednesday', 'Thursday', 'Friday', 'Saturday', 'Sunday']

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
  /** Whether the controller had the zone's valves open; null when it has none, or heating is off. */
  valvesOpen: boolean | null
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

/** One entry of a weekly program: on these days, at this local time, the zone switches to a level. */
export interface SwitchPoint {
  days: Weekday[]
  /** "06:30" or "06:30:00". */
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
  /** The actuators that open the zone's circuit while it asks for heat; zones may share them. */
  valveIds: string[]
}

/** What a zone is, as sent to create or change it. */
export interface ZoneDefinition {
  name: string
  minimumTemperature: number
  sensorIds: string[]
  levelTemperatures: Partial<Record<HeatingLevel, number>>
  valveIds: string[]
}

/** A holiday or away period: replaces the weekly programs while it lasts. */
export interface HolidayDefinition {
  name: string
  start: string
  end: string
  level: HeatingLevel
  priority: number
  /** The zone it applies to; null for every zone. */
  zoneId: number | null
}

export interface Holiday extends HolidayDefinition {
  id: number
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
export const heatingLevelsQueryKey = [...heatingQueryKey, 'levels'] as const
export const heatingHolidaysQueryKey = [...heatingQueryKey, 'holidays'] as const

export const getHeatingStatus = () => request<HeatingStatus>('/api/v1/heating/status')

/**
 * The status query, shared by the top bar's indicator and the Heating page. The controller runs every minute, so it
 * is polled every 30 s, in the background: the top bar's activity line ignores it.
 */
export const heatingStatusQuery = queryOptions({
  queryKey: heatingStatusQueryKey,
  queryFn: getHeatingStatus,
  refetchInterval: 30_000,
  meta: { background: true },
})

export const getHeatingSettings = () => request<HeatingSettings>('/api/v1/heating/settings')

export const getHeatingZones = () => request<Zone[]>('/api/v1/heating/zones')

export const getHeatingTargets = () => request<ZoneTarget[]>('/api/v1/heating/targets')

export const getHeatingLevels = () => request<Record<HeatingLevel, number>>('/api/v1/heating/levels')

export const getHeatingHolidays = () => request<Holiday[]>('/api/v1/heating/holidays')

const send = <T>(method: 'POST' | 'PUT' | 'DELETE', path: string, body?: unknown) =>
  request<T>(path, {
    method,
    headers: body === undefined ? undefined : { 'Content-Type': 'application/json' },
    body: body === undefined ? undefined : JSON.stringify(body),
  })

export const updateHeatingSettings = (settings: HeatingSettings) =>
  send<HeatingSettings>('PUT', '/api/v1/heating/settings', settings)

/** Turns the heating on or off; the other settings stay as they are. */
export const setHeatingEnabled = (enabled: boolean) => send<HeatingSettings>('PUT', '/api/v1/heating/enabled', { enabled })

export const holdZone = (id: number, temperature: number, until: string) =>
  send<Zone>('PUT', `/api/v1/heating/zones/${id}/hold`, { temperature, until })

export const boostZone = (id: number, minutes: number) => send<Zone>('PUT', `/api/v1/heating/zones/${id}/boost`, { minutes })

export const clearZoneOverride = (id: number) => send<Zone>('DELETE', `/api/v1/heating/zones/${id}/override`)

export const setHeatingLevels = (levels: Partial<Record<HeatingLevel, number>>) =>
  send<Record<HeatingLevel, number>>('PUT', '/api/v1/heating/levels', levels)

export const createZone = (zone: ZoneDefinition) => send<Zone>('POST', '/api/v1/heating/zones', zone)

export const updateZone = (id: number, zone: ZoneDefinition) => send<Zone>('PUT', `/api/v1/heating/zones/${id}`, zone)

export const deleteZone = (id: number) => send<void>('DELETE', `/api/v1/heating/zones/${id}`)

export const setZoneProgram = (id: number, program: SwitchPoint[]) =>
  send<Zone>('PUT', `/api/v1/heating/zones/${id}/program`, program)

export const createHoliday = (holiday: HolidayDefinition) => send<Holiday>('POST', '/api/v1/heating/holidays', holiday)

export const updateHoliday = (id: number, holiday: HolidayDefinition) =>
  send<Holiday>('PUT', `/api/v1/heating/holidays/${id}`, holiday)

export const deleteHoliday = (id: number) => send<void>('DELETE', `/api/v1/heating/holidays/${id}`)

export const targetSourceLabels: Record<TargetSource, string> = {
  Off: 'Heating off',
  Hold: 'Hold',
  Boost: 'Boost',
  Holiday: 'Holiday',
  Program: 'Program',
  Default: 'No program',
}
