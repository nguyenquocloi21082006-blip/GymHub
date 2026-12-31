import { useRef, useState } from 'react'
import { CreditCard } from 'lucide-react'
import {
  type MembershipStatus,
} from '@/features/memberships/model/membership.schema'
import {
  formatCurrencyVnd,
  formatDateVi,
} from '@/features/memberships/model/demo-memberships.data'
import {
  useAdminMemberships,
  useConfirmMembershipPayment,
} from '@/features/memberships/hooks/use-memberships'
import { ApiError } from '@/shared/api/api-error'
import { Button } from '@/shared/ui/button'
import { Input } from '@/shared/ui/input'
import { Badge } from '@/shared/ui/badge'

function renderStatusBadge(status: MembershipStatus) {
  const labels: Record<MembershipStatus, string> = {
    Active: 'Đang hiệu lực',
    PendingPayment: 'Chờ thu',
    Expired: 'Hết hạn',
    Extended: 'Đã cộng nối',
  }
  const colors: Record<MembershipStatus, string> = {
    Active: 'bg-emerald-100 text-emerald-800',
    PendingPayment: 'bg-amber-100 text-amber-900',
    Expired: 'bg-muted text-muted-foreground',
    Extended: 'bg-sky-100 text-sky-900',
  }
  return <Badge className={colors[status]}>{labels[status]}</Badge>
}

function normalize(value: string) {
  return value.normalize('NFD').replace(/\p{M}/gu, '').toLowerCase().replaceAll('đ', 'd').trim()
}

