import { describe, expect, it, vi, beforeEach } from 'vitest'
import { render, screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { AdminReportsPage } from '@/pages/AdminReportsPage'
import { reportsApi } from '@/features/reports/api/reports.api'

vi.mock('@/features/reports/api/reports.api', () => ({
  reportsApi: {
    getAttendanceReport: vi.fn(),
    getNotificationLogs: vi.fn(),
    sendTestNotification: vi.fn(),
  },
}))

function renderWithQueryClient() {
  const client = new QueryClient({
    defaultOptions: { queries: { retry: false } },
  })
  return render(
    <QueryClientProvider client={client}>
      <AdminReportsPage />
    </QueryClientProvider>,
  )
}

describe('AdminReportsPage (Mốc 3 · Báo cáo & Email Worker)', () => {
  beforeEach(() => {
    vi.clearAllMocks()
  })

  it('hiển thị bảng báo cáo lấp đầy và cho phép bắn sự kiện mẫu Kafka', async () => {
    vi.mocked(reportsApi.getAttendanceReport).mockResolvedValue({
      totalSessions: 5,
      totalCapacity: 50,
      totalBooked: 20,
      totalWaitlisted: 3,
      totalCheckedIn: 15,
      totalNoShow: 2,
      overallFillRate: 70.0,
      items: [
        {
          classTypeId: 'ct-1',
          classType: 'Yoga cơ bản',
          classTypeSlug: 'yoga-co-ban',
          totalSessions: 5,
          totalCapacity: 50,
          booked: 20,
          waitlisted: 3,
          checkedIn: 15,
          noShow: 2,
          cancelled: 1,
          fillRate: 70.0,
        },
      ],
    })
    vi.mocked(reportsApi.getNotificationLogs).mockResolvedValue([])
    vi.mocked(reportsApi.sendTestNotification).mockResolvedValue({
      eventId: '12345678-1111-2222-3333-444444444444',
      message: 'Đã đẩy sự kiện mẫu vào hàng đợi Kafka/Worker.',
    })

    renderWithQueryClient()

    expect(await screen.findByText('Yoga cơ bản')).toBeInTheDocument()
    expect(screen.getAllByText('70%').length).toBeGreaterThan(0)

    const user = userEvent.setup()
    await user.click(screen.getByRole('button', { name: /Bắn sự kiện mẫu Kafka/i }))

    await waitFor(() => {
      expect(reportsApi.sendTestNotification).toHaveBeenCalledTimes(1)
      expect(screen.getByText(/Đã đẩy sự kiện mẫu vào hàng đợi Kafka\/Worker/i)).toBeInTheDocument()
    })
  })
})
