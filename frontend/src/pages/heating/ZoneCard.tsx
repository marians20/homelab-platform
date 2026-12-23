import BoltIcon from '@mui/icons-material/Bolt'
import LocalFireDepartmentIcon from '@mui/icons-material/LocalFireDepartment'
import PanToolIcon from '@mui/icons-material/PanToolOutlined'
import Box from '@mui/material/Box'
import Button from '@mui/material/Button'
import Card from '@mui/material/Card'
import CardActions from '@mui/material/CardActions'
import CardContent from '@mui/material/CardContent'
import Chip from '@mui/material/Chip'
import Menu from '@mui/material/Menu'
import MenuItem from '@mui/material/MenuItem'
import Stack from '@mui/material/Stack'
import Typography from '@mui/material/Typography'
import { useState } from 'react'
import { targetSourceLabels, type Zone, type ZoneStatus, type ZoneTarget } from '../../api/heating'
import { celsius, clock } from './format'

interface ZoneCardProps {
  zone: Zone
  /** What the controller last saw; undefined until it has looked at the zone. */
  status: ZoneStatus | undefined
  /** The target right now. */
  target: ZoneTarget['target'] | undefined
  /** Whether a change of this zone is on its way to the Api. */
  busy: boolean
  /** Whether the account may only look: no hold, boost or cancel. */
  readOnly: boolean
  onHold: (zone: Zone) => void
  onBoost: (zone: Zone, minutes: number) => void
  onCancel: (zone: Zone) => void
  now: number
}

const boostOptions = [
  { minutes: 30, label: '30 minutes' },
  { minutes: 60, label: '1 hour' },
  { minutes: 120, label: '2 hours' },
]

/** A heating zone: its temperature, its target and why, whether it calls for heat and its valves are open, and hold / boost. */
export function ZoneCard({ zone, status, target, busy, readOnly, onHold, onBoost, onCancel, now }: ZoneCardProps) {
  const [boostAnchor, setBoostAnchor] = useState<HTMLElement | null>(null)
  const calling = status !== undefined && (status.leadDemand || status.guardDemand)
  // While heating is off only the frost floor counts: no schedule, and a hold or boost would not apply.
  const off = target?.source === 'Off'
  const overrideText = !zone.override
    ? null
    : zone.override.kind === 'Hold'
      ? `Held at ${celsius(zone.override.temperature)} until ${clock(zone.override.until, now)}`
      : `Boosted until ${clock(zone.override.until, now)}`

  return (
    <Card component="article" aria-label={zone.name} sx={{ height: '100%', display: 'flex', flexDirection: 'column' }}>
      <CardContent sx={{ flexGrow: 1 }}>
        <Stack direction="row" spacing={1} sx={{ alignItems: 'center' }}>
          <Typography variant="subtitle1" component="h3" noWrap sx={{ flexGrow: 1 }}>
            {zone.name}
          </Typography>
          {calling && (
            <Chip
              size="small"
              color="warning"
              icon={<LocalFireDepartmentIcon />}
              label={status.guardDemand && !status.leadDemand ? 'Below minimum' : 'Calling for heat'}
            />
          )}
        </Stack>

        <Box sx={{ display: 'flex', alignItems: 'baseline', gap: 1, mt: 1 }}>
          <Typography variant="h3" component="p" sx={{ fontWeight: 500 }} aria-label="Temperature">
            {celsius(status?.temperature)}
          </Typography>
        </Box>

        {target && (
          <Typography variant="body1" sx={{ mt: 1 }} aria-label="Target">
            {off ? 'Kept above' : 'Target'} <strong>{celsius(target.temperature)}</strong>
            {target.until && <> until {clock(target.until, now)}</>}
          </Typography>
        )}

        <Stack direction="row" spacing={1} useFlexGap sx={{ mt: 1.5, flexWrap: 'wrap' }}>
          {target && <Chip size="small" variant="outlined" label={targetSourceLabels[target.source]} />}
          {target?.level && <Chip size="small" variant="outlined" label={target.level} />}
          {target?.lead && !off && <Chip size="small" color="primary" label="Leads" />}
          <Chip size="small" variant="outlined" label={`Min ${celsius(zone.minimumTemperature)}`} />
          {status?.valvesOpen != null && (
            <Chip
              size="small"
              variant="outlined"
              color={status.valvesOpen ? 'warning' : 'default'}
              label={`${zone.valveIds.length > 1 ? 'Valves' : 'Valve'} ${status.valvesOpen ? 'open' : 'closed'}`}
            />
          )}
        </Stack>

        {status === undefined && (
          <Typography variant="caption" color="text.secondary" component="p" sx={{ mt: 1.5 }}>
            The controller has not looked at this zone yet.
          </Typography>
        )}
        {status !== undefined && status.temperature === null && (
          <Typography variant="caption" color="error" component="p" sx={{ mt: 1.5 }}>
            No usable reading: the zone does not ask for heat.
          </Typography>
        )}
        {zone.sensorIds.length === 0 && (
          <Typography variant="caption" color="error" component="p" sx={{ mt: 1.5 }}>
            No sensors in this zone.
          </Typography>
        )}
      </CardContent>

      <CardActions sx={{ px: 2, pb: 2, flexWrap: 'wrap', gap: 1 }}>
        {readOnly ? (
          !off && overrideText && <Typography variant="body2">{overrideText}</Typography>
        ) : off ? (
          <Typography variant="body2" color="text.secondary">
            Turn heating on to hold or boost.
          </Typography>
        ) : zone.override ? (
          <>
            <Typography variant="body2" sx={{ flexGrow: 1 }}>
              {overrideText}
            </Typography>
            <Button size="small" disabled={busy} onClick={() => onCancel(zone)}>
              Cancel {zone.override.kind.toLowerCase()}
            </Button>
          </>
        ) : (
          <>
            <Button size="small" startIcon={<PanToolIcon />} disabled={busy} onClick={() => onHold(zone)}>
              Hold
            </Button>
            <Button size="small" startIcon={<BoltIcon />} disabled={busy} onClick={e => setBoostAnchor(e.currentTarget)}>
              Boost
            </Button>
            <Menu anchorEl={boostAnchor} open={boostAnchor !== null} onClose={() => setBoostAnchor(null)}>
              {boostOptions.map(option => (
                <MenuItem
                  key={option.minutes}
                  onClick={() => {
                    setBoostAnchor(null)
                    onBoost(zone, option.minutes)
                  }}
                >
                  Boost for {option.label}
                </MenuItem>
              ))}
            </Menu>
          </>
        )}
      </CardActions>
    </Card>
  )
}
