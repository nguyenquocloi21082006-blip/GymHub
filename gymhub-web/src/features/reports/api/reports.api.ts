import { z } from 'zod'
import { httpClient } from '@/shared/api/http-client'
import { parseResponse } from '@/shared/api/parse'
import {
  attendanceReportSummarySchema,
  notificationLogSchema,
  type AttendanceReportSummary,
  type NotificationLog,
} from '../model/reports.schema'

export interface TestNotificationInput {
  memberName?: string
  memberEmail?: string
  classTypeName?: string
  room?: string
}

export const reportsApi = {
  async getAttendanceReport(): Promise<AttendanceReportSummary> {
    const res = await httpClient.get('/api/admin/reports/attendance')
    return parseResponse(attendanceReportSummarySchema, res.data)
  },

  async getNotificationLogs(limit = 30): Promise<NotificationLog[]> {
    const res = await httpClient.get('/api/admin/notifications', { params: { limit } })
    return parseResponse(z.array(notificationLogSchema), res.data)
  },

  async sendTestNotification(input: TestNotificationInput = {}): Promise<{ eventId: string; message: string }> {
    const res = await httpClient.post('/api/admin/notifications/test-event', input)
    return parseResponse(
      z.object({
        eventId: z.string(),
        message: z.string(),
      }),
      res.data,
    )
  },
}
