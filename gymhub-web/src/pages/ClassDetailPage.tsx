import { useState } from 'react'
import { Link, useParams } from 'react-router'
import { ArrowLeft, Calendar, Clock, MapPin, UserCheck, Users } from 'lucide-react'
import { useClassTypeBySlug, useSessions } from '@/features/classes/hooks/use-classes'
import { useAuthStore } from '@/features/auth/store/auth.store'
import { useJoinWaitlist, useLeaveWaitlist, useMyWaitlist } from '@/features/waitlist/hooks/use-waitlist'
import { ApiError } from '@/shared/api/api-error'
import { NotFoundPage } from './NotFoundPage'
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from '@/shared/ui/card'
import { Badge } from '@/shared/ui/badge'
import { Button, buttonVariants } from '@/shared/ui/button'

function formatTimeRange(startsAt: string, endsAt: string): string {
  const start = new Date(startsAt)
  const end = new Date(endsAt)
  if (Number.isNaN(start.getTime()) || Number.isNaN(end.getTime())) {
    return `${startsAt} – ${endsAt}`
  }
  const dateStr = start.toLocaleDateString('vi-VN', {
    weekday: 'short',
    day: '2-digit',
    month: '2-digit',
  })
  const startTime = start.toLocaleTimeString('vi-VN', { hour: '2-digit', minute: '2-digit' })
  const endTime = end.toLocaleTimeString('vi-VN', { hour: '2-digit', minute: '2-digit' })
  return `${dateStr} · ${startTime} – ${endTime}`
}

