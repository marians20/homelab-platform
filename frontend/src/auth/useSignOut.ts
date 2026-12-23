import { useMutation, useQueryClient } from '@tanstack/react-query'
import { useNavigate } from 'react-router'
import { setSession, signOut } from '../api/auth'

/** Signs out, forgets everything read for the account and goes back to the start: the login screen. */
export function useSignOut() {
  const queryClient = useQueryClient()
  const navigate = useNavigate()
  return useMutation({
    mutationFn: signOut,
    onSuccess: () => {
      setSession(queryClient, null)
      void navigate('/')
    },
  })
}
