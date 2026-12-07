import { describe, expect, it } from 'vitest'
import { applyReading, type Sensor } from './sensors'

const sensor = (id: string, value: number): Sensor => ({
  id,
  entityId: `sensor.${id}`,
  name: id,
  area: 'Kitchen',
  enabled: true,
  missing: false,
  firstSeenAt: '2026-12-01T08:00:00Z',
  lastSeenAt: '2026-12-01T08:00:00Z',
  value,
  unit: '°C',
  status: 'Ok',
  lastChanged: '2026-12-01T08:00:00Z',
})

describe('applyReading', () => {
  it('updates only the sensor the reading is for', () => {
    const list = [sensor('a', 20), sensor('b', 21)]

    const updated = applyReading(list, {
      id: 'b',
      value: 22.5,
      unit: '°C',
      status: 'Ok',
      lastChanged: '2026-12-08T09:00:00Z',
    })

    expect(updated?.[0]).toBe(list[0])
    expect(updated?.[1]).toMatchObject({ value: 22.5, lastChanged: '2026-12-08T09:00:00Z', name: 'b' })
  })

  it('ignores a reading when the list is not loaded yet', () => {
    expect(applyReading(undefined, { id: 'a', value: 1, unit: null, status: 'Ok', lastChanged: '' })).toBeUndefined()
  })
})
