export const noArea = 'No area'

/** Groups items by their area, areas in alphabetical order and "No area" last. */
export function groupByArea<T extends { area: string | null }>(items: T[]): [string, T[]][] {
  const groups = new Map<string, T[]>()
  for (const item of items) {
    const area = item.area ?? noArea
    groups.set(area, [...(groups.get(area) ?? []), item])
  }
  return [...groups].sort(([a], [b]) => (a === noArea ? 1 : b === noArea ? -1 : a.localeCompare(b)))
}
