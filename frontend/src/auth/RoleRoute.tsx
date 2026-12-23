import type { ReactNode } from 'react'
import { mayOpen } from '../layout/navigation'
import { NotFoundPage } from '../pages/NotFoundPage'
import { useAuth } from './useAuth'

interface RoleRouteProps {
  /** The page's path in the navigation, e.g. "/schedule". */
  path: string
  children: ReactNode
}

/** Shows a page only to the roles its navigation entry names; the others get "Page not found". */
export function RoleRoute({ path, children }: RoleRouteProps) {
  const { role } = useAuth()
  return mayOpen(path, role) ? children : <NotFoundPage />
}
