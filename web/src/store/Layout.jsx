import { Link, navigate } from "../lib/router.jsx";
import { colorLabel } from "../lib/i18n.js";
import { useStore } from "./StoreContext.jsx";

export function Header() {
  const { store, lang, setLang, count, setDrawer, t } = useStore();
  return (
    <header className="top">
      <Link to="/" className="brand">{store.name}</Link>
      <button className="ib" aria-label={lang === "en" ? "العربية" : "English"} onClick={() => setLang(lang === "en" ? "ar" : "en")}>{lang === "en" ? "ع" : "EN"}</button>
      <button className="ib" onClick={() => setDrawer(true)}>{t.bag}{count > 0 && <span className="cnt">{count}</span>}</button>
    </header>
  );
}

export function Footer() {
  const { store, t } = useStore();
  return (
    <footer className="foot">
      <div className="trust">{t.delivery.map((x) => <div key={x}>{x}</div>)}</div>
      <p>{store.name} · <Link to="/privacy">{t.privacy}</Link> · <Link to="/terms">{t.terms}</Link></p>
    </footer>
  );
}

export function Drawer() {
  const { drawer, setDrawer, quote, cart, setQty, money, t, lang, store, notice, setNotice } = useStore();
  if (!drawer) return null;
  const lines = quote?.lines ?? [];
  const go = () => { setDrawer(false); navigate("/checkout"); };
  return (
    <div className="ov" onClick={() => setDrawer(false)}>
      <aside className="drw" role="dialog" aria-modal="true" aria-label={t.bagTitle} onClick={(e) => e.stopPropagation()}>
        <div className="dh"><h2>{t.bagTitle}</h2><button className="x" aria-label={t.close} onClick={() => setDrawer(false)}>×</button></div>
        {notice && <p className="note-box" onClick={() => setNotice("")}>{notice}</p>}
        {cart.length === 0 ? <p className="empty">{t.empty}</p> : (
          <>
            <ul className="ls">
              {lines.map((l) => (
                <li key={l.variantId}>
                  <div>
                    <b>{l.productName}</b>
                    <small>{[l.size && `${t.size}: ${l.size}`, l.color && colorLabel(l.color, lang)].filter(Boolean).join("  ·  ")}</small>
                    {!l.inStock && <small className="bad">{t.out}</small>}
                    <div className="qty">
                      <button aria-label="-" onClick={() => setQty(l.variantId, l.quantity - 1)}>−</button>
                      <span>{l.quantity}</span>
                      <button aria-label="+" onClick={() => setQty(l.variantId, l.quantity + 1)}>+</button>
                    </div>
                  </div>
                  <span>{money(l.lineTotalMinor)}</span>
                </li>
              ))}
            </ul>
            {quote && (
              <div className="df">
                <div className="tt"><span>{t.subtotal}</span><span>{money(quote.subtotalMinor)}</span></div>
                <div className="tt muted"><span>{t.shipping}</span><span>{quote.shippingMinor === 0 ? t.free : money(quote.shippingMinor)}</span></div>
                {store.freeShippingOverMinor && quote.shippingMinor > 0 && <p className="sm">{t.freeOver.replace("{amount}", money(store.freeShippingOverMinor))}</p>}
                <div className="tt big"><span>{t.total}</span><span>{money(quote.totalMinor)}</span></div>
                <button className="btn" onClick={go} disabled={lines.some((l) => !l.inStock)}>{t.checkout}</button>
              </div>
            )}
          </>
        )}
      </aside>
    </div>
  );
}
