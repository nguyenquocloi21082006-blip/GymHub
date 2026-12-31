import { z } from 'zod'

export const membershipStatusSchema = z.enum(['PendingPayment', 'Active', 'Expired', 'Extended'])
export type MembershipStatus = z.infer<typeof membershipStatusSchema>

export const membershipPlanSchema = z.object({
  id: z.string(),
  name: z.string(),
  durationDays: z.number().int().positive(),
  price: z.number().nonnegative(),
  description: z.string().nullable().optional(),
})

export type MembershipPlan = z.infer<typeof membershipPlanSchema>

export const membershipSchema = z.object({
  id: z.string(),
  memberId: z.string(),
  memberName: z.string().default('Hội viên'),
  memberEmail: z.string().default(''),
  planId: z.string(),
  planName: z.string(),
  durationDays: z.number().int().positive().default(30),
  startDate: z.string(),
  endDate: z.string(),
  finalPrice: z.number().nonnegative(),
  status: membershipStatusSchema,
  createdAt: z.string(),
  extendedIntoMembershipId: z.string().nullable().optional(),
})

export type Membership = z.infer<typeof membershipSchema>

export const purchaseMembershipFormSchema = z.object({
  planId: z.string().min(1, 'Vui lòng chọn loại gói tập.'),
  promoCode: z.string().trim().max(30, 'Mã ưu đãi tối đa 30 ký tự.'),
})

export type PurchaseMembershipFormValues = z.infer<typeof purchaseMembershipFormSchema>

export const createPlanFormSchema = z.object({
  name: z
    .string()
    .trim()
    .min(2, 'Tên loại gói tối thiểu 2 ký tự.')
    .max(100, 'Tên loại gói tối đa 100 ký tự.'),
  durationDays: z.coerce
    .number()
    .int('Thời hạn phải là số nguyên ngày.')
    .min(1, 'Thời hạn gói phải lớn hơn 0 ngày.')
    .max(1095, 'Thời hạn tối đa 1095 ngày.'),
  price: z.coerce.number().min(0, 'Giá gói tập không được âm.'),
  description: z.string().trim().max(300, 'Mô tả tối đa 300 ký tự.'),
})

export type CreatePlanFormValues = z.infer<typeof createPlanFormSchema>
