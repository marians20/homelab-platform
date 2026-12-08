import Button from '@mui/material/Button'
import Card from '@mui/material/Card'
import CardContent from '@mui/material/CardContent'
import InputAdornment from '@mui/material/InputAdornment'
import Stack from '@mui/material/Stack'
import TextField from '@mui/material/TextField'
import Typography from '@mui/material/Typography'
import { useState } from 'react'
import { heatingLevels, type HeatingLevel } from '../../api/heating'
import { levelColors } from './levelColors'

interface LevelsCardProps {
  levels: Record<HeatingLevel, number>
  busy: boolean
  onSave: (levels: Record<HeatingLevel, number>) => void
}

const inRange = (value: string) => value !== '' && Number(value) >= 5 && Number(value) <= 30

/** The shared temperature of each level, used by every zone that does not set its own. */
export function LevelsCard({ levels, busy, onSave }: LevelsCardProps) {
  const [values, setValues] = useState<Record<HeatingLevel, string>>(
    () => Object.fromEntries(heatingLevels.map(l => [l, String(levels[l])])) as Record<HeatingLevel, string>,
  )
  const changed = heatingLevels.some(l => Number(values[l]) !== levels[l])
  const valid = heatingLevels.every(l => inRange(values[l]))

  return (
    <Card component="section" aria-label="Levels">
      <CardContent>
        <Typography variant="subtitle1" component="h2">
          Levels
        </Typography>
        <Typography variant="body2" color="text.secondary" sx={{ mb: 2 }}>
          Every zone uses these unless it sets its own.
        </Typography>
        <Stack direction="row" spacing={2} useFlexGap sx={{ flexWrap: 'wrap', alignItems: 'flex-start' }}>
          {heatingLevels.map(level => (
            <TextField
              key={level}
              size="small"
              type="number"
              label={level}
              value={values[level]}
              onChange={e => setValues(v => ({ ...v, [level]: e.target.value }))}
              error={!inRange(values[level])}
              slotProps={{
                htmlInput: { step: 0.5, min: 5, max: 30 },
                input: { endAdornment: <InputAdornment position="end">°C</InputAdornment> },
              }}
              sx={{ width: 130, '& .MuiOutlinedInput-notchedOutline': { borderLeft: 4, borderLeftColor: levelColors[level] } }}
            />
          ))}
          <Button
            variant="contained"
            disabled={!changed || !valid}
            loading={busy}
            onClick={() => onSave(Object.fromEntries(heatingLevels.map(l => [l, Number(values[l])])) as Record<HeatingLevel, number>)}
          >
            Save levels
          </Button>
        </Stack>
      </CardContent>
    </Card>
  )
}
