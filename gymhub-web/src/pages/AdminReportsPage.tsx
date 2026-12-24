import { useState } from 'react'
import { BarChart3, CheckCircle2, Clock, Mail, RefreshCw, Send, Users } from 'lucide-react'
import {
  useAttendanceReport,
  useNotificationLogs,
  useSendTestNotification,
} from '@/features/reports/hooks/use-reports'
import { ApiError } from '@/shared/api/api-error'
import { Badge } from '@/shared/ui/badge'
import { Button } from '@/shared/ui/button'
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from '@/shared/ui/card'

function formatDateTime(value: string): string {
  const d = new Date(value)
  if (Number.isNaN(d.getTime())) return value
  return d.toLocaleString('vi-VN', {
    day: '2-digit',
    month: '2-digit',
    hour: '2-digit',
    minute: '2-digit',
    second: '2-digit',
  })
}

export function AdminReportsPage() {
  const { data: report, isLoading, isError, error, refetch } = useAttendanceReport()
  const { data: logs = [], isLoading: logsLoading, refetch: refetchLogs } = useNotificationLogs()
  const sendTestMutation = useSendTestNotification()
  const [feedback, setFeedback] = useState<string | null>(null)

  const handleSendTest = async () => {
    setFeedback(null)
    try {
      const res = await sendTestMutation.mutateAsync({
        memberName: 'Nguyễn Văn An',
        memberEmail: 'an.nguyen@gymhub.vn',
        classTypeName: 'Yoga cơ bản',
        room: 'Studio A',
      })
      setFeedback(`${res.message} (EventId: ${res.eventId.slice(0, 8)}…)`)
    } catch (err) {
      const message = err instanceof ApiError ? err.message : 'Không thể gửi sự kiện mẫu.'
      setFeedback(message)
    }
  }

  return (
    <div className="space-y-6">
      <div className="flex flex-col gap-3 sm:flex-row sm:items-center sm:justify-between">
        <div>
          <Badge variant="outline" className="mb-2">
            Mốc 3 · Admin · Báo cáo &amp; Email Worker
          </Badge>
          <h1 className="text-2xl font-bold tracking-tight">Báo cáo Lấp đầy &amp; Chuyên cần</h1>
          <p className="mt-1 text-sm text-muted-foreground">
            Tổng hợp tỉ lệ lấp đầy lớp học từ PostgreSQL và theo dõi nhật ký sự kiện Kafka / Email Worker.
          </p>
        </div>
        <Button variant="outline" size="sm" onClick={() => { void refetch(); void refetchLogs() }}>
          <RefreshCw className="size-4" />
          Làm mới dữ liệu
        </Button>
      </div>

      {isLoading ? (
        <div className="grid gap-4 sm:grid-cols-2 lg:grid-cols-4">
          {[1, 2, 3, 4].map((idx) => (
            <Card key={idx} className="h-28 animate-pulse bg-muted/40" />
          ))}
        </div>
      ) : isError ? (
        <Card className="border-destructive/50">
          <CardHeader>
            <CardTitle className="text-destructive">Không tải được báo cáo</CardTitle>
            <CardDescription>
              {error instanceof ApiError
                ? error.message
                : 'Không thể kết nối máy chủ báo cáo. Hãy kiểm tra Backend API đang chạy.'}
            </CardDescription>
          </CardHeader>
          <CardContent>
            <Button variant="outline" size="sm" onClick={() => void refetch()}>
              Thử lại
            </Button>
          </CardContent>
        </Card>
      ) : !report ? null : (
        <>
          <div className="grid gap-4 sm:grid-cols-2 lg:grid-cols-4">
            <Card>
              <CardHeader className="pb-2">
                <CardDescription className="flex items-center gap-1.5">
                  <BarChart3 className="size-4 text-primary" /> Tổng buổi học
                </CardDescription>
                <CardTitle className="text-2xl">{report.totalSessions}</CardTitle>
              </CardHeader>
              <CardContent className="text-xs text-muted-foreground">
                Tổng sức chứa: {report.totalCapacity} chỗ
              </CardContent>
            </Card>

            <Card>
              <CardHeader className="pb-2">
                <CardDescription className="flex items-center gap-1.5">
                  <CheckCircle2 className="size-4 text-emerald-600" /> Tỉ lệ lấp đầy
                </CardDescription>
                <CardTitle className="text-2xl">{report.overallFillRate}%</CardTitle>
              </CardHeader>
              <CardContent className="text-xs text-muted-foreground">
                Booked: {report.totalBooked} · Checked-in: {report.totalCheckedIn}
              </CardContent>
            </Card>

            <Card>
              <CardHeader className="pb-2">
                <CardDescription className="flex items-center gap-1.5">
                  <Clock className="size-4 text-amber-600" /> Đang trong hàng chờ
                </CardDescription>
                <CardTitle className="text-2xl">{report.totalWaitlisted}</CardTitle>
              </CardHeader>
              <CardContent className="text-xs text-muted-foreground">
                Tự động đôn chỗ FIFO khi có người huỷ
              </CardContent>
            </Card>

            <Card>
              <CardHeader className="pb-2">
                <CardDescription className="flex items-center gap-1.5">
                  <Users className="size-4 text-rose-600" /> Vắng mặt (NoShow)
                </CardDescription>
                <CardTitle className="text-2xl">{report.totalNoShow}</CardTitle>
              </CardHeader>
              <CardContent className="text-xs text-muted-foreground">
                3 lần / 30 ngày sẽ khoá đặt 7 ngày (QT5)
              </CardContent>
            </Card>
          </div>

          <Card>
            <CardHeader>
              <CardTitle>Chi tiết chuyên cần theo loại lớp</CardTitle>
              <CardDescription>
                Nguồn dữ liệu: <code>GET /api/admin/reports/attendance</code>
              </CardDescription>
            </CardHeader>
            <CardContent>
              {report.items.length === 0 ? (
                <div className="rounded-lg border border-dashed p-6 text-center text-sm text-muted-foreground">
                  Chưa có dữ liệu buổi tập nào để thống kê.
                </div>
              ) : (
                <div className="overflow-x-auto">
                  <table className="w-full min-w-[640px] border-collapse text-left text-sm">
                    <thead>
                      <tr className="border-b text-xs uppercase text-muted-foreground">
                        <th className="py-2.5 pr-4 font-medium">Loại lớp</th>
                        <th className="px-3 py-2.5 text-right font-medium">Số buổi</th>
                        <th className="px-3 py-2.5 text-right font-medium">Sức chứa</th>
                        <th className="px-3 py-2.5 text-right font-medium">Booked</th>
                        <th className="px-3 py-2.5 text-right font-medium">Waitlist</th>
                        <th className="px-3 py-2.5 text-right font-medium">Check-in</th>
                        <th className="px-3 py-2.5 text-right font-medium">Vắng</th>
                        <th className="py-2.5 pl-4 font-medium">Tỉ lệ lấp đầy</th>
                      </tr>
                    </thead>
                    <tbody className="divide-y">
                      {report.items.map((item) => (
                        <tr key={item.classTypeId} className="hover:bg-muted/30">
                          <td className="py-3 pr-4">
                            <div className="font-medium">{item.classType}</div>
                            <div className="font-mono text-xs text-muted-foreground">/{item.classTypeSlug}</div>
                          </td>
                          <td className="px-3 py-3 text-right">{item.totalSessions}</td>
                          <td className="px-3 py-3 text-right">{item.totalCapacity}</td>
                          <td className="px-3 py-3 text-right font-medium">{item.booked}</td>
                          <td className="px-3 py-3 text-right">
                            <Badge variant={item.waitlisted > 0 ? 'secondary' : 'outline'}>
                              {item.waitlisted}
                            </Badge>
                          </td>
                          <td className="px-3 py-3 text-right text-emerald-700">{item.checkedIn}</td>
                          <td className="px-3 py-3 text-right text-rose-700">{item.noShow}</td>
                          <td className="py-3 pl-4">
                            <div className="flex items-center gap-2">
                              <div className="h-2 w-24 overflow-hidden rounded-full bg-muted">
                                <div
                                  className="h-full rounded-full bg-primary transition-all"
                                  style={{ width: `${Math.min(100, item.fillRate)}%` }}
                                />
                              </div>
                              <span className="w-12 text-right font-medium">{item.fillRate}%</span>
                            </div>
                          </td>
                        </tr>
                      ))}
                    </tbody>
                  </table>
                </div>
              )}
            </CardContent>
          </Card>
        </>
      )}

      <Card>
        <CardHeader className="flex flex-col gap-3 sm:flex-row sm:items-center sm:justify-between">
          <div>
            <CardTitle className="flex items-center gap-2">
              <Mail className="size-5 text-primary" />
              Nhật ký Sự kiện Kafka &amp; Email Worker
            </CardTitle>
            <CardDescription>
              Đối chiếu người được đôn từ hàng chờ với email đã gửi (chống gửi trùng bằng EventId).
            </CardDescription>
          </div>
          <Button
            size="sm"
            onClick={() => void handleSendTest()}
            disabled={sendTestMutation.isPending}
          >
            <Send className="size-4" />
            {sendTestMutation.isPending ? 'Đang đẩy sự kiện...' : 'Bắn sự kiện mẫu Kafka'}
          </Button>
        </CardHeader>
        <CardContent className="space-y-3">
          {feedback && (
            <div className="rounded-lg border bg-muted/40 px-3 py-2 text-xs text-foreground">
              {feedback}
            </div>
          )}

          {logsLoading ? (
            <div className="h-24 animate-pulse rounded-lg bg-muted/40" />
          ) : logs.length === 0 ? (
            <div className="rounded-lg border border-dashed p-5 text-center text-sm text-muted-foreground">
              Chưa có email nào được Worker xử lý trong phiên này. Bấm &ldquo;Bắn sự kiện mẫu Kafka&rdquo; để kiểm thử luồng bất đồng bộ.
            </div>
          ) : (
            <div className="space-y-2.5">
              {logs.map((log) => (
                <div
                  key={log.eventId}
                  className="flex flex-col gap-1.5 rounded-lg border p-3 text-sm sm:flex-row sm:items-center sm:justify-between"
                >
                  <div className="space-y-0.5">
                    <div className="flex flex-wrap items-center gap-2">
                      <Badge variant="secondary">{log.eventType}</Badge>
                      <span className="font-medium">{log.subject}</span>
                    </div>
                    <p className="text-xs text-muted-foreground">
                      Người nhận: <span className="font-medium text-foreground">{log.recipientName}</span> ({log.recipientEmail}) · EventId:{' '}
                      <code className="font-mono">{log.eventId.slice(0, 8)}</code>
                    </p>
                  </div>
                  <div className="flex shrink-0 items-center gap-2 text-xs text-muted-foreground">
                    <Badge variant="outline">{log.transport}</Badge>
                    <span>{formatDateTime(log.processedAt)}</span>
                  </div>
                </div>
              ))}
            </div>
          )}
        </CardContent>
      </Card>
    </div>
  )
}
