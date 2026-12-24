import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { waitlistApi } from '../api/waitlist.api'
import { classKeys } from '@/features/classes/hooks/use-classes'
import { reportsKeys } from '@/features/reports/hooks/use-reports'

export const waitlistKeys = {
  mine: ['waitlist', 'me'] as const,
}

export function useMyWaitlist(enabled: boolean) {
  return useQuery({
    queryKey: waitlistKeys.mine,
    queryFn: () => waitlistApi.getMyWaitlist(),
    enabled,
  })
}

export function useJoinWaitlist() {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: (sessionId: string) => waitlistApi.joinWaitlist(sessionId),
    onSuccess: () => {
      void queryClient.invalidateQueries({ queryKey: waitlistKeys.mine })
      void queryClient.invalidateQueries({ queryKey: classKeys.allSessions })
    },
  })
}

export function useLeaveWaitlist() {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: (sessionId: string) => waitlistApi.leaveWaitlist(sessionId),
    onSuccess: () => {
      void queryClient.invalidateQueries({ queryKey: waitlistKeys.mine })
      void queryClient.invalidateQueries({ queryKey: classKeys.allSessions })
    },
  })
}

export function usePromoteWaitlist() {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: (sessionId: string) => waitlistApi.promoteNext(sessionId),
    onSuccess: () => {
      void queryClient.invalidateQueries({ queryKey: classKeys.allSessions })
      void queryClient.invalidateQueries({ queryKey: reportsKeys.attendance })
      setTimeout(() => {
        void queryClient.invalidateQueries({ queryKey: reportsKeys.notifications })
      }, 400)
    },
  })
}
