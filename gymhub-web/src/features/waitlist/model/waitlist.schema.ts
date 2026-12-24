import { z } from 'zod'

export const waitlistActionResultSchema = z.object({
  bookingId: z.string(),
  sessionId: z.string(),
  status: z.string(),
  position: z.number().nullable(),
  message: z.string(),
})

export const waitlistPromotionResultSchema = z.object({
  promoted: z.boolean(),
  bookingId: z.string().nullable(),
  memberId: z.string().nullable(),
  memberName: z.string().nullable(),
  memberEmail: z.string().nullable(),
  eventId: z.string().nullable(),
  message: z.string(),
  skippedReasons: z.array(z.string()),
})

export const myWaitlistItemSchema = z.object({
  bookingId: z.string(),
  sessionId: z.string(),
  classTypeName: z.string(),
  classTypeSlug: z.string(),
  trainerName: z.string(),
  room: z.string(),
  startsAt: z.string(),
  endsAt: z.string(),
  position: z.number(),
  totalWaiting: z.number(),
  joinedAt: z.string(),
})

export type WaitlistActionResult = z.infer<typeof waitlistActionResultSchema>
export type WaitlistPromotionResult = z.infer<typeof waitlistPromotionResultSchema>
export type MyWaitlistItem = z.infer<typeof myWaitlistItemSchema>
