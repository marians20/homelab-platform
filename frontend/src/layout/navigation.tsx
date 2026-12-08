import DashboardIcon from '@mui/icons-material/DashboardOutlined'
import DevicesIcon from '@mui/icons-material/DevicesOutlined'
import PowerSettingsNewIcon from '@mui/icons-material/PowerSettingsNew'
import type { ReactNode } from 'react'

export interface NavigationItem {
  label: string
  path: string
  icon: ReactNode
}

/** The pages in the left drawer, in order. Add a page here and a route in App.tsx. */
export const navigation: NavigationItem[] = [
  { label: 'Dashboard', path: '/', icon: <DashboardIcon /> },
  { label: 'Devices', path: '/devices', icon: <DevicesIcon /> },
  { label: 'Actuators', path: '/actuators', icon: <PowerSettingsNewIcon /> },
]
