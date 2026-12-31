import { useState } from 'react'
import { Link } from 'react-router'
import { AlertTriangle, Calendar, CheckCircle2, Clock, CreditCard, ShieldCheck } from 'lucide-react'
import { useAuthStore } from '@/features/auth/store/auth.store'
import { useMyMemberships } from '@/features/memberships/hooks/use-memberships'
import {
  formatCurrencyVnd,
  formatDateVi,
} from '@/features/memberships/model/demo-memberships.data'
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from '@/shared/ui/card'
import { Badge } from '@/shared/ui/badge'
import { buttonVariants } from '@/shared/ui/button'
import { Alert } from '@/shared/ui/alert'
import { cn } from '@/shared/lib/utils'

export function MemberOverviewPage() {
  const user = useAuthStore((s) => s.user)
  const { data: memberships = [], isLoading } = useMyMemberships()
  const [renderedAtMs] = useState(() => Date.now())

  const activeMembership = memberships.find((m) => m.status === 'Active')
  const hasExtendedRenewal = Boolean(
    activeMembership &&
      memberships.some(
        (m) => m.status === 'Extended' && m.extendedIntoMembershipId === activeMembership.id,
      ),
  )
  const pendingCount = memberships.filter((m) => m.status === 'PendingPayment').length

  const isLocked =
    Boolean(user?.bookingLockedUntil) &&
    new Date(user?.bookingLockedUntil ?? '').getTime() > renderedAtMs

  return (
    <div className="space-y-6">
      <div>
        <h1 className="text-2xl font-bold tracking-tight">
          Xin chào, {user?.fullName ?? 'Hội viên'}
        </h1>
        <p className="mt-1 text-sm text-muted-foreground">
          Theo dõi trạng thái gói tập <code>Active</code> và thời hạn hiệu lực để đủ quyền đặt lớp
          theo quy tắc <strong>QT1</strong>.
        </p>
      </div>

      {isLocked && user?.bookingLockedUntil && (
        <Alert variant="destructive">
          <AlertTriangle className="size-4" />
          <div>
            Tài khoản đang bị tạm khoá quyền đặt lớp đến{' '}
            <strong>{new Date(user.bookingLockedUntil).toLocaleString('vi-VN')}</strong> do vắng
            mặt 3 lần trong 30 ngày (<strong>QT5</strong>).
          </div>
        </Alert>
      )}

      <div className="grid gap-6 md:grid-cols-2">
        <Card>
          <CardHeader>
            <div className="flex items-center justify-between gap-2">
              <CardTitle className="text-lg">Quyền đặt lớp hiện tại (QT1)</CardTitle>
              {activeMembership ? (
                <Badge className="bg-emerald-600 text-white hover:bg-emerald-600">
                  <CheckCircle2 className="mr-1 size-3.5" />
                  Đang Active
                </Badge>
              ) : (
                <Badge variant="outline">Chưa có gói Active</Badge>
              )}
            </div>
            <CardDescription>GET /api/me/memberships</CardDescription>
          </CardHeader>
          <CardContent className="space-y-4">
            {isLoading ? (
              <div className="h-24 animate-pulse rounded-lg bg-muted/50" />
            ) : activeMembership ? (
              <div className="space-y-2 rounded-xl border bg-muted/30 p-4">
                <div className="flex items-center justify-between gap-2">
                  <span className="font-semibold text-foreground">
                    {activeMembership.planName}
                  </span>
                  <span className="text-sm font-medium text-primary">
                    {formatCurrencyVnd(activeMembership.finalPrice)}
                  </span>
                </div>
                <p className="text-xs text-muted-foreground">
                  Hiệu lực từ <strong>{formatDateVi(activeMembership.startDate)}</strong> đến hết{' '}
                  <strong>{formatDateVi(activeMembership.endDate)}</strong>.
                </p>
                {hasExtendedRenewal && (
                  <p className="text-xs font-medium text-sky-700">
                    Đã gia hạn cộng nối 1 lần · Tổng thời hạn {activeMembership.durationDays} ngày.
                  </p>
                )}
                <p className="flex items-center gap-1.5 text-xs text-emerald-700">
                  <ShieldCheck className="size-4 shrink-0" />
                  Bạn đủ điều kiện đặt các buổi tập diễn ra không quá ngày{' '}
                  {formatDateVi(activeMembership.endDate)}.
                </p>
              </div>
            ) : (
              <div className="rounded-xl border border-dashed p-4 text-sm text-muted-foreground">
                Bạn chưa có gói tập nào ở trạng thái <code>Active</code>. Vui lòng đăng ký mua gói
                và chờ Quản trị viên xác nhận thu tiền để mở quyền đặt lớp.
              </div>
            )}

            {pendingCount > 0 && (
              <div className="flex items-center gap-2 rounded-lg border border-amber-300 bg-amber-50 px-3 py-2 text-xs text-amber-900">
                <Clock className="size-4 shrink-0" />
                <span>
                  Bạn đang có <strong>{pendingCount}</strong> đơn mua gói ở trạng thái{' '}
                  <code>PendingPayment</code> chờ Admin xác nhận thu tiền.
                </span>
              </div>
            )}

            <div className="flex flex-wrap gap-3 pt-1">
              <Link to="/member/memberships" className={cn(buttonVariants({ size: 'sm' }))}>
                <CreditCard className="size-4" />
                Quản lý & Mua gói tập
              </Link>
              <Link
                to="/lop-hoc"
                className={cn(buttonVariants({ variant: 'outline', size: 'sm' }))}
              >
                <Calendar className="size-4" />
                Xem lịch lớp công khai
              </Link>
            </div>
          </CardContent>
        </Card>

        <Card>
          <CardHeader>
            <CardTitle className="text-lg">Hướng dẫn kiểm thử Mốc 2 → Mốc 3</CardTitle>
            <CardDescription>Điểm bàn giao giữa Người A và Người B</CardDescription>
          </CardHeader>
          <CardContent>
            <ol className="list-decimal space-y-2 pl-4 text-sm text-muted-foreground">
              <li>
                Vào mục <strong>Gói tập &amp; Lịch sử</strong> để chọn loại gói (có thể nhập mã{' '}
                <code>SINHVIEN</code> giảm 20%).
              </li>
              <li>
                Sau khi bấm mua, hợp đồng mới mang trạng thái <code>PendingPayment</code>.
              </li>
              <li>
                Đăng nhập tài khoản <strong>Admin</strong> tại <code>/admin/payments</code>, bấm{' '}
                <strong>Xác nhận đã thu</strong> để chuyển gói sang <code>Active</code>.
              </li>
              <li>
                Đối chiếu ngày hết hạn của gói với ngày diễn ra buổi tập của Người B khi thử đặt
                lớp ở Mốc 3.
              </li>
            </ol>
          </CardContent>
        </Card>
      </div>
    </div>
  )
}
