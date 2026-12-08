import type { HeatingLevel } from '../../api/heating'

/** The theme palette of each level, warm to cold. Its `main` fills blocks; a Chip's `color` gets a readable text too. */
export const levelPalettes = {
  Comfort: 'warning',
  Eco: 'success',
  Night: 'secondary',
  Frost: 'info',
} as const satisfies Record<HeatingLevel, string>

/** The fill colour of each level. */
export const levelColors: Record<HeatingLevel, string> = {
  Comfort: `${levelPalettes.Comfort}.main`,
  Eco: `${levelPalettes.Eco}.main`,
  Night: `${levelPalettes.Night}.main`,
  Frost: `${levelPalettes.Frost}.main`,
}