export function ClassDetailPage() {
  const { slug } = useParams<{ slug: string }>()
  const user = useAuthStore((s) => s.user)
  const isMember = user?.role === 'Member'
  const { data: classType, isLoading } = useClassTypeBySlug(slug)
  const { data: sessionsData } = useSessions(slug ? { type: slug } : {})
  const { data: myWaitlist = [] } = useMyWaitlist(isMember)
  const joinWaitlist = useJoinWaitlist()
  const leaveWaitlist = useLeaveWaitlist()
  const [waitlistFeedback, setWaitlistFeedback] = useState<{ sessionId: string; text: string; isError: boolean } | null>(null)

  const handleJoinWaitlist = async (sessionId: string) => {
    setWaitlistFeedback(null)
    try {
      const res = await joinWaitlist.mutateAsync(sessionId)
      setWaitlistFeedback({ sessionId, text: res.message, isError: false })
    } catch (err) {
      const message = err instanceof ApiError ? err.message : 'Không thể vào hàng chờ lúc này.'
      setWaitlistFeedback({ sessionId, text: message, isError: true })
    }
  }

  const handleLeaveWaitlist = async (sessionId: string) => {
    setWaitlistFeedback(null)
    try {
      const res = await leaveWaitlist.mutateAsync(sessionId)
      setWaitlistFeedback({ sessionId, text: res.message, isError: false })
    } catch (err) {
      const message = err instanceof ApiError ? err.message : 'Không thể rời hàng chờ lúc này.'
      setWaitlistFeedback({ sessionId, text: message, isError: true })
    }
  }

  if (isLoading) {
    return <Card className="h-64 animate-pulse bg-muted/40" />
  }

  // Quan trọng (IN4529): slug sai hoặc không tồn tại → hiển thị trang 404 thay vì crash/trắng trang
  if (!classType) {
    return (
      <NotFoundPage
        title="404 — Không tìm thấy lớp học này"
        description={`Đường dẫn "/lop-hoc/${slug ?? ''}" không khớp với bất kỳ lớp học nào trên GymHub.`}
      />
    )
  }

  const upcomingSessions = sessionsData?.items ?? []

  return (
    <div className="space-y-6">
      <Link to="/lop-hoc" className={buttonVariants({ variant: 'ghost', size: 'sm' })}>
        <ArrowLeft className="size-4" />
        Quay lại danh sách lớp
      </Link>

      <Card>
        <CardHeader>
          <div className="mb-2 flex flex-wrap items-center gap-2">
            <Badge>{classType.level}</Badge>
            <Badge variant="outline" className="font-mono">
              /lop-hoc/{classType.slug}
            </Badge>
          </div>
          <CardTitle className="text-2xl">{classType.name}</CardTitle>
          <CardDescription className="text-base">{classType.description}</CardDescription>
        </CardHeader>
        <CardContent className="space-y-4">
          <div className="grid gap-3 sm:grid-cols-3">
            <div className="rounded-lg border bg-muted/40 p-3 text-sm">
              <div className="flex items-center gap-1.5 text-muted-foreground">
                <UserCheck className="size-4" /> Huấn luyện viên
              </div>
              <p className="mt-1 font-semibold">{classType.trainerName}</p>
            </div>
            <div className="rounded-lg border bg-muted/40 p-3 text-sm">
              <div className="flex items-center gap-1.5 text-muted-foreground">
                <Clock className="size-4" /> Thời lượng
              </div>
              <p className="mt-1 font-semibold">{classType.durationMin} phút / buổi</p>
            </div>
            <div className="rounded-lg border bg-muted/40 p-3 text-sm">
              <div className="flex items-center gap-1.5 text-muted-foreground">
                <Users className="size-4" /> Sức chứa tối đa
              </div>
              <p className="mt-1 font-semibold">{classType.capacity} học viên</p>
            </div>
          </div>

          <div className="space-y-3 pt-2">
            <h2 className="text-base font-semibold">Các buổi tập sắp diễn ra</h2>
            {upcomingSessions.length === 0 ? (
              <div className="rounded-xl border p-4 text-sm text-muted-foreground">
                Chưa có buổi học cụ thể nào được xếp lịch cho lớp này.
              </div>
            ) : (
              <div className="space-y-2.5">
                {upcomingSessions.map((session) => {
                  const isFull = session.bookedCount >= session.capacity
                  const waitlistEntry = myWaitlist.find((w) => w.sessionId === session.id)
                  const sessionNotice =
                    waitlistFeedback?.sessionId === session.id ? waitlistFeedback : null
                  return (
                    <div
                      key={session.id}
                      className="space-y-2 rounded-xl border p-4"
                    >
                      <div className="flex flex-col items-start justify-between gap-3 sm:flex-row sm:items-center">
                        <div className="space-y-1 text-sm">
                          <div className="flex flex-wrap items-center gap-2 font-medium">
                            <Calendar className="size-4 text-primary" />
                            <span>{formatTimeRange(session.startsAt, session.endsAt)}</span>
                            <Badge variant={isFull ? 'destructive' : 'secondary'}>
                              {session.bookedCount}/{session.capacity} chỗ{isFull ? ' · Đã đầy' : ''}
                            </Badge>
                            {waitlistEntry && (
                              <Badge variant="outline">
                                Hàng chờ #{waitlistEntry.position}/{waitlistEntry.totalWaiting}
                              </Badge>
                            )}
                          </div>
                          <div className="flex flex-wrap items-center gap-3 text-xs text-muted-foreground">
                            <span className="inline-flex items-center gap-1">
                              <UserCheck className="size-3.5" />
                              {session.trainerName}
                            </span>
                            <span className="inline-flex items-center gap-1">
                              <MapPin className="size-3.5" />
                              {session.room}
                            </span>
                          </div>
                        </div>
                        {isMember && isFull ? (
                          waitlistEntry ? (
                            <Button
                              variant="outline"
                              size="sm"
                              disabled={leaveWaitlist.isPending}
                              onClick={() => void handleLeaveWaitlist(session.id)}
                            >
                              {leaveWaitlist.isPending ? 'Đang xử lý...' : 'Rời hàng chờ'}
                            </Button>
                          ) : (
                            <Button
                              variant="secondary"
                              size="sm"
                              disabled={joinWaitlist.isPending}
                              onClick={() => void handleJoinWaitlist(session.id)}
                            >
                              {joinWaitlist.isPending ? 'Đang xử lý...' : 'Vào hàng chờ'}
                            </Button>
                          )
                        ) : (
                          <Link
                            to={isMember ? '/member/schedule' : '/login'}
                            className={buttonVariants({
                              variant: isFull ? 'outline' : 'default',
                              size: 'sm',
                            })}
                          >
                            {isMember
                              ? 'Đến trang đặt chỗ'
                              : 'Đăng nhập để đặt chỗ'}
                          </Link>
                        )}
                      </div>
                      {sessionNotice && (
                        <p
                          className={`text-xs ${
                            sessionNotice.isError ? 'text-destructive' : 'text-emerald-700'
                          }`}
                        >
                          {sessionNotice.text}
                        </p>
                      )}
                    </div>
                  )
                })}
              </div>
            )}
          </div>
        </CardContent>
      </Card>
    </div>
  )
}
