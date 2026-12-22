import { useState } from "react";
import { api } from "../lib/api.js";
import { errMsg, slugify } from "./ui.jsx";
import { useAuth } from "./auth.jsx";

export function Login() {
  const { login, register } = useAuth();
  const [mode, setMode] = useState("in");
  const [email, setEmail] = useState("");
  const [password, setPassword] = useState("");
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState("");

  const submit = async (e) => {
    e.preventDefault(); setBusy(true); setError("");
    try { await (mode === "in" ? login(email, password) : register(email, password)); }
    catch (err) { setError(err.status === 401 ? "Wrong email or password." : err.status === 429 ? "Too many attempts. Wait a minute and try again." : errMsg(err)); }
    finally { setBusy(false); }
  };

  return (
    <div className="adm-auth">
      <form onSubmit={submit} className="adm-card">
        <h1>{mode === "in" ? "Sign in" : "Create your account"}</h1>
        <p className="adm-muted">Merchant dashboard</p>
        <label className="adm-fld">Email<input type="email" value={email} onChange={(e) => setEmail(e.target.value)} autoComplete="email" required /></label>
        <label className="adm-fld">Password<input type="password" value={password} onChange={(e) => setPassword(e.target.value)} minLength={10} autoComplete={mode === "in" ? "current-password" : "new-password"} required /></label>
        {mode === "up" && <p className="adm-muted">At least 10 characters.</p>}
        {error && <p className="adm-err" role="alert">{error}</p>}
        <button className="adm-btn primary" disabled={busy}>{busy ? "Please wait..." : mode === "in" ? "Sign in" : "Create account"}</button>
        <button type="button" className="adm-link" onClick={() => { setMode(mode === "in" ? "up" : "in"); setError(""); }}>
          {mode === "in" ? "New here? Create an account" : "Have an account? Sign in"}
        </button>
        <p className="adm-muted small">Demo: owner@nile-atelier.demo / Demo#Pass2026</p>
      </form>
    </div>
  );
}

/** First-run screen for a signed-in user who has no store yet. */
export function CreateStore() {
  const { call, loadTenants, logout } = useAuth();
  const [name, setName] = useState("");
  const [slug, setSlug] = useState("");
  const [touched, setTouched] = useState(false);
  const [locale, setLocale] = useState("ar-EG");
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState("");

  const submit = async (e) => {
    e.preventDefault(); setBusy(true); setError("");
    try {
      await call("post", "/api/v1/tenants", { name, slug, locale, timeZoneId: "Africa/Cairo", currencyCode: "EGP" });
      await loadTenants();
    } catch (err) { setError(err.status === 409 ? "That store address is taken. Try another." : errMsg(err)); }
    finally { setBusy(false); }
  };

  return (
    <div className="adm-auth">
      <form onSubmit={submit} className="adm-card">
        <h1>Open your store</h1>
        <label className="adm-fld">Store name<input value={name} onChange={(e) => { setName(e.target.value); if (!touched) setSlug(slugify(e.target.value)); }} required /></label>
        <label className="adm-fld">Store address<input value={slug} onChange={(e) => { setSlug(e.target.value.toLowerCase()); setTouched(true); }} pattern="[a-z0-9][a-z0-9\-]{1,61}[a-z0-9]" title="3 to 63 characters: lowercase letters, digits and hyphens" required />
          <span className="adm-muted small">{slug || "your-store"}.yourplatform.com</span></label>
        <label className="adm-fld">Storefront language
          <select value={locale} onChange={(e) => setLocale(e.target.value)}><option value="ar-EG">Arabic</option><option value="en">English</option></select></label>
        {error && <p className="adm-err" role="alert">{error}</p>}
        <button className="adm-btn primary" disabled={busy}>{busy ? "Creating..." : "Create store"}</button>
        <button type="button" className="adm-link" onClick={logout}>Sign out</button>
      </form>
    </div>
  );
}
