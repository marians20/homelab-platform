import { describe, expect, it } from 'vitest'
import { deviceKind } from './deviceKinds'
import { devices } from './testDevices'

describe('deviceKind', () => {
  it.each([
    ['tv', 'TV'],
    ['amp', 'Speaker'],
    ['fridge', 'Appliance'],
    ['phone', 'Phone'],
    ['xbox', 'Game console'],
    ['printer', 'Printer'],
    ['ledMatrix', 'Light'],
    ['plug', 'Plug'],
    ['boiler', 'Switch'],
    ['thermometer', 'Thermometer'],
    ['bridge', 'Hub'],
    ['weather', 'Weather'],
    ['addOn', 'System'],
    ['core', 'System'],
    ['unknown', 'Device'],
  ] as const)('%s is a %s', (name, label) => {
    expect(deviceKind(devices[name]).label).toBe(label)
  })

  it('marks only Home Assistant pieces as system', () => {
    expect(deviceKind(devices.addOn).system).toBe(true)
    expect(deviceKind(devices.thermometer).system).toBeFalsy()
  })
})
