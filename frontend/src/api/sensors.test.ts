import { describe, expect, it } from 'vitest'
import { appendReading, applyReading, type Sensor, type SensorHistoryPoint } from './sensors'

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
  estimated: false,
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
      estimated: true,
    })

    expect(updated?.[0]).toBe(list[0])
    expect(updated?.[1]).toMatchObject({ value: 22.5, lastChanged: '2026-12-08T09:00:00Z', name: 'b', estimated: true })
  })

  it('ignores a reading when the list is not loaded yet', () => {
    expect(applyReading(undefined, { id: 'a', value: 1, unit: null, status: 'Ok', lastChanged: '', estimated: false })).toBeUndefined()
  })
})

describe('appendReading', () => {
  const now = Date.parse('2026-12-08T10:00:00Z')
  const history: SensorHistoryPoint[] = [
    { timestamp: '2026-12-07T09:00:00Z', value: 18 },
    { timestamp: '2026-12-08T09:00:00Z', value: 20 },
  ]
  const reading = (lastChanged: string, value: number | null, status: 'Ok' | 'Unavailable' = 'Ok', estimated = false) =>
    ({ id: 'a', value, unit: '°C', status, lastChanged, estimated }) as const

  it('adds a new value and drops the points older than the period', () => {
    const updated = appendReading(history, reading('2026-12-08T09:30:00Z', 21), 24, now)

    expect(updated).toEqual([
      { timestamp: '2026-12-08T09:00:00Z', value: 20 },
      { timestamp: '2026-12-08T09:30:00Z', value: 21 },
    ])
  })

  it('ignores a reading of a value it already has', () => {
    expect(appendReading(history, reading('2026-12-08T09:00:00Z', 20), 24, now)).toBe(history)
  })

  it('leaves out an estimated reading', () => {
    expect(appendReading(history, reading('2026-12-08T09:30:00Z', 20, 'Ok', true), 24, now)).toBe(history)
  })

  it('records an unavailable sensor as no value', () => {
    expect(appendReading(history, reading('2026-12-08T09:30:00Z', 5, 'Unavailable'), 24, now)?.at(-1)?.value).toBeNull()
  })
})
