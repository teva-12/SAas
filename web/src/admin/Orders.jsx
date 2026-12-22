import { useEffect, useState } from "react";
import { Link } from "../lib/router.jsx";
import { useAuth } from "./auth.jsx";
import { Badge, Empty, ErrorBox, Modal, Page, Spinner, errMsg, fmtDate, useAsync, usePaged, useToast } from "./ui.jsx";

const STATUSES = ["", "Placed", "Confirmed", "Shipped", "Delivered", "Cancelled", "DeliveryFailed", "Returned"];

export function OrdersPage({ path }) {
  const { call, money } = useAuth();
  const initial = new URLSearchParams(path.split("?")[1] ?? "").get("status") ?? "";
  const [status, setStatus] = useState(initial);
  const [q, setQ] = useState("");
  const [term, setTerm] = useState("");
  useEffect(() => { const id = setTimeout(() => setTerm(q.trim()), 300); return () => clearTimeout(id); }, [q]);

  const { items, next, loading, error, more, reload } = usePaged((cursor) => {
    const qs = new URLSearchParams({ limit: "25" });
    if (status) qs.set("status", status);
    if (term) qs.set("q", term);
    if (cursor) qs.set("cursor", cursor);
    return call("get", `/api/v1/merchant/orders?${qs}`);
  }, [status, term]);

  return (
    <Page title="Orders">
      <div className="adm-toolbar">
        <div className="adm-tabs" role="tablist">
          {STATUSES.map((s) => <button key={s} role="tab" aria-selected={status === s} className={"adm-tab" + (status === s ? " on" : "")} onClick={() => setStatus(s)}>{s === "" ? "All" : s.replace(/([a-z])([A-Z])/g, "$1 $2")}</button>)}
        </div>
        <input className="adm-search" type="search" placeholder="Search by number, name or phone" aria-label="Search orders" value={q} onChange={(e) => setQ(e.target.value)} />
      </div>
      {error && <ErrorBox error={error} onRetry={reload} />}
      {!loading && !error && items.length === 0 && <Empty>No orders match.</Empty>}
      {items.length > 0 && (
        <div className="adm-card flush">
          <table className="adm-table">
            <thead><tr><th>Order</th><th>Customer</th><th>Status</th><th className="r">Items</th><th className="r">Total</th><th>Placed</th></tr></thead>
            <tbody>{items.map((o) => (
              <tr key={o.orderId}>
                <td><Link to={`/admin/orders/${o.orderId}`}><b>#{o.number}</b></Link></td>
                <td><span dir="auto">{o.customerName}</span><br /><small className="adm-muted">{o.customerPhone}</small></td>
                <td><Badge value={o.status} /></td><td className="r">{o.items}</td><td className="r">{money(o.totalMinor)}</td><td>{fmtDate(o.createdAtUtc)}</td>
              </tr>))}</tbody>
          </table>
        </div>
      )}
      {loading && <Spinner />}
      {next && !loading && <button className="adm-btn" onClick={more}>Load more</button>}
    </Page>
  );
}

const ACTIONS = {
  Placed: [["confirm", "Confirm order", "primary"], ["cancel", "Cancel order", "danger"]],
  Confirmed: [["ship", "Mark as shipped", "primary"], ["cancel", "Cancel order", "danger"]],
  Shipped: [["deliver", "Mark as delivered", "primary"], ["delivery-failed", "Delivery failed", "danger"]],
  Delivered: [["returned", "Mark as returned", "danger"]],
  DeliveryFailed: [["returned", "Goods are back", "primary"]],
};

// COD merchants confirm by phone first, so one tap opens a WhatsApp message in Arabic with the order details.
function whatsapp(o, storeName, money) {
  const phone = "2" + o.customer.customerPhone;
  const text = `مرحباً ${o.customer.customerName}، معاك ${storeName}. بنأكد طلبك رقم #${o.number} بإجمالي ${money(o.totalMinor)} (الدفع عند الاستلام). العنوان: ${o.address.shipCity}، ${o.address.shipAddress}. هل البيانات صحيحة؟`;
  return `https://wa.me/${phone}?text=${encodeURIComponent(text)}`;
}

