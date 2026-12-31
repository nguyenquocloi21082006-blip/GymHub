import { beforeEach, describe, expect, it, vi } from 'vitest'
import { render, screen, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { AdminPlansPage } from '@/pages/AdminPlansPage'
import { AdminPaymentsPage } from '@/pages/AdminPaymentsPage'
import { membershipsApi, resetDemoMembershipsStore } from '../api/memberships.api'
import {
  INITIAL_DEMO_MEMBERSHIPS,
  INITIAL_DEMO_PLANS,
} from '../model/demo-memberships.data'
import { ApiError } from '@/shared/api/api-error'

function renderAdminPayments(page = <AdminPaymentsPage />) {
  const queryClient = new QueryClient({
    defaultOptions: { queries: { retry: false }, mutations: { retry: false } },
  })
  return render(
    <QueryClientProvider client={queryClient}>
      {page}
    </QueryClientProvider>,
  )
}

describe('AdminPaymentsPage (Mốc 2 · Admin tạo loại gói & xác nhận thu tiền)', () => {
  beforeEach(() => {
    HTMLDialogElement.prototype.showModal = function () { this.open = true }
    HTMLDialogElement.prototype.close = function () { this.open = false }
    resetDemoMembershipsStore()
    vi.restoreAllMocks()
    vi.spyOn(membershipsApi, 'getPlans').mockResolvedValue(INITIAL_DEMO_PLANS)
    vi.spyOn(membershipsApi, 'getAdminMemberships').mockResolvedValue(INITIAL_DEMO_MEMBERSHIPS)
  })

  it('xác nhận thu tiền chuyển gói từ PendingPayment sang Active không cần F5', async () => {
    const user = userEvent.setup()
    const pendingItem = INITIAL_DEMO_MEMBERSHIPS[0]
    const confirmSpy = vi.spyOn(membershipsApi, 'confirmPayment').mockResolvedValue({
      ...pendingItem,
      status: 'Active',
      startDate: '2026-12-23',
      endDate: '2027-01-21',
    })

    renderAdminPayments()

    await user.type(screen.getByRole('searchbox'), 'le minh chi')
    vi.mocked(membershipsApi.getAdminMemberships).mockResolvedValue([{ ...pendingItem, status: 'Active' }])
    const confirmBtn = await screen.findByRole('button', { name: /^Xác nhận thu$/i })
    await user.click(confirmBtn)

    expect(confirmSpy).not.toHaveBeenCalled()
    await user.click(within(screen.getByRole('dialog')).getByRole('button', { name: 'Đã thu đủ tiền' }))
    expect(confirmSpy).toHaveBeenCalledWith(pendingItem.id, false)
    expect(
      await screen.findByText(/Đã xác nhận thu tiền cho Lê Minh Chi.*đang hiệu lực/i),
    ).toBeInTheDocument()
  })

  it('hiển thị rõ lỗi 409 khi tạo loại gói trùng tên đã có', async () => {
    const user = userEvent.setup()
    vi.spyOn(membershipsApi, 'createPlan').mockRejectedValue(
      new ApiError("Loại gói tập 'Gói 1 Tháng Cơ Bản' đã tồn tại.", {
        status: 409,
        code: 'CONFLICT',
      }),
    )

    renderAdminPayments(<AdminPlansPage />)

    await user.click(screen.getByRole('button', { name: 'Tạo loại gói' }))
    const nameInput = await screen.findByLabelText(/tên loại gói/i)
    await user.type(nameInput, 'Gói 1 Tháng Cơ Bản')
    await user.click(within(screen.getByRole('dialog')).getByRole('button', { name: /tạo loại gói/i }))

    expect(
      await screen.findByText(/Loại gói tập 'Gói 1 Tháng Cơ Bản' đã tồn tại/i),
    ).toBeInTheDocument()
  })

  it('xác nhận thu tiền cho đơn gia hạn cộng nối hiển thị thông báo cộng nối', async () => {
    const user = userEvent.setup()
    const renewalOrder = {
      ...INITIAL_DEMO_MEMBERSHIPS[0],
      id: 'mem-renewal-1',
      planName: 'Gói 12 Tháng VIP',
      durationDays: 365,
      startDate: '2027-01-12',
      endDate: '2028-01-11',
      finalPrice: 4800000,
      status: 'PendingPayment' as const,
      extendedIntoMembershipId: INITIAL_DEMO_MEMBERSHIPS[1].id,
    }
    vi.spyOn(membershipsApi, 'getAdminMemberships').mockResolvedValue([renewalOrder])
    vi.spyOn(membershipsApi, 'confirmPayment').mockResolvedValue({
      ...renewalOrder,
      status: 'Extended',
    })

    renderAdminPayments()

    expect(await screen.findByText(/Gia hạn cộng nối/i)).toBeInTheDocument()
    await user.click(await screen.findByRole('button', { name: /^Xác nhận thu$/i }))
    expect(
      await screen.findByText(/số ngày của gói sẽ được cộng trực tiếp/i),
    ).toBeInTheDocument()

    vi.mocked(membershipsApi.getAdminMemberships).mockResolvedValue([
      { ...renewalOrder, status: 'Extended' },
    ])
    await user.click(within(screen.getByRole('dialog')).getByRole('button', { name: 'Đã thu đủ tiền' }))

    expect(
      await screen.findByText(/Đã xác nhận thu tiền gia hạn.*Đã cộng nối/i),
    ).toBeInTheDocument()
  })
})
