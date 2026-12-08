import Chip from '@mui/material/Chip'
import List from '@mui/material/List'
import ListItem from '@mui/material/ListItem'
import ListItemText from '@mui/material/ListItemText'
import Typography from '@mui/material/Typography'
import type { Device } from '../../api/devices'
import { SidePanel } from '../../components/SidePanel'

interface DeviceDetailsPanelProps {
  device: Device | null
  onClose: () => void
}

/** A device's entities and their current states, in the side panel. */
export function DeviceDetailsPanel({ device, onClose }: DeviceDetailsPanelProps) {
  return (
    <SidePanel
      open={device !== null}
      onClose={onClose}
      title={device?.name ?? ''}
      subtitle={device ? [device.manufacturer, device.model, device.area].filter(Boolean).join(' · ') : undefined}
    >
      {device && device.entities.length === 0 && (
        <Typography variant="body2" color="text.secondary">
          This device has no enabled entities.
        </Typography>
      )}
      <List dense disablePadding>
        {device?.entities.map(entity => (
          <ListItem
            key={entity.entityId}
            disableGutters
            secondaryAction={<Chip size="small" variant="outlined" label={formatState(entity.state, entity.unit)} />}
          >
            <ListItemText
              primary={entity.name}
              secondary={entity.entityId}
              slotProps={{ primary: { noWrap: true }, secondary: { noWrap: true } }}
              sx={{ pr: 12 }}
            />
          </ListItem>
        ))}
      </List>
    </SidePanel>
  )
}

function formatState(state: string | null, unit: string | null): string {
  if (state === null) return '—'
  return unit ? `${state} ${unit}` : state
}