export function OrderDetail({ id }) {
  const { call, money, can, current } = useAuth();
  const toast = useToast();
  const { data: o, error, loading, reload } = useAsync(() => call("get", `/api/v1/merchant/orders/${id}`), [id]);
  const [ask, setAsk] = useState(null);
  const [reason, setReason] = useState("");
  const [busy, setBusy] = useState(false);

  const run = async (step, body) => {
    setBusy(true);
    try { await call("post", `/api/v1/merchant/orders/${id}/${step}`, body); toast("Order updated."); setAsk(null); setReason(""); reload(); }
    catch (e) { toast(errMsg(e), "bad"); } finally { setBusy(false); }
  };

  if (loading) return <Page title="Order"><Spinner /></Page>;
  if (error) return <Page title="Order">{error.status === 404 ? <Empty>This order does not exist.</Empty> : <ErrorBox error={error} onRetry={reload} />}<Link to="/admin/orders">Back to orders</Link></Page>;

  const manage = can("orders.manage");
  const actions = ACTIONS[o.status] ?? [];
  const canCollect = manage && o.status === "Delivered" && !o.cashCollectedAtUtc;
  return (
    <Page title={`Order #${o.number}`} actions={<Badge value={o.status} />}>
      <Link to="/admin/orders" className="adm-back">← All orders</Link>

      {manage && (actions.length > 0 || canCollect) && (
        <div className="adm-card adm-row">
          {actions.map(([step, label, tone]) => <button key={step} className={"adm-btn " + tone} disabled={busy} onClick={() => setAsk({ step, label })}>{label}</button>)}
          {canCollect && <button className="adm-btn primary" disabled={busy} onClick={() => run("cash-collected")}>Record cash collected</button>}
        </div>
      )}

      <div className="adm-grid2">
        <div className="adm-card">
          <h2>Customer</h2>
          <p dir="auto"><b>{o.customer.customerName}</b></p>
          <p><a href={`tel:${o.customer.customerPhone}`}>{o.customer.customerPhone}</a> · <a href={whatsapp(o, current.name, money)} target="_blank" rel="noreferrer">Message on WhatsApp</a></p>
          {o.customer.customerEmail && <p>{o.customer.customerEmail}</p>}
          <h2>Delivery address</h2>
          <p dir="auto">{o.address.shipAddress}<br />{o.address.shipCity}, {o.address.shipGovernorate}</p>
          {o.address.shipNotes && <p className="adm-note" dir="auto">{o.address.shipNotes}</p>}
          <p className="adm-muted">Payment: cash on delivery{o.cashCollectedAtUtc && ` · collected ${fmtDate(o.cashCollectedAtUtc)}`}</p>
        </div>
        <div className="adm-card">
          <h2>History</h2>
          <ol className="adm-timeline">
            {o.events.map((e, i) => (
              <li key={i}><b>{e.note === "Cash collected" ? "Cash collected" : e.to.replace(/([a-z])([A-Z])/g, "$1 $2")}</b><small>{fmtDate(e.createdAtUtc)}</small>{e.note && e.note !== "Cash collected" && <span dir="auto">{e.note}</span>}</li>
            ))}
          </ol>
        </div>
      </div>

      <div className="adm-card flush">
        <table className="adm-table">
          <thead><tr><th>Item</th><th>SKU</th><th className="r">Price</th><th className="r">Qty</th><th className="r">Total</th></tr></thead>
          <tbody>{o.lines.map((l) => (
            <tr key={l.variantId}><td dir="auto">{l.productName}<br /><small className="adm-muted">{[l.size, l.color].filter(Boolean).join(" · ")}</small></td><td>{l.sku}</td><td className="r">{money(l.unitPriceMinor)}</td><td className="r">{l.quantity}</td><td className="r">{money(l.lineTotalMinor)}</td></tr>))}</tbody>
          <tfoot>
            <tr><td colSpan="4" className="r">Subtotal</td><td className="r">{money(o.subtotalMinor)}</td></tr>
            <tr><td colSpan="4" className="r">Delivery</td><td className="r">{money(o.shippingMinor)}</td></tr>
            <tr className="strong"><td colSpan="4" className="r">Total to collect</td><td className="r">{money(o.totalMinor)}</td></tr>
          </tfoot>
        </table>
      </div>

      {ask && (
        <Modal title={ask.label} onClose={() => setAsk(null)}>
          {ask.step === "cancel" ? (
            <label className="adm-fld">Reason (shown in the order history)<input value={reason} onChange={(e) => setReason(e.target.value)} maxLength={200} autoFocus /></label>
          ) : <p>{["returned", "delivery-failed"].includes(ask.step) ? "Returned goods go back into stock." : "Move this order to the next step?"}</p>}
          <div className="adm-row end">
            <button className="adm-btn" onClick={() => setAsk(null)}>Back</button>
            <button className={"adm-btn " + (ask.step === "cancel" ? "danger" : "primary")} disabled={busy || (ask.step === "cancel" && !reason.trim())}
              onClick={() => run(ask.step, ask.step === "cancel" ? { reason: reason.trim() } : undefined)}>Confirm</button>
          </div>
        </Modal>
      )}
    </Page>
  );
}
