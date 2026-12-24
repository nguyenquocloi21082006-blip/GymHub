import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { reportsApi, type TestNotificationInput } from '../api/reports.api'

export const reportsKeys = {
  attendance: ['admin', 'reports', 'attendance'] as const,
  notifications: ['admin', 'notifications'] as const,
}

export function useAttendanceReport() {
  return useQuery({
    queryKey: reportsKeys.attendance,
    queryFn: () => reportsApi.getAttendanceReport(),
  })
}

export function useNotificationLogs() {
  return useQuery({
    queryKey: reportsKeys.notifications,
    queryFn: () => reportsApi.getNotificationLogs(30),
    refetchInterval: 5_000,
  })
}

export function useSendTestNotification() {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: (input: TestNotificationInput) => reportsApi.sendTestNotification(input),
    onSuccess: () => {
      setTimeout(() => {
        void queryClient.invalidateQueries({ queryKey: reportsKeys.notifications })
      }, 400)
    },
  })
}
