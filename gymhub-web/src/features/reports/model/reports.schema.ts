import { z } from 'zod'

export const classAttendanceReportItemSchema = z.object({
  classTypeId: z.string(),
  classType: z.string(),
  classTypeSlug: z.string(),
  totalSessions: z.number(),
  totalCapacity: z.number(),
  booked: z.number(),
  waitlisted: z.number(),
  checkedIn: z.number(),
  noShow: z.number(),
  cancelled: z.number(),
  fillRate: z.number(),
})

export const attendanceReportSummarySchema = z.object({
  totalSessions: z.number(),
  totalCapacity: z.number(),
  totalBooked: z.number(),
  totalWaitlisted: z.number(),
  totalCheckedIn: z.number(),
  totalNoShow: z.number(),
  overallFillRate: z.number(),
  items: z.array(classAttendanceReportItemSchema),
})

export const notificationLogSchema = z.object({
  eventId: z.string(),
  eventType: z.string(),
  recipientEmail: z.string(),
  recipientName: z.string(),
  subject: z.string(),
  bodyPreview: z.string(),
  transport: z.string(),
  sent: z.boolean(),
  processedAt: z.string(),
})

export type ClassAttendanceReportItem = z.infer<typeof classAttendanceReportItemSchema>
export type AttendanceReportSummary = z.infer<typeof attendanceReportSummarySchema>
export type NotificationLog = z.infer<typeof notificationLogSchema>
