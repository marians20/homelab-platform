import LocalFireDepartmentIcon from '@mui/icons-material/LocalFireDepartment'
import LocalFireDepartmentOutlinedIcon from '@mui/icons-material/LocalFireDepartmentOutlined'
import Chip from '@mui/material/Chip'
import { keyframes } from '@mui/material/styles'
import Tooltip from '@mui/material/Tooltip'
import { useQuery } from '@tanstack/react-query'
import { Link } from 'react-router'
import { heatingStatusQuery } from '../api/heating'

const pulse = keyframes`
  0%, 100% { opacity: 1; }
  50% { opacity: 0.55; }
`

/**
 * The heating at a glance, in the top bar: Heating (the boiler is on), Idle (heating is on, the boiler off) or Off
 * (heating is turned off). The tooltip says why; a click opens the Heating page.
 */
export function HeatingIndicator() {
  const status = useQuery(heatingStatusQuery)

  if (status.isPending) return null

  const state = status.isError
    ? { label: 'Unknown', title: `Heating status unknown: ${status.error.message}`, color: 'default' as const, on: false }
    : status.data.boilerOn
      ? { label: 'Heating', title: status.data.reason, color: 'warning' as const, on: true }
      : status.data.enabled
        ? { label: 'Idle', title: status.data.reason, color: 'default' as const, on: false }
        : { label: 'Off', title: 'Heating is off.', color: 'default' as const, on: false }

  return (
    <Tooltip title={state.title}>
      <Chip
        component={Link}
        to="/heating"
        clickable
        aria-label={`Heating: ${state.label}`}
        color={state.color}
        variant={state.on ? 'filled' : 'outlined'}
        icon={
          state.on ? (
            <LocalFireDepartmentIcon sx={{ animation: `${pulse} 2s ease-in-out infinite` }} />
          ) : (
            <LocalFireDepartmentOutlinedIcon />
          )
        }
        label={state.label}
        sx={{
          mr: 1,
          opacity: status.data?.enabled === false && !state.on ? 0.6 : 1,
          // A round icon only on phones.
          width: { xs: 32, sm: 'auto' },
          '& .MuiChip-label': { display: { xs: 'none', sm: 'block' } },
          '& .MuiChip-icon': { mx: { xs: 0 } },
        }}
      />
    </Tooltip>
  )
}