export function AdminPaymentsPage() {
  const [waiting, setWaiting] = useState(true)
  const [search, setSearch] = useState('')
  const receipt = useRef<HTMLDialogElement>(null)
  const [paymentFeedback, setPaymentFeedback] = useState<{
    type: 'success' | 'error'
    text: string
  } | null>(null)
  const [confirmingId, setConfirmingId] = useState<string | null>(null)

  const { data: memberships = [], isLoading, error: listError, refetch } = useAdminMemberships()
  const confirmPaymentMutation = useConfirmMembershipPayment()

  const handleConfirmPayment = async (membershipId: string) => {
    setPaymentFeedback(null)

    try {
      const confirmed = await confirmPaymentMutation.mutateAsync(membershipId)
      setPaymentFeedback({
        type: 'success',
        text:
          confirmed.status === 'Extended'
            ? `Đã xác nhận thu tiền gia hạn cho ${confirmed.memberName}. Đã cộng nối "${confirmed.planName}" (${formatDateVi(confirmed.startDate)} → ${formatDateVi(confirmed.endDate)}) vào gói đang hiệu lực.`
            : `Đã xác nhận thu tiền cho ${confirmed.memberName}. Gói "${confirmed.planName}" đang hiệu lực (${formatDateVi(confirmed.startDate)} → ${formatDateVi(confirmed.endDate)}).`,
      })
    } catch (err) {
      if (err instanceof ApiError) {
        setPaymentFeedback({ type: 'error', text: err.message })
      } else {
        setPaymentFeedback({ type: 'error', text: 'Không thể xác nhận thanh toán.' })
      }
    } finally {
      receipt.current?.close()
      setConfirmingId(null)
      void refetch()
    }
  }


  const pending = memberships.filter(m => m.status === 'PendingPayment')
  const query = normalize(search)
  const rows = (waiting ? pending : memberships).filter(m => normalize([m.memberName, m.memberEmail, m.planName].join(' ')).includes(query))
  const selected = memberships.find(m => m.id === confirmingId)
  const modalClass = 'fixed inset-0 m-auto max-h-[90dvh] w-[min(94vw,28rem)] overflow-auto rounded-2xl border bg-card p-6 text-foreground shadow-xl backdrop:bg-black/40'
  return <section className="mx-auto max-w-7xl space-y-5">
    <div className="flex flex-wrap items-center justify-between gap-3">
      <h1 className="text-3xl font-bold tracking-tight">Xác nhận thanh toán</h1>
    </div>
    <div className="flex items-center gap-4 rounded-2xl border border-primary/15 bg-primary/10 p-5">
      <CreditCard className="size-11 rounded-xl bg-card p-2 text-primary" />
      <div><p className="text-sm text-muted-foreground">Tổng tiền chờ thu</p>
        <strong className="text-3xl">{isLoading || listError ? '—' : formatCurrencyVnd(pending.reduce((sum,m) => sum + m.finalPrice, 0))}</strong></div>
    </div>
    <div className="flex flex-wrap items-center justify-between gap-3">
      <div className="flex gap-5 border-b">{['Chờ thu tiền','Tất cả gói'].map((label,i) =>
        <button key={label} aria-pressed={waiting === (i === 0)} onClick={() => setWaiting(i === 0)}
          className={'border-b-2 py-2 font-semibold ' + (waiting === (i === 0) ? 'border-primary text-primary' : 'border-transparent text-muted-foreground')}>
          {label}{i === 0 && !isLoading && !listError && ' (' + pending.length + ')'}
        </button>)}</div>
      <Input className="sm:max-w-xs" type="search" aria-label="Tìm hội viên hoặc gói tập" placeholder="Tìm tên, email hoặc gói tập" value={search} onChange={e => setSearch(e.target.value)} />
    </div>
    {paymentFeedback && <p role={paymentFeedback.type === 'error' ? 'alert' : 'status'}>{paymentFeedback.text}</p>}
    {isLoading ? <p>Đang tải danh sách thanh toán…</p> : listError ? <p role="alert">{listError.message} <Button variant="outline" onClick={() => refetch()}>Tải lại</Button></p> :
      <div className="overflow-hidden rounded-2xl border bg-card">
        <table className="w-full text-left text-sm"><thead className="hidden bg-muted text-muted-foreground md:table-header-group">
          <tr>{['Hội viên','Gói đăng ký','Số tiền','Trạng thái',''].map(label => <th className="p-3" key={label}>{label}</th>)}</tr></thead>
          <tbody>{rows.map(m => <tr key={m.id} className="grid gap-2 border-b p-4 last:border-0 md:table-row [&>td]:md:p-3">
            <td><strong>{m.memberName}</strong><small className="block break-all text-muted-foreground">{m.memberEmail}</small></td>
            <td>
              <strong>{m.planName}</strong>
              {m.extendedIntoMembershipId && (
                <small className="block font-medium text-sky-700">
                  Gia hạn cộng nối ({formatDateVi(m.startDate)} → {formatDateVi(m.endDate)})
                </small>
              )}
              <small className="block text-muted-foreground">{new Date(m.createdAt).toLocaleString('vi-VN',{timeZone:'Asia/Ho_Chi_Minh',dateStyle:'short',timeStyle:'short'})}</small>
            </td>
            <td className="whitespace-nowrap font-semibold tabular-nums">{formatCurrencyVnd(m.finalPrice)}</td>
            <td>{renderStatusBadge(m.status)}</td>
            <td>{m.status === 'PendingPayment' && <Button size="sm" onClick={() => { setConfirmingId(m.id); receipt.current?.showModal() }}>Xác nhận thu</Button>}</td>
          </tr>)}</tbody></table>
        {!rows.length && <p className="p-6 text-center text-muted-foreground">{query ? 'Không tìm thấy gói phù hợp.' : waiting ? 'Đã xử lý hết các gói chờ thu.' : 'Chưa có gói đăng ký.'}</p>}
      </div>}
    <dialog ref={receipt} aria-labelledby="receipt-title" className={modalClass} onCancel={e => { if (confirmPaymentMutation.isPending) e.preventDefault() }}>
      <h2 className="text-xl font-semibold" id="receipt-title">Xác nhận đã thu tiền?</h2>
      {selected && <div className="my-4 space-y-1 rounded-xl bg-muted p-4"><strong>{selected.memberName}</strong><small className="block">{selected.memberEmail}</small><p>{selected.planName}</p><b className="text-2xl">{formatCurrencyVnd(selected.finalPrice)}</b></div>}
      <p className="text-sm">
        {selected?.status === 'PendingPayment'
          ? selected.extendedIntoMembershipId
            ? 'Đơn gia hạn cộng nối: số ngày của gói sẽ được cộng trực tiếp vào hạn gói đang hiệu lực của hội viên.'
            : 'Gói sẽ có hiệu lực sau khi bạn xác nhận.'
          : 'Gói này không còn chờ thu tiền.'}
      </p>
      <div className="mt-5 flex justify-end gap-2"><Button autoFocus variant="outline" disabled={confirmPaymentMutation.isPending} onClick={() => receipt.current?.close()}>Quay lại</Button>
        <Button disabled={confirmPaymentMutation.isPending || selected?.status !== 'PendingPayment'} onClick={() => selected && handleConfirmPayment(selected.id)}>{confirmPaymentMutation.isPending ? 'Đang xác nhận…' : 'Đã thu đủ tiền'}</Button></div>
    </dialog>
  </section>
}
