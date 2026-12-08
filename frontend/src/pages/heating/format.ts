/** 21.5 → "21.5 °C"; null → "—". */
export const celsius = (value: number | null | undefined) =>
  value === null || value === undefined ? '—' : `${value.toLocaleString(undefined, { minimumFractionDigits: 1, maximumFractionDigits: 1 })} °C`

/** The local time of day, e.g. "22:30", with the weekday when it is not today: "Thu 06:00". */
export function clock(iso: string, now: number = Date.now()): string {
  const date = new Date(iso)
  const time = date.toLocaleTimeString(undefined, { hour: '2-digit', minute: '2-digit' })
  return date.toDateString() === new Date(now).toDateString()
    ? time
    : `${date.toLocaleDateString(undefined, { weekday: 'short' })} ${time}`
}
