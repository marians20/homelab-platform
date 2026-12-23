import { useLocation } from 'react-router'

/** The absolute URL of the page on screen, without ?loginError=..., for an external provider to come back to. */
export function useReturnUrl() {
  const { pathname, search } = useLocation()
  const params = new URLSearchParams(search)
  params.delete('loginError')
  const query = params.toString()
  return `${window.location.origin}${pathname}${query ? `?${query}` : ''}`
}
