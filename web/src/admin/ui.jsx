import { createContext, useCallback, useContext, useEffect, useState } from "react";
import { Link } from "../lib/router.jsx";

/** Runs an async loader and tracks loading, error and data. Call reload() after a change. */
export function useAsync(fn, deps) {
  const [s, setS] = useState({ data: null, error: null, loading: true });
  const [n, setN] = useState(0);
  useEffect(() => {
    let live = true;
    setS((x) => ({ ...x, loading: true, error: null }));
    fn().then((d) => live && setS({ data: d, error: null, loading: false }))
      .catch((e) => live && setS({ data: null, error: e, loading: false }));
    return () => { live = false; };
  }, [...deps, n]);
  return { ...s, reload: () => setN((x) => x + 1) };
}

/** Keyset-paged list: fetchPage(cursor) must return { items, nextCursor }. */
export function usePaged(fetchPage, deps) {
  const [items, setItems] = useState([]);
  const [next, setNext] = useState(null);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState(null);
  const load = async (cursor) => {
    setLoading(true); setError(null);
    try {
      const p = await fetchPage(cursor);
      setItems((x) => (cursor ? [...x, ...p.items] : p.items));
      setNext(p.nextCursor);
    } catch (e) { setError(e); } finally { setLoading(false); }
  };
  useEffect(() => { setItems([]); load(null); }, deps);
  return { items, next, loading, error, more: () => load(next), reload: () => load(null) };
}

export function errMsg(err) {
  const errors = err?.data?.errors;
  if (errors) return Object.values(errors).flat().join(" ");
  return err?.message || "Something went wrong.";
}

const TONES = {
  Placed: "info", Confirmed: "info", Shipped: "warn", Delivered: "ok", Cancelled: "bad", DeliveryFailed: "bad", Returned: "bad",
  Draft: "muted", Active: "ok", Archived: "muted",
};
export const Badge = ({ value }) => <span className={"adm-badge " + (TONES[value] ?? "muted")}>{value.replace(/([a-z])([A-Z])/g, "$1 $2")}</span>;

export const Spinner = () => <div className="adm-muted adm-pad" role="status">Loading...</div>;
export const ErrorBox = ({ error, onRetry }) => (
  <div className="adm-error" role="alert">{errMsg(error)}{onRetry && <button className="adm-btn small" onClick={onRetry}>Try again</button>}</div>
);
export const Empty = ({ children }) => <div className="adm-empty">{children}</div>;

export function Page({ title, actions, children }) {
  return (
    <section className="adm-page">
      <div className="adm-head"><h1>{title}</h1><div className="adm-actions">{actions}</div></div>
      {children}
    </section>
  );
}

export function Modal({ title, onClose, children }) {
  useEffect(() => {
    const k = (e) => e.key === "Escape" && onClose();
    addEventListener("keydown", k);
    return () => removeEventListener("keydown", k);
  }, []);
  return (
    <div className="adm-ov" onClick={onClose}>
      <div className="adm-modal" role="dialog" aria-modal="true" aria-label={title} onClick={(e) => e.stopPropagation()}>
        <div className="adm-head"><h2>{title}</h2><button className="adm-x" aria-label="Close" onClick={onClose}>×</button></div>
        {children}
      </div>
    </div>
  );
}

const ToastCtx = createContext(() => {});
export const useToast = () => useContext(ToastCtx);
export function ToastProvider({ children }) {
  const [t, setT] = useState(null);
  const show = useCallback((message, kind = "ok") => { setT({ message, kind }); }, []);
  useEffect(() => { if (!t) return; const id = setTimeout(() => setT(null), 4500); return () => clearTimeout(id); }, [t]);
  return (
    <ToastCtx.Provider value={show}>
      {children}
      {t && <div className={"adm-toast " + t.kind} role="status">{t.message}</div>}
    </ToastCtx.Provider>
  );
}

export const toMinor = (v) => Math.round(parseFloat(String(v).replace(",", ".")) * 100);
export const fromMinor = (n) => (n == null ? "" : String(n / 100));
export const slugify = (s) => s.toLowerCase().trim().replace(/[^a-z0-9]+/g, "-").replace(/^-+|-+$/g, "");
export const fmtDate = (iso) => new Date(iso.endsWith("Z") ? iso : iso + "Z").toLocaleString("en-GB", { day: "2-digit", month: "short", hour: "2-digit", minute: "2-digit" });

export function NavLink({ to, current, children }) {
  const on = current === to || (to !== "/admin" && current.startsWith(to));
  return <Link to={to} className={"adm-nav" + (on ? " on" : "")}>{children}</Link>;
}
