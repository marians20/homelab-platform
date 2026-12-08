import Avatar from '@mui/material/Avatar'
import Card from '@mui/material/Card'
import CardActionArea from '@mui/material/CardActionArea'
import CardContent from '@mui/material/CardContent'
import Chip from '@mui/material/Chip'
import Stack from '@mui/material/Stack'
import Typography from '@mui/material/Typography'
import type { Device } from '../../api/devices'
import { deviceKind } from './deviceKinds'

interface DeviceCardProps {
  device: Device
  onOpen: (device: Device) => void
}

/** A device: an icon for what it is, its name, maker and model, and how many entities it has. */
export function DeviceCard({ device, onOpen }: DeviceCardProps) {
  const kind = deviceKind(device)
  const madeBy = [device.manufacturer, device.model].filter(Boolean).join(' · ')

  return (
    <Card component="article" aria-label={device.name} sx={{ height: '100%' }}>
      <CardActionArea onClick={() => onOpen(device)} sx={{ height: '100%' }}>
        <CardContent>
          <Stack direction="row" spacing={2} sx={{ alignItems: 'center' }}>
            <Avatar sx={{ bgcolor: 'primary.main', color: 'primary.contrastText' }} aria-label={kind.label}>
              {kind.icon}
            </Avatar>
            <Stack sx={{ minWidth: 0, flexGrow: 1 }}>
              <Typography variant="subtitle1" noWrap>
                {device.name}
              </Typography>
              <Typography variant="body2" color="text.secondary" noWrap>
                {madeBy || 'Unknown maker'}
              </Typography>
            </Stack>
          </Stack>
          <Stack direction="row" spacing={1} sx={{ mt: 2 }}>
            <Chip size="small" label={kind.label} />
            <Chip
              size="small"
              variant="outlined"
              label={`${device.entities.length} ${device.entities.length === 1 ? 'entity' : 'entities'}`}
            />
          </Stack>
        </CardContent>
      </CardActionArea>
    </Card>
  )
}
