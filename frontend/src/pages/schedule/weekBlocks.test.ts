import { describe, expect, it } from 'vitest'
import type { SwitchPoint } from '../../api/heating'
import { minutesOf, programProblem, timeOf, weekBlocks } from './weekBlocks'

const weekdays: SwitchPoint['days'] = ['Monday', 'Tuesday', 'Wednesday', 'Thursday', 'Friday']

describe('weekBlocks', () => {
  it('shows a day without a program as one empty block', () => {
    expect(weekBlocks([])[0]).toEqual([{ start: 0, end: 1440, level: null, lead: false }])
  })

  it('carries the evening point past midnight into the morning', () => {
    const week = weekBlocks([
      { days: weekdays, time: '06:30', level: 'Comfort', lead: true },
      { days: weekdays, time: '22:00:00', level: 'Night', lead: true },
    ])

    expect(week[1]).toEqual([
      { start: 0, end: 390, level: 'Night', lead: true },
      { start: 390, end: 1320, level: 'Comfort', lead: true },
      { start: 1320, end: 1440, level: 'Night', lead: true },
    ])
    // The weekend has no points of its own: Friday's 22:00 Night holds until Monday.
    expect(week[5]).toEqual([{ start: 0, end: 1440, level: 'Night', lead: true }])
  })

  it('starts Monday with last week’s last point', () => {
    const week = weekBlocks([{ days: ['Sunday'], time: '18:00', level: 'Eco', lead: false }])

    expect(week[0]).toEqual([{ start: 0, end: 1440, level: 'Eco', lead: false }])
    expect(week[6]).toEqual([
      { start: 0, end: 1080, level: 'Eco', lead: false },
      { start: 1080, end: 1440, level: 'Eco', lead: false },
    ])
  })

  it('needs no carried block when a point switches at midnight', () => {
    const week = weekBlocks([{ days: ['Monday'], time: '00:00', level: 'Comfort', lead: true }])

    expect(week[0]).toEqual([{ start: 0, end: 1440, level: 'Comfort', lead: true }])
  })
})

describe('times', () => {
  it('converts both ways', () => {
    expect(minutesOf('06:30:00')).toBe(390)
    expect(timeOf(390)).toBe('06:30')
    expect(timeOf(1440)).toBe('24:00')
  })
})

describe('programProblem', () => {
  it('accepts a sound program', () => {
    expect(programProblem([{ days: weekdays, time: '06:30', level: 'Comfort', lead: true }])).toBeNull()
  })

  it('refuses a point without days or two points at the same day and time', () => {
    expect(programProblem([{ days: [], time: '06:30', level: 'Comfort', lead: true }])).toBe('Every point needs at least one day.')
    expect(
      programProblem([
        { days: ['Monday', 'Saturday'], time: '07:00', level: 'Comfort', lead: true },
        { days: ['Saturday'], time: '07:00:00', level: 'Eco', lead: false },
      ]),
    ).toBe('Two points switch on Saturday at 07:00.')
  })
})
