import LocalFireDepartmentIcon from '@mui/icons-material/LocalFireDepartment'
import Avatar from '@mui/material/Avatar'
import Card from '@mui/material/Card'
import CardContent from '@mui/material/CardContent'
import FormControlLabel from '@mui/material/FormControlLabel'
import Stack from '@mui/material/Stack'
import Switch from '@mui/material/Switch'
import Typography from '@mui/material/Typography'
import type { HeatingStatus } from '../../api/heating'
import { timeAgo } from '../../utils/timeAgo'

interface BoilerCardProps {
  status: HeatingStatus
  /** Whether heating is on: the schedule runs and the controller owns the boiler relay. */
  enabled: boolean
  /** Whether a change of the heating switch is on its way to the Api. */
  busy: boolean
  /** Whether the account may only look: the switch is then disabled. */
  readOnly: boolean
  onEnabledChange: (enabled: boolean) => void
  now: number
}

/** The boiler: on or off, why, since when, and the switch that turns the heating on or off. */
export function BoilerCard({ status, enabled, busy, readOnly, onEnabledChange, now }: BoilerCardProps) {
  return (
    <Card component="section" aria-label="Boiler">
      <CardContent>
        <Stack direction="row" spacing={2} useFlexGap sx={{ alignItems: 'center', flexWrap: 'wrap' }}>
          <Avatar
            sx={{
              width: 56,
              height: 56,
              bgcolor: status.boilerOn ? 'warning.main' : 'action.disabledBackground',
              color: status.boilerOn ? 'common.white' : 'text.disabled',
            }}
          >
            <LocalFireDepartmentIcon fontSize="large" />
          </Avatar>
          <Stack sx={{ minWidth: 0, flexGrow: 1 }}>
            <Typography variant="h6" component="h2">
              Boiler {status.boilerOn ? 'on' : 'off'}
            </Typography>
            <Typography variant="body2" color="text.secondary">
              {status.reason}
            </Typography>
          </Stack>
          <FormControlLabel
            label={enabled ? 'Heating on' : 'Heating off'}
            labelPlacement="start"
            control={<Switch checked={enabled} disabled={busy || readOnly} onChange={(_, on) => onEnabledChange(on)} />}
          />
        </Stack>
        <Typography variant="caption" color="text.secondary" component="p" sx={{ mt: 2 }}>
          {status.lastSwitchedAt && <>Switched {timeAgo(status.lastSwitchedAt, now)} · </>}
          {status.evaluatedAt ? <>Checked {timeAgo(status.evaluatedAt, now)}</> : 'The controller has not run yet'}
          {enabled && ' · The schedule drives the boiler relay.'}
        </Typography>
      </CardContent>
    </Card>
  )
}
