import { useEffect, useState } from "react";
import { useAuth } from "./auth.jsx";
import { ErrorBox, Page, Spinner, errMsg, fromMinor, toMinor, useAsync, useToast } from "./ui.jsx";

export function SettingsPage() {
  const { call, can, current, currency } = useAuth();
  const toast = useToast();
  const { data, error, loading, reload } = useAsync(() => call("get", "/api/v1/merchant/settings"), []);
  const [fee, setFee] = useState("");
  const [free, setFree] = useState("");
  const [busy, setBusy] = useState(false);
  useEffect(() => { if (data) { setFee(fromMinor(data.shippingFeeMinor)); setFree(fromMinor(data.freeShippingOverMinor)); } }, [data]);

  const save = async (e) => {
    e.preventDefault(); setBusy(true);
    try {
      await call("put", "/api/v1/merchant/settings", { shippingFeeMinor: toMinor(fee || "0"), freeShippingOverMinor: free.trim() === "" ? null : toMinor(free) });
      toast("Settings saved."); reload();
    } catch (err) { toast(errMsg(err), "bad"); } finally { setBusy(false); }
  };

  const url = `http://${current.slug}.localhost${location.port ? ":" + location.port : ""}`;
  if (loading) return <Page title="Settings"><Spinner /></Page>;
  if (error) return <Page title="Settings"><ErrorBox error={error} onRetry={reload} /></Page>;
  const editable = can("settings.manage");
  return (
    <Page title="Settings">
      <div className="adm-card">
        <h2>Your storefront</h2>
        <p><b dir="auto">{current.name}</b></p>
        <p><a href={url} target="_blank" rel="noreferrer">{url}</a></p>
      </div>
      <form className="adm-card" onSubmit={save}>
        <h2>Delivery</h2>
        <label className="adm-fld">Delivery fee ({currency})<input type="number" min="0" step="0.01" value={fee} onChange={(e) => setFee(e.target.value)} disabled={!editable} required /></label>
        <label className="adm-fld">Free delivery for orders over ({currency}, optional)<input type="number" min="0" step="0.01" value={free} onChange={(e) => setFree(e.target.value)} disabled={!editable} /></label>
        {!editable && <p className="adm-muted">Your role cannot change settings.</p>}
        {editable && <button className="adm-btn primary" disabled={busy}>{busy ? "Saving..." : "Save"}</button>}
      </form>
    </Page>
  );
}
