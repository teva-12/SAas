import { createContext, useCallback, useContext, useEffect, useMemo, useState } from "react";
import { api } from "../lib/api.js";
import { STRINGS, formatMoney } from "../lib/i18n.js";

const Ctx = createContext(null);
export const useStore = () => useContext(Ctx);

const CART_KEY = "cart:" + location.hostname;
const readCart = () => { try { return JSON.parse(localStorage.getItem(CART_KEY) || "[]"); } catch { return []; } };

export function StoreProvider({ children }) {
  const [store, setStore] = useState(null);
  const [failed, setFailed] = useState(false);
  const [lang, setLang] = useState(() => localStorage.getItem("lang"));
  const [cart, setCart] = useState(readCart); // [{ variantId, qty }]: prices always come from the server
  const [quote, setQuote] = useState(null);
  const [drawer, setDrawer] = useState(false);
  const [notice, setNotice] = useState("");

  useEffect(() => {
    api.get("/api/v1/storefront/store")
      .then((s) => { setStore(s); setLang((l) => l ?? (s.locale?.startsWith("ar") ? "ar" : "en")); })
      .catch(() => setFailed(true));
  }, []);

  const l = lang ?? "en";
  const t = STRINGS[l];
  useEffect(() => {
    document.documentElement.lang = l;
    document.documentElement.dir = l === "ar" ? "rtl" : "ltr";
    if (store) document.title = store.name;
  }, [l, store]);

  useEffect(() => { try { localStorage.setItem(CART_KEY, JSON.stringify(cart)); } catch { /* storage can be unavailable */ } }, [cart]);

  const refreshQuote = useCallback(async () => {
    if (cart.length === 0) { setQuote(null); return null; }
    try {
      const q = await api.post("/api/v1/storefront/cart/quote", { items: cart.map((c) => ({ variantId: c.variantId, quantity: c.qty })) });
      if (q.unavailable?.length) {
        setCart((c) => c.filter((x) => !q.unavailable.includes(x.variantId)));
        setNotice(STRINGS[l].unavailable);
      }
      setQuote(q);
      return q;
    } catch { return null; }
  }, [cart, l]);
  useEffect(() => { refreshQuote(); }, [refreshQuote]);

  const addToCart = (variantId, qty = 1) => {
    setCart((c) => {
      const i = c.findIndex((x) => x.variantId === variantId);
      if (i < 0) return [...c, { variantId, qty }];
      const next = [...c];
      next[i] = { ...next[i], qty: Math.min(20, next[i].qty + qty) };
      return next;
    });
    setDrawer(true);
  };
  const setQty = (variantId, qty) =>
    setCart((c) => (qty < 1 ? c.filter((x) => x.variantId !== variantId) : c.map((x) => (x.variantId === variantId ? { ...x, qty: Math.min(20, qty) } : x))));
  const clearCart = () => { setCart([]); setQuote(null); };

  const value = useMemo(() => ({
    store, lang: l, t, setLang: (x) => { localStorage.setItem("lang", x); setLang(x); },
    money: (minor) => formatMoney(minor, store?.currencyCode, l),
    cart, count: cart.reduce((a, c) => a + c.qty, 0), quote, refreshQuote, addToCart, setQty, clearCart,
    drawer, setDrawer, notice, setNotice,
  }), [store, l, t, cart, quote, refreshQuote, drawer, notice]);

  if (failed) return <div className="wrap center"><p>{STRINGS[l].notFound}</p></div>;
  if (!store) return <div className="wrap center muted">...</div>;
  return <Ctx.Provider value={value}>{children}</Ctx.Provider>;
}
