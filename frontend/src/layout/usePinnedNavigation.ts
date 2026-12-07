import { useState } from 'react'

const storageKey = 'homelab.navigation.pinned'

/** Whether the desktop navigation is pinned open (true) or collapsed to icons (false). Remembered in the browser. */
export function usePinnedNavigation(): [boolean, (pinned: boolean) => void] {
  const [pinned, setPinned] = useState(() => localStorage.getItem(storageKey) !== 'false')

  const update = (value: boolean) => {
    localStorage.setItem(storageKey, String(value))
    setPinned(value)
  }

  return [pinned, update]
}
