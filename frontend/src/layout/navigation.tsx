import DashboardIcon from '@mui/icons-material/DashboardOutlined'
import DevicesIcon from '@mui/icons-material/DevicesOutlined'
import ScheduleIcon from '@mui/icons-material/EventNoteOutlined'
import HeatingIcon from '@mui/icons-material/LocalFireDepartmentOutlined'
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
  { label: 'Heating', path: '/heating', icon: <HeatingIcon /> },
  { label: 'Schedule', path: '/schedule', icon: <ScheduleIcon /> },
  { label: 'Devices', path: '/devices', icon: <DevicesIcon /> },
  { label: 'Actuators', path: '/actuators', icon: <PowerSettingsNewIcon /> },
]
