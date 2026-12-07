import { describe, expect, it } from 'vitest'
import { timeAgo } from './timeAgo'

const now = Date.parse('2026-12-08T10:00:00Z')

describe('timeAgo', () => {
  it.each([
    ['2026-12-08T09:59:30Z', 'just now'],
    ['2026-12-08T09:55:00Z', '5 minutes ago'],
    ['2026-12-08T07:00:00Z', '3 hours ago'],
    ['2026-12-07T10:00:00Z', 'yesterday'],
  ])('%s is "%s"', (iso, expected) => {
    expect(timeAgo(iso, now)).toBe(expected)
  })
})
