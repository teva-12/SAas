import { createContext, useCallback, useContext, useEffect, useMemo, useRef, useState } from "react";
import { api } from "../lib/api.js";
import { formatMoney } from "../lib/i18n.js";
import { navigate } from "../lib/router.jsx";

const Ctx = createContext(null);
export const useAuth = () => useContext(Ctx);

// The access token lives in memory only. The refresh token is kept for the browser tab (sessionStorage) so a reload
// does not sign you out; moving it to an httpOnly cookie is on the hardening list before real merchants use this.
const RT = "adm:rt", TENANT = "adm:tenant";

export function AuthProvider({ children }) {
  const [token, setToken] = useState(null);
  const [tenants, setTenants] = useState([]);
  const [tenantId, setTenantId] = useState(() => sessionStorage.getItem(TENANT));
  const [me, setMe] = useState(null);
  const [ready, setReady] = useState(false);
  const tokenRef = useRef(null);
  const tenantRef = useRef(tenantId);
  const refreshing = useRef(null);

  const store = (r) => { tokenRef.current = r.accessToken; setToken(r.accessToken); sessionStorage.setItem(RT, r.refreshToken); };

  const refresh = useCallback(() => {
    refreshing.current ||= (async () => {
      const rt = sessionStorage.getItem(RT);
      if (!rt) return null;
      try { const r = await api.post("/api/v1/auth/refresh", { refreshToken: rt }); store(r); return r.accessToken; }
      catch { return null; }
      finally { refreshing.current = null; }
    })();
    return refreshing.current;
  }, []);

  const headers = (tok) => ({ Authorization: `Bearer ${tok}`, ...(tenantRef.current ? { "X-Tenant-Id": tenantRef.current } : {}) });
  const send = (method, path, body, tok) => {
    const h = headers(tok);
    if (method === "get") return api.get(path, h);
    if (method === "del") return api.del(path, h);
    return api[method](path, body, h);
  };

  const logout = useCallback(async () => {
    const rt = sessionStorage.getItem(RT);
    if (rt) api.post("/api/v1/auth/logout", { refreshToken: rt }).catch(() => {});
    sessionStorage.removeItem(RT);
    tokenRef.current = null; setToken(null); setTenants([]); setMe(null);
    navigate("/admin");
  }, []);

  /** Authenticated call with automatic token renewal: one retry after a 401, otherwise sign out. */
  const call = useCallback(async (method, path, body) => {
    try { return await send(method, path, body, tokenRef.current); }
    catch (e) {
      if (e.status !== 401) throw e;
      const tok = await refresh();
      if (!tok) { logout(); throw e; }
      return send(method, path, body, tok);
    }
  }, [refresh, logout]);

  const loadMe = useCallback(async () => {
    try { setMe(await call("get", "/api/v1/merchant/me")); } catch { setMe(null); }
  }, [call]);

  const loadTenants = useCallback(async () => {
    const list = await call("get", "/api/v1/me/tenants");
    setTenants(list);
    const keep = list.find((t) => t.tenantId === tenantRef.current) ?? list[0];
    if (keep) { tenantRef.current = keep.tenantId; setTenantId(keep.tenantId); sessionStorage.setItem(TENANT, keep.tenantId); await loadMe(); }
    return list;
  }, [call, loadMe]);

  useEffect(() => {
    (async () => {
      if (sessionStorage.getItem(RT) && (await refresh())) { try { await loadTenants(); } catch { /* shows the sign-in screen */ } }
      setReady(true);
    })();
  }, []);

  const login = async (email, password) => { store(await api.post("/api/v1/auth/login", { email, password })); await loadTenants(); };
  const register = async (email, password) => { await api.post("/api/v1/auth/register", { email, password }); await login(email, password); };
  const selectTenant = async (id) => { tenantRef.current = id; setTenantId(id); sessionStorage.setItem(TENANT, id); setMe(null); await loadMe(); };

  const current = tenants.find((t) => t.tenantId === tenantId);
  const value = useMemo(() => ({
    ready, token, tenants, tenantId, current, me, call, login, register, logout, selectTenant, loadTenants,
    can: (p) => !!me?.permissions?.includes(p),
    money: (minor) => formatMoney(minor, current?.currencyCode ?? "EGP", "en"),
    currency: current?.currencyCode ?? "EGP",
  }), [ready, token, tenants, tenantId, me, call]);
  return <Ctx.Provider value={value}>{children}</Ctx.Provider>;
}
