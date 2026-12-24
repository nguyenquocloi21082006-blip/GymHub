import { useEffect } from 'react'
import { BrowserRouter, Route, Routes } from 'react-router'
import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { setupInterceptors } from '@/shared/api/interceptors'
import { useAuthStore } from '@/features/auth/store/auth.store'
import { ProtectedRoute } from '@/features/auth/components/ProtectedRoute'
import { PublicLayout } from '@/shared/layouts/PublicLayout'
import { RoleLayout } from '@/shared/layouts/RoleLayout'
import { HomePage } from '@/pages/HomePage'
import { ClassesPage } from '@/pages/ClassesPage'
import { ClassDetailPage } from '@/pages/ClassDetailPage'
import { LoginPage } from '@/pages/LoginPage'
import { RegisterPage } from '@/pages/RegisterPage'
import { AdminSessionsPage } from '@/pages/AdminSessionsPage'
import { AdminReportsPage } from '@/pages/AdminReportsPage'
import { TrainerSchedulePage } from '@/pages/TrainerSchedulePage'
import { RoleSectionPage } from '@/pages/RoleSectionPage'
import { NotFoundPage } from '@/pages/NotFoundPage'

const queryClient = new QueryClient({
  defaultOptions: {
    queries: {
      retry: 1,
      staleTime: 30_000,
    },
  },
})

export function App() {
  useEffect(() => {
    return setupInterceptors({
      getAccessToken: () => useAuthStore.getState().accessToken,
      setAccessToken: (token) => useAuthStore.getState().setAccessToken(token),
      onLogout: () => useAuthStore.getState().logout(),
    })
  }, [])

  return (
    <QueryClientProvider client={queryClient}>
      <BrowserRouter>
        <Routes>
          {/* Khu vực công khai & xác thực */}
          <Route element={<PublicLayout />}>
            <Route index element={<HomePage />} />
            <Route path="/lop-hoc" element={<ClassesPage />} />
            <Route path="/lop-hoc/:slug" element={<ClassDetailPage />} />
            <Route path="/login" element={<LoginPage />} />
            <Route path="/register" element={<RegisterPage />} />
            <Route path="*" element={<NotFoundPage />} />
          </Route>

          {/* Khu vực Member */}
          <Route
            path="/member"
            element={
              <ProtectedRoute allowedRoles={['Member']}>
                <RoleLayout role="Member" />
              </ProtectedRoute>
            }
          >
            <Route
              index
              element={
                <RoleSectionPage
                  milestone="Mốc 2–3 · Member"
                  title="Tổng quan hội viên"
                  description="Hiển thị trạng thái gói tập hiện tại, buổi sắp tới và cảnh báo khoá đặt lớp (QT5)."
                  endpoints={['GET /api/me/memberships', 'GET /api/me/bookings']}
                  checklist={[
                    'Hiển thị gói đang Active và ngày hết hạn',
                    'Hiện cảnh báo rõ ràng nếu tài khoản bị khoá 7 ngày do vắng 3 lần/30 ngày',
                  ]}
                />
              }
            />
            <Route
              path="schedule"
              element={
                <RoleSectionPage
                  milestone="Mốc 2–3 · Member"
                  title="Lịch lớp & Đặt chỗ"
                  description="Đặt buổi tập cụ thể, xử lý lớp đầy (409 → chọn vào hàng chờ), chặn trùng giờ và hết gói."
                  endpoints={[
                    'GET /api/sessions?from=&to=&type=&trainer=&page=',
                    'POST /api/sessions/{id}/bookings',
                  ]}
                  checklist={[
                    'Lọc buổi tập đồng bộ lên URL searchParams',
                    'Lớp đầy (409) hiển thị lựa chọn Vào hàng chờ',
                    'Hiển thị rõ lỗi 403 (hết gói / bị khoá) và 409 (trùng giờ)',
                  ]}
                />
              }
            />
            <Route
              path="qr"
              element={
                <RoleSectionPage
                  milestone="Mốc 4 · Người A"
                  title="Mã QR Check-in Động 60 giây"
                  description="Gọi API lấy token ngẫu nhiên (Redis TTL 60s), vẽ QR kèm đếm ngược và tự làm mới."
                  endpoints={['GET /api/me/entry-qr']}
                  checklist={[
                    'Đếm ngược 60 giây bằng useEffect + setInterval và cleanup đúng cách',
                    'Hết 60 giây tự động gọi lại GET /api/me/entry-qr để đổi mã mới',
                  ]}
                />
              }
            />
            <Route
              path="memberships"
              element={
                <RoleSectionPage
                  milestone="Mốc 2–3 · Member"
                  title="Gói tập & Lịch sử đăng ký"
                  description="Mua gói tập mới (PendingPayment) và huỷ lượt đặt trước giờ học ≥ 2 tiếng (QT4)."
                  endpoints={[
                    'POST /api/memberships',
                    'GET /api/me/memberships',
                    'GET /api/me/bookings',
                    'POST /api/bookings/{id}/cancel',
                  ]}
                  checklist={[
                    'Mua gói tạo trạng thái PendingPayment chờ Admin duyệt',
                    'Huỷ dưới 2 tiếng hiển thị rõ lỗi 400 từ API',
                  ]}
                />
              }
            />
          </Route>

          {/* Khu vực Trainer */}
          <Route
            path="/trainer"
            element={
              <ProtectedRoute allowedRoles={['Trainer']}>
                <RoleLayout role="Trainer" />
              </ProtectedRoute>
            }
          >
            <Route path="schedule" element={<TrainerSchedulePage />} />
          </Route>

          {/* Khu vực Admin */}
          <Route
            path="/admin"
            element={
              <ProtectedRoute allowedRoles={['Admin']}>
                <RoleLayout role="Admin" />
              </ProtectedRoute>
            }
          >
            <Route
              path="checkin"
              element={
                <RoleSectionPage
                  milestone="Mốc 4 · Admin / Lễ tân"
                  title="Quét QR Check-in tại quầy"
                  description="Xác thực mã QR 1 lần qua Redis GETDEL và kiểm tra cửa sổ ±15 phút (QT6)."
                  endpoints={['POST /api/check-ins']}
                  checklist={[
                    'Mã hợp lệ hiển thị thông tin hội viên và trạng thái điểm danh lớp',
                    'Mã đã dùng hoặc quá 60s hiển thị rõ lỗi 410',
                  ]}
                />
              }
            />
            <Route
              path="payments"
              element={
                <RoleSectionPage
                  milestone="Mốc 2 · Admin"
                  title="Xác nhận thanh toán gói tập"
                  description="Duyệt các yêu cầu mua gói PendingPayment sang Active."
                  endpoints={['POST /api/memberships/{id}/confirm-payment']}
                  checklist={[
                    'Bấm xác nhận chuyển trạng thái từ PendingPayment sang Active',
                    'Không cần F5 để thấy trạng thái cập nhật (invalidateQueries)',
                  ]}
                />
              }
            />
            <Route path="sessions" element={<AdminSessionsPage />} />
            <Route path="reports" element={<AdminReportsPage />} />
          </Route>
        </Routes>
      </BrowserRouter>
    </QueryClientProvider>
  )
}
