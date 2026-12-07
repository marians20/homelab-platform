import Chip from '@mui/material/Chip'
import Tooltip from '@mui/material/Tooltip'
import type { LiveStatus } from '../../api/useLiveSensorReadings'

const look = {
  live: { label: 'Live', color: 'success', hint: 'New readings appear as the Worker takes them.' },
  connecting: { label: 'Connecting', color: 'default', hint: 'Connecting to live updates…' },
  offline: { label: 'Offline', color: 'warning', hint: 'Live updates are off. Values refresh when you reload.' },
} as const

/** Whether readings are arriving live. */
export function LiveIndicator({ status }: { status: LiveStatus }) {
  const { label, color, hint } = look[status]
  return (
    <Tooltip title={hint}>
      <Chip size="small" variant="outlined" color={color} label={`● ${label}`} />
    </Tooltip>
  )
}
