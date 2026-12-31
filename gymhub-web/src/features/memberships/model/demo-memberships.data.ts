import type { Membership, MembershipPlan } from './membership.schema'

export const INITIAL_DEMO_PLANS: MembershipPlan[] = [
  {
    id: '00000000-0000-0000-0000-000000000201',
    name: 'Gói 1 Tháng Cơ Bản',
    durationDays: 30,
    price: 500000,
    description: 'Tập không giới hạn phòng gym và 12 lớp nhóm/tháng',
  },
  {
    id: '00000000-0000-0000-0000-000000000202',
    name: 'Gói 3 Tháng Tiết Kiệm',
    durationDays: 90,
    price: 1350000,
    description: 'Tiết kiệm 10%, tham gia mọi lớp nhóm',
  },
  {
    id: '00000000-0000-0000-0000-000000000203',
    name: 'Gói 12 Tháng VIP',
    durationDays: 365,
    price: 4800000,
    description: 'Ưu tiên đặt lớp, miễn phí tủ đồ và xông hơi',
  },
]

export const INITIAL_DEMO_MEMBERSHIPS: Membership[] = [
  {
    id: '00000000-0000-0000-0000-000000000303',
    memberId: '00000000-0000-0000-0000-000000000103',
    memberName: 'Lê Minh Chi',
    memberEmail: 'chi.le@gymhub.vn',
    planId: '00000000-0000-0000-0000-000000000201',
    planName: 'Gói 1 Tháng Cơ Bản',
    durationDays: 30,
    startDate: '2026-12-23',
    endDate: '2027-01-21',
    finalPrice: 500000,
    status: 'PendingPayment',
    createdAt: '2026-12-23T08:00:00.000Z',
  },
  {
    id: '00000000-0000-0000-0000-000000000304',
    memberId: 'demo-member-1',
    memberName: 'Nguyễn Minh An',
    memberEmail: 'an.member@gymhub.vn',
    planId: '00000000-0000-0000-0000-000000000201',
    planName: 'Gói 1 Tháng Cơ Bản',
    durationDays: 30,
    startDate: '2026-12-13',
    endDate: '2027-01-11',
    finalPrice: 400000,
    status: 'Active',
    createdAt: '2026-12-12T17:00:00.000Z',
  },
  {
    id: '00000000-0000-0000-0000-000000000302',
    memberId: '00000000-0000-0000-0000-000000000104',
    memberName: 'Phạm Quốc Dũng',
    memberEmail: 'dung.pham@gymhub.vn',
    planId: '00000000-0000-0000-0000-000000000201',
    planName: 'Gói 1 Tháng Cơ Bản',
    durationDays: 30,
    startDate: '2026-11-18',
    endDate: '2026-12-17',
    finalPrice: 500000,
    status: 'Expired',
    createdAt: '2026-11-17T17:00:00.000Z',
  },
]

export function formatCurrencyVnd(amount: number): string {
  return `${amount.toLocaleString('vi-VN')} đ`
}

export function formatDateVi(isoDate: string): string {
  const parts = isoDate.split('-')
  if (parts.length === 3) {
    return `${parts[2]}/${parts[1]}/${parts[0]}`
  }
  return isoDate
}

export function nextDayIso(isoDate: string): string {
  const [y, m, d] = isoDate.split('-').map(Number)
  const dt = new Date(y, (m ?? 1) - 1, d ?? 1)
  dt.setDate(dt.getDate() + 1)
  const yy = dt.getFullYear()
  const mm = String(dt.getMonth() + 1).padStart(2, '0')
  const dd = String(dt.getDate()).padStart(2, '0')
  return `${yy}-${mm}-${dd}`
}

export function addInclusiveDaysIso(startIso: string, durationDays: number): string {
  const [y, m, d] = startIso.split('-').map(Number)
  const dt = new Date(y, (m ?? 1) - 1, d ?? 1)
  dt.setDate(dt.getDate() + durationDays - 1)
  const yy = dt.getFullYear()
  const mm = String(dt.getMonth() + 1).padStart(2, '0')
  const dd = String(dt.getDate()).padStart(2, '0')
  return `${yy}-${mm}-${dd}`
}
