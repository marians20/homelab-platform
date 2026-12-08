import Box from '@mui/material/Box'
import Chip from '@mui/material/Chip'
import Stack from '@mui/material/Stack'
import Tooltip from '@mui/material/Tooltip'
import type { SxProps, Theme } from '@mui/material/styles'
import Typography from '@mui/material/Typography'
import { heatingLevels, weekdays, type HeatingLevel, type SwitchPoint } from '../../api/heating'
import { celsius } from '../heating/format'
import { levelColors, levelPalettes } from './levelColors'
import { timeOf, weekBlocks, type Block } from './weekBlocks'

interface WeekTimelineProps {
  program: SwitchPoint[]
  /** The temperature of each level for this zone, for the tooltips and the legend. */
  temperatures: Record<HeatingLevel, number>
  /** When given, a line marks this moment on today's row. */
  now?: number
  /** Whether to show the levels' colours under the week. */
  legend?: boolean
}

const describeBlock = (b: Block, temperatures: Record<HeatingLevel, number>) =>
  b.level === null
    ? `No program ${timeOf(b.start)}–${timeOf(b.end)}`
    : `${b.level} ${celsius(temperatures[b.level])} ${timeOf(b.start)}–${timeOf(b.end)}${b.lead ? ', leads' : ''}`

/**
 * A zone's week: one row per day, Monday first, cut into blocks coloured by level. A leading block is solid, a
 * following one pale.
 */
export function WeekTimeline({ program, temperatures, now, legend = false }: WeekTimelineProps) {
  const week = weekBlocks(program)
  const today = now === undefined ? -1 : (new Date(now).getDay() + 6) % 7
  const nowShare = now === undefined ? 0 : ((new Date(now).getHours() * 60 + new Date(now).getMinutes()) / 1440) * 100

  return (
    <Box>
      <Stack spacing={0.5}>
        {week.map((blocks, index) => (
          <Stack key={weekdays[index]} direction="row" spacing={1} sx={{ alignItems: 'center' }}>
            <Typography variant="caption" color={index === today ? 'primary' : 'text.secondary'} sx={{ width: 32, flexShrink: 0 }}>
              {weekdays[index].slice(0, 3)}
            </Typography>
            <Box
              role="img"
              aria-label={`${weekdays[index]}: ${blocks.map(b => describeBlock(b, temperatures)).join('; ')}`}
              sx={{ position: 'relative', flexGrow: 1, height: 20, borderRadius: 1, overflow: 'hidden', bgcolor: 'action.hover' }}
            >
              {blocks.map(b => (
                <Tooltip key={b.start} title={describeBlock(b, temperatures)}>
                  <Box
                    sx={{
                      position: 'absolute',
                      top: 0,
                      bottom: 0,
                      left: `${(b.start / 1440) * 100}%`,
                      width: `${((b.end - b.start) / 1440) * 100}%`,
                      bgcolor: b.level ? levelColors[b.level] : 'transparent',
                      opacity: b.lead ? 1 : 0.4,
                      borderRight: 1,
                      borderColor: 'background.paper',
                    }}
                  />
                </Tooltip>
              ))}
              {index === today && (
                <Box sx={{ position: 'absolute', top: 0, bottom: 0, left: `${nowShare}%`, width: 2, bgcolor: 'text.primary' }} />
              )}
            </Box>
          </Stack>
        ))}
        <Stack direction="row" sx={{ pl: 5, justifyContent: 'space-between' }}>
          {[0, 6, 12, 18, 24].map(hour => (
            <Typography key={hour} variant="caption" color="text.secondary">
              {String(hour).padStart(2, '0')}
            </Typography>
          ))}
        </Stack>
      </Stack>
      {legend && <LevelLegend temperatures={temperatures} sx={{ mt: 1 }} />}
    </Box>
  )
}

/** The levels' colours and temperatures, and what solid and pale mean. */
export function LevelLegend({ temperatures, sx }: { temperatures: Record<HeatingLevel, number>; sx?: SxProps<Theme> }) {
  return (
    <Stack direction="row" spacing={1} useFlexGap sx={[{ flexWrap: 'wrap', alignItems: 'center' }, ...(Array.isArray(sx) ? sx : [sx])]}>
      {heatingLevels.map(level => (
        <Chip
          key={level}
          size="small"
          label={`${level} ${celsius(temperatures[level])}`}
          color={levelPalettes[level]}
        />
      ))}
      <Typography variant="caption" color="text.secondary">
        Solid: the zone leads. Pale: it follows.
      </Typography>
    </Stack>
  )
}
