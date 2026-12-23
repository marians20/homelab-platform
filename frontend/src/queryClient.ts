import { MutationCache, QueryCache, QueryClient, type DefaultOptions } from '@tanstack/react-query'
import { meQueryKey } from './api/auth'
import { ApiError } from './api/http'

/**
 * The app's query client. When an Api call answers 401 the session has ended (it expired, or the account was
 * deleted), so who is signed in is read again, and the login screen takes over. A 403 may mean an admin changed the
 * account's role meanwhile: reading it again brings the pages and controls in line with the new role.
 */
export function createQueryClient(defaultOptions?: DefaultOptions) {
  const sessionEnded = (error: Error) => {
    if (!(error instanceof ApiError) || (error.status !== 401 && error.status !== 403)) return
    // Already signed out: a wrong password on the login screen answers 401 too.
    if (queryClient.getQueryData(meQueryKey) === null) return
    void queryClient.invalidateQueries({ queryKey: meQueryKey })
  }

  const queryClient: QueryClient = new QueryClient({
    defaultOptions,
    queryCache: new QueryCache({ onError: sessionEnded }),
    mutationCache: new MutationCache({ onError: sessionEnded }),
  })
  return queryClient
}
