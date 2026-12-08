import { useEffect, useState } from 'react'

/** The current time, refreshed every `intervalMs`, so every "x minutes ago" on a page moves together. */
export function useNow(intervalMs: number): number {
  const [now, setNow] = useState(() => Date.now())
  useEffect(() => {
    const timer = setInterval(() => setNow(Date.now()), intervalMs)
    return () => clearInterval(timer)
  }, [intervalMs])
  return now
}
