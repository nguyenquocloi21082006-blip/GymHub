import { beforeEach, describe, expect, it, vi } from 'vitest'
import { render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { MemberMembershipsPage } from '@/pages/MemberMembershipsPage'
import { membershipsApi, resetDemoMembershipsStore } from '../api/memberships.api'
import {
  INITIAL_DEMO_MEMBERSHIPS,
  INITIAL_DEMO_PLANS,
} from '../model/demo-memberships.data'
import { ApiError } from '@/shared/api/api-error'

function renderMemberMemberships() {
  const queryClient = new QueryClient({
    defaultOptions: { queries: { retry: false }, mutations: { retry: false } },
  })
  return render(
    <QueryClientProvider client={queryClient}>
      <MemberMembershipsPage />
    </QueryClientProvider>,
  )
}

describe('MemberMembershipsPage (Mốc 2 · Hội viên mua gói tập)', () => {
  beforeEach(() => {
    HTMLDialogElement.prototype.showModal = function () { this.open = true }
    HTMLDialogElement.prototype.close = function () { this.open = false }
    resetDemoMembershipsStore()
    vi.restoreAllMocks()
    vi.spyOn(membershipsApi, 'getPlans').mockResolvedValue(INITIAL_DEMO_PLANS)
    vi.spyOn(membershipsApi, 'getMyMemberships').mockResolvedValue([
      INITIAL_DEMO_MEMBERSHIPS[1],
    ])
  })

  it('áp dụng mã SINHVIEN giảm 20% và tạo đơn gia hạn cộng nối PendingPayment chờ Admin duyệt', async () => {
    const user = userEvent.setup()
    const purchaseSpy = vi.spyOn(membershipsApi, 'purchaseMembership').mockResolvedValue({
      id: 'mem-new-1',
      memberId: 'demo-member-1',
      memberName: 'Nguyễn Minh An',
      memberEmail: 'an.member@gymhub.vn',
      planId: INITIAL_DEMO_PLANS[0].id,
      planName: 'Gói 1 Tháng Cơ Bản',
      durationDays: 30,
      startDate: '2027-01-12',
      endDate: '2027-02-10',
      finalPrice: 400000,
      status: 'PendingPayment',
      createdAt: '2026-12-23T08:00:00.000Z',
      extendedIntoMembershipId: INITIAL_DEMO_MEMBERSHIPS[1].id,
    })

    renderMemberMemberships()

    await user.click((await screen.findAllByRole('button', { name: 'Gia hạn cộng nối' }))[0])
    expect(await screen.findByText(/12\/01\/2027 – 10\/02\/2027/)).toBeInTheDocument()
    const promoInput = await screen.findByLabelText(/mã ưu đãi/i)
    await user.type(promoInput, 'SINHVIEN')

    expect(await screen.findByText(/Ưu đãi sinh viên \(-20%\)/i)).toBeInTheDocument()

    await user.click(screen.getByRole('button', { name: 'Xác nhận đăng ký' }))

    expect(purchaseSpy).toHaveBeenCalledWith({
      planId: INITIAL_DEMO_PLANS[0].id,
      promoCode: 'SINHVIEN',
    }, false)
    expect(
      await screen.findByText(/Đã tạo đơn gia hạn cộng nối.*Vui lòng thanh toán tại quầy/i),
    ).toBeInTheDocument()
  })

  it('hiển thị rõ lỗi 400 khi hội viên nhập mã ưu đãi không hợp lệ', async () => {
    const user = userEvent.setup()
    vi.spyOn(membershipsApi, 'getMyMemberships').mockResolvedValue([])
    vi.spyOn(membershipsApi, 'purchaseMembership').mockRejectedValue(
      new ApiError("Mã ưu đãi 'SAI_MA' không hợp lệ. Mã hỗ trợ hiện tại: SINHVIEN (giảm 20%).", {
        status: 400,
        code: 'VALIDATION',
      }),
    )

    renderMemberMemberships()

    await user.click((await screen.findAllByRole('button', { name: 'Chọn gói' }))[0])
    const promoInput = await screen.findByLabelText(/mã ưu đãi/i)
    await user.type(promoInput, 'SAI_MA')
    await user.click(await screen.findByRole('button', { name: 'Xác nhận đăng ký' }))

    expect(await screen.findByText(/Mã ưu đãi 'SAI_MA' không hợp lệ/i)).toBeInTheDocument()
  })

  it('chặn không cho mua cùng lúc 2 gói khi đang có đơn chờ thanh toán', async () => {
    vi.spyOn(membershipsApi, 'getMyMemberships').mockResolvedValue([
      INITIAL_DEMO_MEMBERSHIPS[0],
    ])

    renderMemberMemberships()

    expect(
      await screen.findByText(/Không thể mua cùng lúc 2 gói/i),
    ).toBeInTheDocument()
    const buttons = await screen.findAllByRole('button', { name: 'Chọn gói' })
    for (const btn of buttons) {
      expect(btn).toBeDisabled()
    }
  })

  it('chặn gia hạn thêm khi gói đang hiệu lực đã được gia hạn cộng nối 1 lần', async () => {
    const active = INITIAL_DEMO_MEMBERSHIPS[1]
    vi.spyOn(membershipsApi, 'getMyMemberships').mockResolvedValue([
      {
        ...active,
        endDate: '2027-02-10',
        durationDays: 60,
      },
      {
        id: 'mem-ext-1',
        memberId: active.memberId,
        memberName: active.memberName,
        memberEmail: active.memberEmail,
        planId: active.planId,
        planName: active.planName,
        durationDays: 30,
        startDate: '2027-01-12',
        endDate: '2027-02-10',
        finalPrice: 500000,
        status: 'Extended',
        createdAt: '2026-12-24T08:00:00.000Z',
        extendedIntoMembershipId: active.id,
      },
    ])

    renderMemberMemberships()

    expect(
      await screen.findByText(/đã được gia hạn cộng nối 1 lần.*Vui lòng đợi gói hiện tại hết hạn/i),
    ).toBeInTheDocument()
    const buttons = await screen.findAllByRole('button', { name: 'Chọn gói' })
    for (const btn of buttons) {
      expect(btn).toBeDisabled()
    }
  })
})
