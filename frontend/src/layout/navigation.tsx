import DashboardIcon from '@mui/icons-material/DashboardOutlined'
import DevicesIcon from '@mui/icons-material/DevicesOutlined'
import ScheduleIcon from '@mui/icons-material/EventNoteOutlined'
import HeatingIcon from '@mui/icons-material/LocalFireDepartmentOutlined'
import ManageAccountsIcon from '@mui/icons-material/ManageAccountsOutlined'
import PowerSettingsNewIcon from '@mui/icons-material/PowerSettingsNew'
import type { ReactNode } from 'react'
import type { Role } from '../api/auth'

export interface NavigationItem {
  label: string
  path: string
  icon: ReactNode
  /** The roles that may open the page. */
  roles: Role[]
}

const everyone: Role[] = ['Admin', 'User', 'Guest']
const operators: Role[] = ['Admin', 'User']

/** The pages in the left drawer, in order. Add a page here and a route in App.tsx. */
export const navigation: NavigationItem[] = [
  { label: 'Dashboard', path: '/', icon: <DashboardIcon />, roles: everyone },
  { label: 'Heating', path: '/heating', icon: <HeatingIcon />, roles: everyone },
  { label: 'Schedule', path: '/schedule', icon: <ScheduleIcon />, roles: operators },
  { label: 'Devices', path: '/devices', icon: <DevicesIcon />, roles: operators },
  { label: 'Actuators', path: '/actuators', icon: <PowerSettingsNewIcon />, roles: operators },
  { label: 'Users', path: '/users', icon: <ManageAccountsIcon />, roles: ['Admin'] },
]

/** Whether a role may open the page at a path of the navigation (never one that is not in it). */
export function mayOpen(path: string, role: Role | null): boolean {
  const item = navigation.find(i => i.path === path)
  return item !== undefined && role !== null && item.roles.includes(role)
}
