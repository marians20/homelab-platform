import DevicesOtherIcon from '@mui/icons-material/DevicesOther'
import ExtensionIcon from '@mui/icons-material/ExtensionOutlined'
import HubIcon from '@mui/icons-material/HubOutlined'
import KitchenIcon from '@mui/icons-material/KitchenOutlined'
import LightbulbIcon from '@mui/icons-material/LightbulbOutlined'
import PowerIcon from '@mui/icons-material/PowerOutlined'
import PrintIcon from '@mui/icons-material/PrintOutlined'
import SmartphoneIcon from '@mui/icons-material/SmartphoneOutlined'
import SpeakerIcon from '@mui/icons-material/SpeakerOutlined'
import SportsEsportsIcon from '@mui/icons-material/SportsEsportsOutlined'
import ThermostatIcon from '@mui/icons-material/ThermostatOutlined'
import ToggleOnIcon from '@mui/icons-material/ToggleOnOutlined'
import TvIcon from '@mui/icons-material/TvOutlined'
import WbSunnyIcon from '@mui/icons-material/WbSunnyOutlined'
import type { ReactNode } from 'react'
import type { Device } from '../../api/devices'

export interface DeviceKind {
  label: string
  icon: ReactNode
  /** Home Assistant's own pieces (add-ons, integrations, backups): hidden unless asked for. */
  system?: boolean
}

interface Rule extends DeviceKind {
  matches: (device: Device) => boolean
}

const hasDomain = (device: Device, domain: string) => device.entities.some(e => e.domain === domain)

const hasClass = (device: Device, domain: string, deviceClass: string) =>
  device.entities.some(e => e.domain === domain && e.deviceClass === deviceClass)

/** Name, manufacturer and model, for keyword rules where the entities say too little. */
const describes = (device: Device, pattern: RegExp) =>
  pattern.test(`${device.name} ${device.manufacturer ?? ''} ${device.model ?? ''}`)

/**
 * Checked in order; the first match wins. A TV with ambient lights is a TV, a fridge with thermometers a fridge, and
 * a "Printer Plug" a plug.
 */
const rules: Rule[] = [
  { label: 'TV', icon: <TvIcon />, matches: d => hasClass(d, 'media_player', 'tv') || describes(d, /\btv\b/i) },
  { label: 'Speaker', icon: <SpeakerIcon />, matches: d => hasDomain(d, 'media_player') || describes(d, /\b(amp|speaker|soundbar)\b/i) },
  { label: 'Appliance', icon: <KitchenIcon />, matches: d => describes(d, /refrigerator|fridge|freezer/i) },
  { label: 'Phone', icon: <SmartphoneIcon />, matches: d => hasDomain(d, 'device_tracker') },
  { label: 'Plug', icon: <PowerIcon />, matches: d => hasDomain(d, 'switch') && describes(d, /plug/i) },
  { label: 'Game console', icon: <SportsEsportsIcon />, matches: d => describes(d, /xbox|playstation|nintendo/i) },
  { label: 'Printer', icon: <PrintIcon />, matches: d => describes(d, /printer/i) },
  { label: 'Light', icon: <LightbulbIcon />, matches: d => hasDomain(d, 'light') },
  { label: 'Switch', icon: <ToggleOnIcon />, matches: d => hasDomain(d, 'switch') && !describes(d, /bridge/i) },
  { label: 'Thermometer', icon: <ThermostatIcon />, matches: d => hasClass(d, 'sensor', 'temperature') },
  { label: 'Hub', icon: <HubIcon />, matches: d => describes(d, /bridge|hub/i) },
  { label: 'Weather', icon: <WbSunnyIcon />, matches: d => hasDomain(d, 'weather') || d.name === 'Sun' },
  {
    label: 'System',
    icon: <ExtensionIcon />,
    system: true,
    matches: d =>
      describes(d, /home assistant|official apps|integration|esphome|let's encrypt|backup/i) ||
      (d.entities.length > 0 && d.entities.every(e => e.domain === 'update' || e.domain === 'tts')),
  },
]

const other: DeviceKind = { label: 'Device', icon: <DevicesOtherIcon /> }

/** What a device is, for its icon and label. */
export function deviceKind(device: Device): DeviceKind {
  return rules.find(rule => rule.matches(device)) ?? other
}
