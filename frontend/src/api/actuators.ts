import { request } from './http'

export type ActuatorKind = 'Boiler' | 'Valve'

export type SwitchState = 'On' | 'Off' | 'Unavailable' | 'Unknown'

/** An execution element (a switch the platform drives), as GET /api/v1/actuators returns it. */
export interface Actuator {
  id: string
  entityId: string
  name: string
  area: string | null
  kind: ActuatorKind | null
  missing: boolean
  firstSeenAt: string
  lastSeenAt: string
  /** null when Home Assistant does not know the switch. */
  state: SwitchState | null
}

export interface ActuatorDiscoveryResult {
  added: number
  updated: number
  missing: number
  total: number
}

export const actuatorKinds: { value: ActuatorKind; label: string }[] = [
  { value: 'Boiler', label: 'Boiler' },
  { value: 'Valve', label: 'Zone valve' },
]

export const actuatorsQueryKey = ['actuators'] as const

export const getActuators = () => request<Actuator[]>('/api/v1/actuators')

export const discoverActuators = () => request<ActuatorDiscoveryResult>('/api/v1/actuators/discover', { method: 'POST' })

const put = <T>(path: string, body: unknown) =>
  request<T>(path, { method: 'PUT', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify(body) })

export const setActuatorState = (id: string, on: boolean) =>
  put<Actuator>(`/api/v1/actuators/${encodeURIComponent(id)}/state`, { on })

export const setActuatorKind = (id: string, kind: ActuatorKind | null) =>
  put<Actuator>(`/api/v1/actuators/${encodeURIComponent(id)}/kind`, { kind })

/** Replaces one actuator in the list with the version the Api returned. */
export const replaceActuator = (list: Actuator[] | undefined, actuator: Actuator) =>
  list?.map(a => (a.id === actuator.id ? actuator : a))
