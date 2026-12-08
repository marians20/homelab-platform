import Alert from '@mui/material/Alert'
import Button from '@mui/material/Button'
import MenuItem from '@mui/material/MenuItem'
import Stack from '@mui/material/Stack'
import TextField from '@mui/material/TextField'
import { useState } from 'react'
import { heatingLevels, type HeatingLevel, type Holiday, type HolidayDefinition, type Zone } from '../../api/heating'
import { SidePanel } from '../../components/SidePanel'
import { toLocalInput } from '../heating/format'
import { DeleteButton } from './DeleteButton'

interface HolidayPanelProps {
  /** The holiday to edit, 'new' to add one, or null when closed. */
  holiday: Holiday | 'new' | null
  zones: Zone[]
  levels: Record<HeatingLevel, number>
  busy: boolean
  error: string | null
  now: number
  onClose: () => void
  onSave: (holiday: HolidayDefinition, id: number | null) => void
  onDelete: (holiday: Holiday) => void
}

/** Adds or changes a holiday or away period in the side panel. */
export function HolidayPanel({ holiday, ...props }: HolidayPanelProps) {
  return (
    <SidePanel
      open={holiday !== null}
      onClose={props.onClose}
      title={holiday === 'new' ? 'Add holiday' : holiday ? holiday.name : 'Holiday'}
      subtitle="Replaces the weekly programs while it lasts."
      width={480}
    >
      {holiday && <HolidayForm key={holiday === 'new' ? 'new' : holiday.id} holiday={holiday === 'new' ? null : holiday} {...props} />}
    </SidePanel>
  )
}

function HolidayForm({
  holiday,
  zones,
  levels,
  busy,
  error,
  now,
  onClose,
  onSave,
  onDelete,
}: Omit<HolidayPanelProps, 'holiday'> & { holiday: Holiday | null }) {
  const tomorrow = new Date(now + 86_400_000)
  tomorrow.setHours(8, 0, 0, 0)
  const [name, setName] = useState(holiday?.name ?? 'Away')
  const [start, setStart] = useState(toLocalInput(holiday ? new Date(holiday.start) : tomorrow))
  const [end, setEnd] = useState(toLocalInput(holiday ? new Date(holiday.end) : new Date(tomorrow.getTime() + 3 * 86_400_000)))
  const [level, setLevel] = useState<HeatingLevel>(holiday?.level ?? 'Eco')
  const [zoneId, setZoneId] = useState(holiday?.zoneId ? String(holiday.zoneId) : '')
  const [priority, setPriority] = useState(String(holiday?.priority ?? 0))

  const startDate = new Date(start)
  const endDate = new Date(end)
  const datesValid = !Number.isNaN(startDate.getTime()) && !Number.isNaN(endDate.getTime()) && endDate > startDate
  const valid = name.trim() !== '' && datesValid && Number.isInteger(Number(priority))

  return (
    <Stack
      component="form"
      spacing={2.5}
      onSubmit={e => {
        e.preventDefault()
        if (!valid) return
        onSave(
          {
            name: name.trim(),
            start: startDate.toISOString(),
            end: endDate.toISOString(),
            level,
            priority: Number(priority),
            zoneId: zoneId === '' ? null : Number(zoneId),
          },
          holiday?.id ?? null,
        )
      }}
    >
      <TextField label="Name" value={name} onChange={e => setName(e.target.value)} required />
      <Stack direction="row" spacing={1.5}>
        <TextField
          label="From"
          type="datetime-local"
          value={start}
          onChange={e => setStart(e.target.value)}
          slotProps={{ inputLabel: { shrink: true } }}
          fullWidth
        />
        <TextField
          label="Until"
          type="datetime-local"
          value={end}
          onChange={e => setEnd(e.target.value)}
          error={!datesValid}
          helperText={datesValid ? undefined : 'Must end after it starts.'}
          slotProps={{ inputLabel: { shrink: true } }}
          fullWidth
        />
      </Stack>
      <TextField select label="Level" value={level} onChange={e => setLevel(e.target.value as HeatingLevel)}>
        {heatingLevels.map(l => (
          <MenuItem key={l} value={l}>
            {l} ({levels[l]} °C)
          </MenuItem>
        ))}
      </TextField>
      <TextField
        select
        label="Zone"
        value={zoneId}
        onChange={e => setZoneId(e.target.value)}
        slotProps={{ inputLabel: { shrink: true }, select: { displayEmpty: true } }}
      >
        <MenuItem value="">Every zone</MenuItem>
        {zones.map(z => (
          <MenuItem key={z.id} value={String(z.id)}>
            {z.name}
          </MenuItem>
        ))}
      </TextField>
      <TextField
        label="Priority"
        type="number"
        value={priority}
        onChange={e => setPriority(e.target.value)}
        helperText="When two overlap, the higher wins. One for a single zone always beats one for every zone."
        slotProps={{ htmlInput: { step: 1 } }}
      />

      {error && <Alert severity="error">{error}</Alert>}

      <Stack direction="row" spacing={1}>
        <Button type="submit" variant="contained" disabled={!valid} loading={busy}>
          {holiday ? 'Save holiday' : 'Add holiday'}
        </Button>
        <Button onClick={onClose}>Cancel</Button>
        {holiday && <DeleteButton what="holiday" busy={busy} onDelete={() => onDelete(holiday)} />}
      </Stack>
    </Stack>
  )
}
