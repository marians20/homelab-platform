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
}

/** A new reading of one sensor, pushed by the Api's sensors hub. */
export interface SensorReadingUpdate {
  id: string
  value: number | null
  unit: string | null
  status: SensorStatus
  lastChanged: string
}

export interface DiscoveryResult {
  added: number
  updated: number
  missing: number
  total: number
}

export const sensorsQueryKey = ['sensors'] as const

export const getSensors = () => request<Sensor[]>('/api/v1/sensors')

export const discoverSensors = () => request<DiscoveryResult>('/api/v1/sensors/discover', { method: 'POST' })

/** Applies a pushed reading to the sensor list. Readings of unknown sensors are ignored. */
export function applyReading(sensors: Sensor[] | undefined, update: SensorReadingUpdate): Sensor[] | undefined {
  return sensors?.map(sensor =>
    sensor.id === update.id
      ? { ...sensor, value: update.value, unit: update.unit, status: update.status, lastChanged: update.lastChanged }
      : sensor,
  )
}
