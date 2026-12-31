import { z } from 'zod'
import { httpClient } from '@/shared/api/http-client'
import { parseResponse } from '@/shared/api/parse'
import { ApiError } from '@/shared/api/api-error'
import { useAuthStore } from '@/features/auth/store/auth.store'
import {
  membershipPlanSchema,
  membershipSchema,
  type CreatePlanFormValues,
  type Membership,
  type MembershipPlan,
  type MembershipStatus,
  type PurchaseMembershipFormValues,
} from '../model/membership.schema'
import {
  INITIAL_DEMO_MEMBERSHIPS,
  INITIAL_DEMO_PLANS,
} from '../model/demo-memberships.data'

// Bộ nhớ tạm dùng khi Backend chưa bật (Demo mode) để test xuyên suốt Mốc 2 từ Member sang Admin.
let demoPlansStore: MembershipPlan[] = structuredClone(INITIAL_DEMO_PLANS)
let demoMembershipsStore: Membership[] = structuredClone(INITIAL_DEMO_MEMBERSHIPS)

export function resetDemoMembershipsStore() {
  demoPlansStore = structuredClone(INITIAL_DEMO_PLANS)
  demoMembershipsStore = structuredClone(INITIAL_DEMO_MEMBERSHIPS)
}

function isOfflineNetworkError(error: unknown): boolean {
  return error instanceof ApiError && error.status === 0
}

function toIsoDateOnly(date: Date): string {
  const y = date.getFullYear()
  const m = String(date.getMonth() + 1).padStart(2, '0')
  const d = String(date.getDate()).padStart(2, '0')
  return `${y}-${m}-${d}`
}

function addDaysIso(startIso: string, durationDays: number): string {
  const [y, m, d] = startIso.split('-').map(Number)
  const dt = new Date(y, (m ?? 1) - 1, d ?? 1)
  dt.setDate(dt.getDate() + durationDays - 1)
  return toIsoDateOnly(dt)
}

function nextDayIso(isoDate: string): string {
  const [y, m, d] = isoDate.split('-').map(Number)
  const dt = new Date(y, (m ?? 1) - 1, d ?? 1)
  dt.setDate(dt.getDate() + 1)
  return toIsoDateOnly(dt)
}

function diffDaysInclusive(startIso: string, endIso: string): number {
  const [sy, sm, sd] = startIso.split('-').map(Number)
  const [ey, em, ed] = endIso.split('-').map(Number)
  const start = Date.UTC(sy, (sm ?? 1) - 1, sd ?? 1)
  const end = Date.UTC(ey, (em ?? 1) - 1, ed ?? 1)
  return Math.max(1, Math.round((end - start) / 86_400_000) + 1)
}

function calculateDemoPrice(basePrice: number, promoCode?: string): number {
  const normalized = promoCode?.trim().toUpperCase() ?? ''
  if (!normalized) {
    return Math.round(basePrice)
  }
  if (normalized === 'SINHVIEN') {
    return Math.round(basePrice * 0.8)
  }
  throw new ApiError(
    `Mã ưu đãi '${promoCode?.trim()}' không hợp lệ. Mã hỗ trợ hiện tại: SINHVIEN (giảm 20%).`,
    { status: 400, code: 'VALIDATION' },
  )
}

