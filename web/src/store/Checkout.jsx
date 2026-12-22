import { useEffect, useState } from "react";
import { api } from "../lib/api.js";
import { Link, navigate } from "../lib/router.jsx";
import { GOVERNORATES } from "../lib/i18n.js";
import { useStore } from "./StoreContext.jsx";

const IDEM_KEY = "idem:" + location.hostname;

export function Checkout() {
  const { t, lang, money, quote, cart, refreshQuote, clearCart, setNotice, store } = useStore();
  const [f, setF] = useState({ name: "", phone: "", email: "", governorate: "Cairo", city: "", line: "", notes: "" });
  const [errors, setErrors] = useState({});
  const [message, setMessage] = useState("");
  const [busy, setBusy] = useState(false);
  const set = (k) => (e) => setF((x) => ({ ...x, [k]: e.target.value }));

  useEffect(() => { refreshQuote(); }, []);

  const submit = async (e) => {
    e.preventDefault();
    setBusy(true); setErrors({}); setMessage("");
    // The same key is reused if the shopper retries after a dropped connection, so one tap never means two orders.
    let key = sessionStorage.getItem(IDEM_KEY);
    if (!key) { key = crypto.randomUUID(); sessionStorage.setItem(IDEM_KEY, key); }
    try {
      const order = await api.post("/api/v1/storefront/checkout", {
        customer: { name: f.name, phone: f.phone, email: f.email || null },
        address: { governorate: f.governorate, city: f.city, line: f.line, notes: f.notes || null },
        items: cart.map((c) => ({ variantId: c.variantId, quantity: c.qty })),
      }, { "Idempotency-Key": key });
      sessionStorage.removeItem(IDEM_KEY);
      sessionStorage.setItem("order:last", JSON.stringify(order));
      clearCart();
      navigate(`/order/${order.number}`);
    } catch (err) {
      if (err.status === 400 && err.data?.errors) setErrors(err.data.errors);
      else if (err.status === 409) { sessionStorage.removeItem(IDEM_KEY); setMessage(t.soldOut); refreshQuote(); }
      else if (err.status === 422) { sessionStorage.removeItem(IDEM_KEY); setNotice(t.unavailable); refreshQuote(); setMessage(t.unavailable); }
      else if (err.status === 429) setMessage(t.tooMany);
      else setMessage(t.generic);
    } finally { setBusy(false); }
  };

  const field = (k, label, props = {}) => (
    <label className="fld">{label}
      <input value={f[k.split(".").pop()] ?? ""} onChange={set(k.split(".").pop())} {...props} />
      {errors[k] && <span className="err">{errors[k][0]}</span>}
    </label>
  );

  if (cart.length === 0) return <div className="wrap"><p>{t.empty}</p><Link to="/">{t.back}</Link></div>;
  const lines = quote?.lines ?? [];
  return (
    <div className="wrap co">
      <form onSubmit={submit} className="form">
        <h1>{t.checkout}</h1>
        {field("customer.name", t.fName, { autoComplete: "name", required: true })}
        {field("customer.phone", t.fPhone, { inputMode: "tel", autoComplete: "tel", placeholder: "01012345678", required: true })}
        {field("customer.email", t.fEmail, { type: "email", autoComplete: "email" })}
        <label className="fld">{t.fGov}
          <select value={f.governorate} onChange={set("governorate")}>
            {GOVERNORATES.map(([en, ar]) => <option key={en} value={en}>{lang === "ar" ? ar : en}</option>)}
          </select>
          {errors["address.governorate"] && <span className="err">{errors["address.governorate"][0]}</span>}
        </label>
        {field("address.city", t.fCity, { required: true })}
        {field("address.line", t.fAddress, { autoComplete: "street-address", required: true })}
        {field("address.notes", t.fNotes)}
        {message && <p className="err" role="alert">{message}</p>}
        <button className="btn" disabled={busy}>{busy ? t.placing : t.place}</button>
      </form>

      <aside className="sum">
        <h2>{t.review}</h2>
        <ul className="ls">
          {lines.map((l) => (
            <li key={l.variantId}><div><b>{l.productName}</b><small>{[l.size, l.color].filter(Boolean).join(" · ")} × {l.quantity}</small></div><span>{money(l.lineTotalMinor)}</span></li>
          ))}
        </ul>
        {quote && (
          <>
            <div className="tt"><span>{t.subtotal}</span><span>{money(quote.subtotalMinor)}</span></div>
            <div className="tt muted"><span>{t.shipping}</span><span>{quote.shippingMinor === 0 ? t.free : money(quote.shippingMinor)}</span></div>
            <div className="tt big"><span>{t.total}</span><span>{money(quote.totalMinor)}</span></div>
          </>
        )}
        <div className="note-box"><b>{t.cod}</b><br />{t.codNote}</div>
      </aside>
    </div>
  );
}

export function Confirmed({ number }) {
  const { t, money } = useStore();
  let order = null;
  try { order = JSON.parse(sessionStorage.getItem("order:last") || "null"); } catch { /* ignore */ }
  if (order && String(order.number) !== String(number)) order = null;
  return (
    <div className="wrap done">
      <div className="tick" aria-hidden="true">✓</div>
      <h1>{t.thanks}</h1>
      <p className="lead">{t.orderNo}: <b>#{number}</b></p>
      {order && <p>{t.total}: <b>{money(order.totalMinor)}</b> · {t.cod}</p>}
      <p className="muted">{t.keepPhone}</p>
      <Link to="/" className="btn inline">{t.continue}</Link>
    </div>
  );
}
