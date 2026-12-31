import { useRef, useState } from 'react'
import { Button } from '@/shared/ui/button'
import { Input } from '@/shared/ui/input'
import {
  addInclusiveDaysIso,
  formatCurrencyVnd,
  formatDateVi,
  nextDayIso,
} from '@/features/memberships/model/demo-memberships.data'
import type { MembershipPlan, MembershipStatus } from '@/features/memberships/model/membership.schema'
import { useMembershipPlans, useMyMemberships, usePurchaseMembership } from '@/features/memberships/hooks/use-memberships'

const labels: Record<MembershipStatus, string> = {
  Active: 'Đang hiệu lực',
  PendingPayment: 'Chờ thanh toán',
  Expired: 'Hết hạn',
  Extended: 'Đã cộng nối',
}

export function MemberMembershipsPage() {
  const plans = useMembershipPlans(false)
  const mine = useMyMemberships(false)
  const purchase = usePurchaseMembership()
  const [history, setHistory] = useState(false)
  const [plan, setPlan] = useState<MembershipPlan>()
  const [promo, setPromo] = useState('')
  const [notice, setNotice] = useState('')
  const dialog = useRef<HTMLDialogElement>(null)
  const records = [...(mine.data ?? [])].sort((a,b) => b.createdAt.localeCompare(a.createdAt))
  const active = records.filter(m => m.status === 'Active')
  const primaryActive = active[0]
  const pendingOrder = records.find(m => m.status === 'PendingPayment')
  const extensionRecord = primaryActive
    ? records.find(m => m.status === 'Extended' && m.extendedIntoMembershipId === primaryActive.id)
    : undefined
  const canRenew = Boolean(primaryActive && !pendingOrder && !extensionRecord)
  const purchaseBlockedReason = pendingOrder
    ? 'Bạn đang có 1 đơn đăng ký chờ thanh toán tại quầy. Không thể mua cùng lúc 2 gói cho đến khi đơn hiện tại được xử lý.'
    : primaryActive && extensionRecord
      ? `Gói hiện tại của bạn đã được gia hạn cộng nối 1 lần (hiệu lực đến hết ${formatDateVi(primaryActive.endDate)}). Vui lòng đợi gói hiện tại hết hạn để đăng ký gói mới.`
      : null
  const projectedStart = canRenew && primaryActive ? nextDayIso(primaryActive.endDate) : null
  const projectedEnd = projectedStart && plan ? addInclusiveDaysIso(projectedStart, plan.durationDays) : null
  const code = promo.trim().toUpperCase()
  const discount = code === 'SINHVIEN'
  const heading = 'mb-3 text-xl font-semibold'
  const card = 'rounded-2xl border bg-card p-5'
  function selectPlan(value: MembershipPlan) {
    if (purchaseBlockedReason) return
    purchase.reset()
    setNotice('')
    setPlan(value)
    setPromo('')
    dialog.current?.showModal()
  }
  function submit() {
    if (!plan || purchase.isPending) return
    purchase.mutate({ planId: plan.id, promoCode: code }, {
      onSuccess: created => {
        dialog.current?.close()
        setHistory(true)
        setNotice(
          created.extendedIntoMembershipId
            ? 'Đã tạo đơn gia hạn cộng nối ' + created.planName + ' · ' + formatCurrencyVnd(created.finalPrice) + ' (dự kiến ' + formatDateVi(created.startDate) + ' – ' + formatDateVi(created.endDate) + '). Vui lòng thanh toán tại quầy.'
            : 'Đã đăng ký ' + created.planName + ' · ' + formatCurrencyVnd(created.finalPrice) + '. Vui lòng thanh toán tại quầy.',
        )
      },
    })
  }
  return <section className="mx-auto max-w-6xl space-y-6">
    <h1 className="text-3xl font-bold tracking-tight">Gói tập &amp; lịch sử</h1>
    <div className="flex gap-6 border-b">{['Gói tập','Lịch sử đăng ký'].map((label,i) =>
      <button key={label} aria-pressed={history === Boolean(i)} onClick={() => setHistory(Boolean(i))}
        className={'border-b-2 py-2 font-semibold ' + (history === Boolean(i) ? 'border-primary text-primary' : 'border-transparent text-muted-foreground')}>{label}</button>)}</div>
    {notice && <p role="status" className="rounded-lg bg-muted p-3">{notice}</p>}
    {mine.error && <p role="alert">{mine.error.message} <Button variant="outline" onClick={() => mine.refetch()}>Tải lại gói của tôi</Button></p>}
    {mine.isLoading && <p>Đang tải gói của bạn…</p>}
    {history ? <section><h2 className={heading}>Lịch sử đăng ký</h2>
      {mine.isSuccess && !records.length && <p>Bạn chưa đăng ký gói tập nào.</p>}
      <div className="space-y-2">{records.map(m => <details key={m.id} className={card}>
        <summary className="cursor-pointer"><strong>{m.planName}</strong> · {labels[m.status]} · {formatCurrencyVnd(m.finalPrice)}</summary>
        <p className="mt-3 text-sm">Ngày đăng ký {new Date(m.createdAt).toLocaleDateString('vi-VN', { timeZone: 'Asia/Ho_Chi_Minh' })} · {m.durationDays} ngày</p>
        <p className="text-sm">{m.status === 'PendingPayment'
          ? (m.extendedIntoMembershipId
            ? 'Gia hạn cộng nối · Dự kiến ' + formatDateVi(m.startDate) + ' – ' + formatDateVi(m.endDate) + ' · Chờ lễ tân xác nhận thanh toán.'
            : 'Chờ lễ tân xác nhận thanh toán.')
          : m.status === 'Extended'
            ? 'Đã cộng nối vào gói đang hiệu lực (' + formatDateVi(m.startDate) + ' – ' + formatDateVi(m.endDate) + ').'
            : formatDateVi(m.startDate) + ' – ' + formatDateVi(m.endDate)}</p>
        <small className="break-all text-muted-foreground">Mã gói {m.id}</small>
      </details>)}</div></section> : <>
      <section><h2 className={heading}>Gói đang sử dụng</h2>
        {mine.isSuccess && !active.length && <p>Bạn chưa có gói đang hiệu lực.</p>}
        <div className="grid gap-4 sm:grid-cols-2">{active.map(m => {
          const isExtended = records.some(r => r.status === 'Extended' && r.extendedIntoMembershipId === m.id)
          return <div key={m.id} className="rounded-2xl border border-primary/20 bg-primary/5 p-5">
            <div className="flex flex-wrap items-center gap-2">
              <span className="rounded-full bg-card px-3 py-1 text-xs font-semibold text-primary">● Đang hiệu lực</span>
              {isExtended && <span className="rounded-full bg-sky-100 px-3 py-1 text-xs font-semibold text-sky-900">Đã gia hạn cộng nối</span>}
            </div>
            <h3 className="my-3 text-xl font-semibold">{m.planName}</h3>
            <p>Hết hạn <strong>{formatDateVi(m.endDate)}</strong></p>
            <small>Từ {formatDateVi(m.startDate)} · {m.durationDays} ngày</small>
          </div>
        })}</div></section>
      <section><h2 className={heading}>{canRenew ? 'Gia hạn cộng nối gói tập' : 'Đăng ký gói mới'}</h2>
        {purchaseBlockedReason && <div role="note" className="mb-4 flex flex-wrap items-center justify-between gap-2 rounded-xl border border-amber-300 bg-amber-50 p-3 text-sm text-amber-950">
          <span>{purchaseBlockedReason}</span>
          {pendingOrder && <Button size="sm" variant="outline" onClick={() => setHistory(true)}>Xem đơn chờ thu</Button>}
        </div>}
        {canRenew && primaryActive && projectedStart && <p className="mb-4 rounded-xl border border-sky-200 bg-sky-50 p-3 text-sm text-sky-950">
          Bạn đang có gói hiệu lực đến hết <strong>{formatDateVi(primaryActive.endDate)}</strong>. Mua thêm lúc này sẽ tự động <strong>gia hạn cộng nối</strong> từ ngày <strong>{formatDateVi(projectedStart)}</strong> (tối đa 1 lần gia hạn trước).
        </p>}
        {plans.isLoading && <p>Đang tải các gói tập…</p>}
        {plans.error && <p role="alert">{plans.error.message} <Button variant="outline" onClick={() => plans.refetch()}>Tải lại danh sách gói</Button></p>}
        {plans.isSuccess && !plans.data.length && <p>Chưa có gói mở đăng ký.</p>}
        <div className="grid gap-4 md:grid-cols-2 xl:grid-cols-3">{plans.data?.map(p =>
          <div key={p.id} className={card + ' flex flex-col gap-3'}>
            <small>{p.durationDays} ngày</small><h3 className="text-xl font-semibold">{p.name}</h3>
            <strong className="text-2xl">{formatCurrencyVnd(p.price)}</strong>
            <p className="flex-1 text-muted-foreground">{p.description}</p>
            <Button variant="outline" disabled={Boolean(purchaseBlockedReason)} onClick={() => selectPlan(p)}>
              {canRenew ? 'Gia hạn cộng nối' : 'Chọn gói'}
            </Button>
          </div>)}</div></section>
    </>}
    <dialog ref={dialog} aria-labelledby="purchase-title" onCancel={e => { if (purchase.isPending) e.preventDefault() }}
      className="fixed inset-0 m-auto w-[min(92vw,25rem)] rounded-2xl border bg-card p-6 text-foreground shadow-xl backdrop:bg-black/40">
      {plan && <form className="space-y-4" onSubmit={e => { e.preventDefault(); submit() }}>
        <h2 id="purchase-title" className="text-xl font-semibold">{canRenew ? 'Xác nhận gia hạn cộng nối' : 'Xác nhận đăng ký'}</h2>
        <p>{plan.name} · {plan.durationDays} ngày</p>
        {canRenew && primaryActive && projectedStart && projectedEnd && <div className="rounded-xl border border-sky-200 bg-sky-50 p-3 text-sm text-sky-950">
          <p>Cộng nối sau gói hiện tại (hết hạn <strong>{formatDateVi(primaryActive.endDate)}</strong>)</p>
          <p className="mt-1">Thời hạn cộng thêm: <strong>{formatDateVi(projectedStart)} – {formatDateVi(projectedEnd)}</strong></p>
        </div>}
        <label className="block">Mã ưu đãi (nếu có)<Input maxLength={30} value={promo} disabled={purchase.isPending}
          onChange={e => { setPromo(e.target.value); purchase.reset() }} placeholder="Nhập mã ưu đãi" /></label>
        <small>{discount ? 'Ưu đãi sinh viên (-20%)' : 'Mã SINHVIEN giảm 20%.'}</small>
        <p className="flex justify-between">Thành tiền dự kiến <strong>{formatCurrencyVnd(Math.round(plan.price * (discount ? 0.8 : 1)))}</strong></p>
        <p className="text-sm text-muted-foreground">{canRenew ? 'Số ngày sẽ được cộng dồn trực tiếp vào gói đang sử dụng sau khi lễ tân xác nhận thanh toán.' : 'Gói có hiệu lực sau khi lễ tân xác nhận thanh toán.'}</p>
        {purchase.error && <p role="alert" className="text-destructive">{purchase.error.message}</p>}
        <div className="flex justify-end gap-2"><Button type="button" variant="outline" disabled={purchase.isPending} onClick={() => dialog.current?.close()}>Quay lại</Button>
          <Button disabled={purchase.isPending}>{purchase.isPending ? 'Đang đăng ký…' : 'Xác nhận đăng ký'}</Button></div>
      </form>}
    </dialog>
  </section>
}
