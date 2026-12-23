import LocalFireDepartmentIcon from '@mui/icons-material/LocalFireDepartmentOutlined'
import PlumbingIcon from '@mui/icons-material/PlumbingOutlined'
import ToggleOnIcon from '@mui/icons-material/ToggleOnOutlined'
import Avatar from '@mui/material/Avatar'
import Card from '@mui/material/Card'
import CardContent from '@mui/material/CardContent'
import Chip from '@mui/material/Chip'
import MenuItem from '@mui/material/MenuItem'
import Stack from '@mui/material/Stack'
import Switch from '@mui/material/Switch'
import TextField from '@mui/material/TextField'
import Typography from '@mui/material/Typography'
import { actuatorKinds, type Actuator, type ActuatorKind } from '../../api/actuators'

interface ActuatorCardProps {
  actuator: Actuator
  /** Whether a change of this actuator is on its way to the Api. */
  busy: boolean
  /** Whether the heating controller owns this switch, so switching it by hand would be undone. */
  controlledByHeating: boolean
  /** Whether the account may change the kind (administrators); otherwise the kind only shows. */
  canSetKind: boolean
  onSwitch: (actuator: Actuator, on: boolean) => void
  onKindChange: (actuator: Actuator, kind: ActuatorKind | null) => void
}

const stateColors = { On: 'success', Off: 'default', Unavailable: 'error', Unknown: 'warning' } as const

/** An actuator: what it drives, its state, an on/off switch and what kind it is. */
export function ActuatorCard({ actuator, busy, controlledByHeating, canSetKind, onSwitch, onKindChange }: ActuatorCardProps) {
  const boiler = actuator.kind === 'Boiler'
  const valve = actuator.kind === 'Valve'
  const canSwitch = !actuator.missing && !controlledByHeating && (actuator.state === 'On' || actuator.state === 'Off')

  return (
    <Card component="article" aria-label={actuator.name} sx={{ height: '100%', opacity: actuator.missing ? 0.6 : 1 }}>
      <CardContent>
        <Stack direction="row" spacing={2} sx={{ alignItems: 'center' }}>
          <Avatar
            aria-label={boiler ? 'Boiler' : valve ? 'Zone valve' : 'Switch'}
            sx={{ bgcolor: boiler ? 'warning.main' : valve ? 'info.main' : 'primary.main', color: 'common.white' }}
          >
            {boiler ? <LocalFireDepartmentIcon /> : valve ? <PlumbingIcon /> : <ToggleOnIcon />}
          </Avatar>
          <Stack sx={{ minWidth: 0, flexGrow: 1 }}>
            <Typography variant="subtitle1" noWrap>
              {actuator.name}
            </Typography>
            <Typography variant="body2" color="text.secondary" noWrap>
              {actuator.entityId}
            </Typography>
          </Stack>
          <Switch
            checked={actuator.state === 'On'}
            disabled={!canSwitch || busy}
            onChange={(_, on) => onSwitch(actuator, on)}
            slotProps={{ input: { 'aria-label': `Turn ${actuator.name} ${actuator.state === 'On' ? 'off' : 'on'}` } }}
          />
        </Stack>

        <Stack direction="row" spacing={1} sx={{ alignItems: 'center', mt: 2 }}>
          {actuator.missing ? (
            <Chip size="small" color="warning" label="Missing" />
          ) : (
            <Chip size="small" color={stateColors[actuator.state ?? 'Unknown']} label={actuator.state ?? 'Unknown'} />
          )}
          {controlledByHeating && <Chip size="small" variant="outlined" color="warning" label="Controlled by heating" />}
          {!canSetKind ? (
            actuator.kind && (
              <Chip
                size="small"
                variant="outlined"
                label={actuatorKinds.find(k => k.value === actuator.kind)?.label ?? actuator.kind}
                sx={{ ml: 'auto' }}
              />
            )
          ) : (
            <TextField
              select
              size="small"
              label="Kind"
              value={actuator.kind ?? ''}
              disabled={busy}
              onChange={e => onKindChange(actuator, (e.target.value || null) as ActuatorKind | null)}
              slotProps={{ inputLabel: { shrink: true }, select: { displayEmpty: true } }}
              sx={{ ml: 'auto', minWidth: 140 }}
            >
              <MenuItem value="">
                <em>Not set</em>
              </MenuItem>
              {actuatorKinds.map(kind => (
                <MenuItem key={kind.value} value={kind.value}>
                  {kind.label}
                </MenuItem>
              ))}
            </TextField>
          )}
        </Stack>
      </CardContent>
    </Card>
  )
}
