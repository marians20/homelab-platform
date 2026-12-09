import { request } from './http'

export type SensorStatus = 'Ok' | 'Unavailable' | 'Unknown'

/** A catalog sensor and its current value, as GET /api/v1/sensors returns it. */
export interface Sensor {
  id: string
  entityId: string
  name: string
  area: string | null
  enabled: boolean
  missing: boolean
  firstSeenAt: string
  lastSeenAt: string
  value: number | null
  unit: string | null
  status: SensorStatus | null
  lastChanged: string | null
  /** The sensor reported an implausible value (e.g. a 0 °C glitch); value is its last good one. */
  estimated: boolean
}

/** A new reading of one sensor, pushed by the Api's sensors hub. */
export interface SensorReadingUpdate {
  id: string
  value: number | null
  unit: string | null
  status: SensorStatus
  lastChanged: string
  estimated: boolean
}

export interface DiscoveryResult {
  added: number
  updated: number
  missing: number
  total: number
}

/** One historical value of a sensor; value is null while the sensor was unavailable. */
export interface SensorHistoryPoint {
  timestamp: string
  value: number | null
}

export const sensorsQueryKey = ['sensors'] as const

/** Kept apart from sensorsQueryKey, so reloading the list does not reload every chart. */
export const sensorHistoryQueryKey = (id: string, hours: number) => ['sensor-history', id, hours] as const

/** Matches every loaded history of one sensor, whatever its period. */
export const sensorHistoriesQueryKey = (id: string) => ['sensor-history', id] as const

export const getSensors = () => request<Sensor[]>('/api/v1/sensors')

export const getSensorHistory = (id: string, hours: number) =>
  request<SensorHistoryPoint[]>(`/api/v1/sensors/${encodeURIComponent(id)}/history?hours=${hours}`)

export const discoverSensors = () => request<DiscoveryResult>('/api/v1/sensors/discover', { method: 'POST' })

/** Applies a pushed reading to the sensor list. Readings of unknown sensors are ignored. */
export function applyReading(sensors: Sensor[] | undefined, update: SensorReadingUpdate): Sensor[] | undefined {
  return sensors?.map(sensor =>
    sensor.id === update.id
      ? {
          ...sensor,
          value: update.value,
          unit: update.unit,
          status: update.status,
          lastChanged: update.lastChanged,
          estimated: update.estimated,
        }
      : sensor,
  )
}

/**
 * Appends a pushed reading to a sensor's history when it is a new value, and drops the points that left the
 * window of `hours` before `now`. An estimated reading is not a new value, so it is left out.
 */
export function appendReading(
  points: SensorHistoryPoint[] | undefined,
  update: SensorReadingUpdate,
  hours: number,
  now: number = Date.now(),
): SensorHistoryPoint[] | undefined {
  if (!points || update.estimated) return points
  const last = points.at(-1)
  if (last && Date.parse(last.timestamp) >= Date.parse(update.lastChanged)) return points

  const since = now - hours * 3_600_000
  const value = update.status === 'Ok' ? update.value : null
  return [...points.filter(p => Date.parse(p.timestamp) >= since), { timestamp: update.lastChanged, value }]
}
