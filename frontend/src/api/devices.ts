import { request } from './http'

/** One entity (sensor, switch, light…) of a device. */
export interface DeviceEntity {
  entityId: string
  name: string
  domain: string
  deviceClass: string | null
  unit: string | null
  state: string | null
}

/** A Home Assistant device, as GET /api/v1/devices returns it. */
export interface Device {
  id: string
  name: string
  manufacturer: string | null
  model: string | null
  area: string | null
  entities: DeviceEntity[]
}

export const devicesQueryKey = ['devices'] as const

export const getDevices = () => request<Device[]>('/api/v1/devices')