export const membershipsApi = {
  async getPlans(allowDemo = true): Promise<MembershipPlan[]> {
    try {
      const res = await httpClient.get('/api/membership-plans')
      return parseResponse(z.array(membershipPlanSchema), res.data)
    } catch (error) {
      if (allowDemo && isOfflineNetworkError(error)) {
        return [...demoPlansStore]
      }
      throw error
    }
  },

  async createPlan(payload: CreatePlanFormValues, allowDemo = true): Promise<MembershipPlan> {
    try {
      const res = await httpClient.post('/api/admin/membership-plans', {
        name: payload.name.trim(),
        durationDays: payload.durationDays,
        price: payload.price,
        description: payload.description.trim() || null,
      })
      return parseResponse(membershipPlanSchema, res.data)
    } catch (error) {
      if (!allowDemo || !isOfflineNetworkError(error)) {
        throw error
      }

      const trimmedName = payload.name.trim()
      const duplicate = demoPlansStore.some(
        (p) => p.name.toLowerCase() === trimmedName.toLowerCase(),
      )
      if (duplicate) {
        throw new ApiError(`Loại gói tập '${trimmedName}' đã tồn tại.`, {
          status: 409,
          code: 'CONFLICT',
        })
      }

      const created: MembershipPlan = {
        id: `plan-${Date.now()}`,
        name: trimmedName,
        durationDays: payload.durationDays,
        price: Math.round(payload.price),
        description: payload.description.trim() || null,
      }
      demoPlansStore = [...demoPlansStore, created].sort(
        (a, b) => a.durationDays - b.durationDays || a.price - b.price,
      )
      return created
    }
  },

  async purchaseMembership(payload: PurchaseMembershipFormValues, allowDemo = true): Promise<Membership> {
    try {
      const res = await httpClient.post('/api/memberships', {
        planId: payload.planId,
        promoCode: payload.promoCode.trim() || null,
      })
      return parseResponse(membershipSchema, res.data)
    } catch (error) {
      if (!allowDemo || !isOfflineNetworkError(error)) {
        throw error
      }

      const plan = demoPlansStore.find((p) => p.id === payload.planId)
      if (!plan) {
        throw new ApiError('Không tìm thấy loại gói tập đã chọn.', {
          status: 404,
          code: 'NOT_FOUND',
        })
      }

      const finalPrice = calculateDemoPrice(plan.price, payload.promoCode)
      const currentUser = useAuthStore.getState().user
      const memberId = currentUser?.id ?? 'demo-member-1'
      const todayIso = toIsoDateOnly(new Date())
      const existing = demoMembershipsStore.filter((m) => m.memberId === memberId)

      if (existing.some((m) => m.status === 'PendingPayment')) {
        throw new ApiError(
          'Bạn đang có một đơn đăng ký gói tập chờ thanh toán. Vui lòng hoàn tất thanh toán tại quầy trước khi đăng ký thêm.',
          { status: 409, code: 'CONFLICT' },
        )
      }

      const activeMembership = existing
        .filter((m) => m.status === 'Active' && m.endDate >= todayIso)
        .sort((a, b) => b.endDate.localeCompare(a.endDate))[0]

      let startDate = todayIso
      let extendedIntoMembershipId: string | null = null

      if (activeMembership) {
        const alreadyExtended = existing.some(
          (m) => m.status === 'Extended' && m.extendedIntoMembershipId === activeMembership.id,
        )
        if (alreadyExtended) {
          throw new ApiError(
            `Gói tập hiện tại của bạn (hết hạn ${activeMembership.endDate}) đã được gia hạn cộng nối 1 lần. Vui lòng đợi gói hiện tại hết hạn để đăng ký gói mới.`,
            { status: 409, code: 'CONFLICT' },
          )
        }
        startDate = nextDayIso(activeMembership.endDate)
        extendedIntoMembershipId = activeMembership.id
      }

      const created: Membership = {
        id: `mem-${Date.now()}`,
        memberId,
        memberName: currentUser?.fullName ?? 'Nguyễn Minh An',
        memberEmail: currentUser?.email ?? 'an.member@gymhub.vn',
        planId: plan.id,
        planName: plan.name,
        durationDays: plan.durationDays,
        startDate,
        endDate: addDaysIso(startDate, plan.durationDays),
        finalPrice,
        status: 'PendingPayment',
        createdAt: new Date().toISOString(),
        extendedIntoMembershipId,
      }

      demoMembershipsStore = [created, ...demoMembershipsStore]
      return created
    }
  },

  async getMyMemberships(allowDemo = true): Promise<Membership[]> {
    try {
      const res = await httpClient.get('/api/me/memberships')
      return parseResponse(z.array(membershipSchema), res.data)
    } catch (error) {
      if (allowDemo && isOfflineNetworkError(error)) {
        const currentUserId = useAuthStore.getState().user?.id ?? 'demo-member-1'
        return demoMembershipsStore.filter((m) => m.memberId === currentUserId)
      }
      throw error
    }
  },

  async getAdminMemberships(status?: MembershipStatus | '', allowDemo = true): Promise<Membership[]> {
    try {
      const res = await httpClient.get('/api/admin/memberships', {
        params: status ? { status } : undefined,
      })
      return parseResponse(z.array(membershipSchema), res.data)
    } catch (error) {
      if (allowDemo && isOfflineNetworkError(error)) {
        if (!status) {
          return [...demoMembershipsStore]
        }
        return demoMembershipsStore.filter((m) => m.status === status)
      }
      throw error
    }
  },

  async confirmPayment(membershipId: string, allowDemo = true): Promise<Membership> {
    try {
      const res = await httpClient.post(
        `/api/memberships/${encodeURIComponent(membershipId)}/confirm-payment`,
      )
      return parseResponse(membershipSchema, res.data)
    } catch (error) {
      if (!allowDemo || !isOfflineNetworkError(error)) {
        throw error
      }

      const existing = demoMembershipsStore.find((m) => m.id === membershipId)
      if (!existing) {
        throw new ApiError('Không tìm thấy hợp đồng gói tập cần xác nhận.', {
          status: 404,
          code: 'NOT_FOUND',
        })
      }

      if (existing.status !== 'PendingPayment') {
        throw new ApiError('Chỉ có thể kích hoạt gói đang ở trạng thái chờ thanh toán.', {
          status: 400,
          code: 'VALIDATION',
        })
      }

      const todayIso = toIsoDateOnly(new Date())
      const memberRecords = demoMembershipsStore.filter((m) => m.memberId === existing.memberId)
      const targetActive = memberRecords
        .filter((m) => m.id !== existing.id && m.status === 'Active' && m.endDate >= todayIso)
        .sort((a, b) => {
          const aMatch = a.id === existing.extendedIntoMembershipId ? 1 : 0
          const bMatch = b.id === existing.extendedIntoMembershipId ? 1 : 0
          return bMatch - aMatch || b.endDate.localeCompare(a.endDate)
        })[0]

      if (targetActive) {
        const alreadyExtended = memberRecords.some(
          (m) => m.status === 'Extended' && m.extendedIntoMembershipId === targetActive.id,
        )
        if (alreadyExtended) {
          throw new ApiError(
            `Gói tập đang hiệu lực của hội viên (hết hạn ${targetActive.endDate}) đã được gia hạn cộng nối 1 lần và không thể cộng nối thêm.`,
            { status: 409, code: 'CONFLICT' },
          )
        }

        const extensionStart = nextDayIso(targetActive.endDate)
        const extensionEnd = addDaysIso(extensionStart, existing.durationDays)
        const updatedActive: Membership = {
          ...targetActive,
          endDate: extensionEnd,
          durationDays: diffDaysInclusive(targetActive.startDate, extensionEnd),
        }
        const updatedRenewal: Membership = {
          ...existing,
          status: 'Extended',
          extendedIntoMembershipId: targetActive.id,
          startDate: extensionStart,
          endDate: extensionEnd,
        }

        demoMembershipsStore = demoMembershipsStore.map((m) => {
          if (m.id === targetActive.id) return updatedActive
          if (m.id === existing.id) return updatedRenewal
          return m
        })
        return updatedRenewal
      }

      const updated: Membership = {
        ...existing,
        status: 'Active',
        startDate: todayIso,
        endDate: addDaysIso(todayIso, existing.durationDays),
        extendedIntoMembershipId: null,
      }
      demoMembershipsStore = demoMembershipsStore.map((m) =>
        m.id === membershipId ? updated : m,
      )
      return updated
    }
  },
}
