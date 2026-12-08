import type { Device, DeviceEntity } from '../../api/devices'

const entity = (entityId: string, deviceClass: string | null = null, state: string | null = 'on'): DeviceEntity => ({
  entityId,
  name: entityId.split('.')[1].replaceAll('_', ' '),
  domain: entityId.split('.')[0],
  deviceClass,
  unit: null,
  state,
})

export const device = (
  name: string,
  entities: DeviceEntity[],
  extra: Partial<Device> = {},
): Device => ({ id: name, name, manufacturer: null, model: null, area: null, entities, ...extra })

/** Shaped like real Home Assistant devices. */
export const devices = {
  tv: device('Family Room TV', [entity('light.ambilight'), entity('media_player.tv', 'tv'), entity('switch.tv_power')], {
    manufacturer: 'Philips',
    model: '55OLED718/12',
    area: 'Living Room',
  }),
  amp: device('WiiM Amp-FAC8', [], { manufacturer: 'Linkplay Technology', model: 'WiiM AMP' }),
  fridge: device('Refrigerator', [entity('sensor.fridge_temperature', 'temperature'), entity('switch.ice_maker')], {
    manufacturer: 'Samsung Electronics',
    area: 'Kitchen',
  }),
  phone: device('SM-S928B', [entity('device_tracker.phone'), entity('sensor.battery', 'battery')], { manufacturer: 'samsung' }),
  xbox: device('Manunu5469', [entity('binary_sensor.online')], { manufacturer: 'Microsoft', model: 'Xbox Network' }),
  printer: device('Xerox B215 Multifunction Printer', [entity('sensor.toner')], { manufacturer: 'Xerox', area: 'Office' }),
  ledMatrix: device('Led Matrix', [entity('light.matrix')], { manufacturer: 'Espressif', area: 'Office' }),
  plug: device('Printer Plug', [entity('switch.plug'), entity('sensor.power', 'power')], {
    manufacturer: 'Nous',
    model: 'Smart plug (with power monitoring)',
    area: 'Office',
  }),
  boiler: device('Centrala', [entity('switch.centrala', null, 'off')], { manufacturer: 'Tuya', model: '1 gang switch', area: 'Kitchen' }),
  thermometer: device('Kitchen Thermometer', [entity('sensor.kitchen_temperature', 'temperature', '15')], {
    manufacturer: 'SONOFF',
    area: 'Kitchen',
  }),
  bridge: device('Zigbee2MQTT Bridge', [entity('switch.permit_join'), entity('sensor.version')], { manufacturer: 'Zigbee2MQTT' }),
  weather: device('Home', [entity('weather.forecast_home')], { manufacturer: 'Met.no' }),
  addOn: device('Terminal & SSH', [entity('update.terminal_update', 'firmware')], { manufacturer: 'Official apps' }),
  core: device('Home Assistant Core', [entity('update.core')], { manufacturer: 'Home Assistant' }),
  unknown: device('Mystery box', [entity('sensor.something')]),
}
