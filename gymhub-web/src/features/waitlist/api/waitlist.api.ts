import { z } from 'zod'
import { httpClient } from '@/shared/api/http-client'
import { parseResponse } from '@/shared/api/parse'
import {
  myWaitlistItemSchema,
  waitlistActionResultSchema,
  waitlistPromotionResultSchema,
  type MyWaitlistItem,
  type WaitlistActionResult,
  type WaitlistPromotionResult,
} from '../model/waitlist.schema'

export const waitlistApi = {
  async getMyWaitlist(): Promise<MyWaitlistItem[]> {
    const res = await httpClient.get('/api/me/waitlist')
    return parseResponse(z.array(myWaitlistItemSchema), res.data)
  },

  async joinWaitlist(sessionId: string): Promise<WaitlistActionResult> {
    const res = await httpClient.post(`/api/sessions/${sessionId}/waitlist`)
    return parseResponse(waitlistActionResultSchema, res.data)
  },

  async leaveWaitlist(sessionId: string): Promise<WaitlistActionResult> {
    const res = await httpClient.post(`/api/sessions/${sessionId}/waitlist/leave`)
    return parseResponse(waitlistActionResultSchema, res.data)
  },

  async promoteNext(sessionId: string): Promise<WaitlistPromotionResult> {
    const res = await httpClient.post(`/api/sessions/${sessionId}/waitlist/promote`)
    return parseResponse(waitlistPromotionResultSchema, res.data)
  },
}
