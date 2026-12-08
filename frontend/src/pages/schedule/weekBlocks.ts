import { weekdays, type HeatingLevel, type SwitchPoint } from '../../api/heating'

/** A stretch of one day at one level. Minutes are counted from midnight; `level` is null where there is no program. */
export interface Block {
  start: number
  end: number
  level: HeatingLevel | null
  lead: boolean
}

const day = 24 * 60

/** "06:30" or "06:30:00" → 390. */
export const minutesOf = (time: string) => {
  const [hours, minutes] = time.split(':').map(Number)
  return hours * 60 + minutes
}

/** 390 → "06:30"; 1440 → "24:00". */
export const timeOf = (minutes: number) =>
  `${String(Math.floor(minutes / 60)).padStart(2, '0')}:${String(minutes % 60).padStart(2, '0')}`

/**
 * The week a program describes, Monday first: each day cut into blocks. As in the controller, a point holds until the
 * zone's next one, across midnight and across the week, so a day starts with whatever was set last before it.
 */
export function weekBlocks(program: SwitchPoint[]): Block[][] {
  const events = program
    .flatMap(p =>
      p.days.map(d => ({ at: weekdays.indexOf(d) * day + minutesOf(p.time), level: p.level, lead: p.lead })),
    )
    .sort((a, b) => a.at - b.at)

  if (events.length === 0) {
    return weekdays.map(() => [{ start: 0, end: day, level: null, lead: false }])
  }

  return weekdays.map((_, index) => {
    const dayStart = index * day
    // The last point before this day; before Monday's first, that is last week's last.
    let current = events.findLast(e => e.at < dayStart) ?? events[events.length - 1]
    const blocks: Block[] = []
    let start = 0
    for (const event of events.filter(e => e.at >= dayStart && e.at < dayStart + day)) {
      const at = event.at - dayStart
      if (at > start) blocks.push({ start, end: at, level: current.level, lead: current.lead })
      current = event
      start = at
    }
    blocks.push({ start, end: day, level: current.level, lead: current.lead })
    return blocks
  })
}

/** The first problem with a program, if any: a point without days, or two points at the same day and time. */
export function programProblem(points: SwitchPoint[]): string | null {
  if (points.some(p => p.days.length === 0)) return 'Every point needs at least one day.'
  if (points.some(p => !/^\d{2}:\d{2}/.test(p.time))) return 'Every point needs a time.'
  const seen = new Set<string>()
  for (const p of points) {
    for (const d of p.days) {
      const key = `${d} ${timeOf(minutesOf(p.time))}`
      if (seen.has(key)) return `Two points switch on ${d} at ${timeOf(minutesOf(p.time))}.`
      seen.add(key)
    }
  }
  return null
}
