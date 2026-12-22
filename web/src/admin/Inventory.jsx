import { useState } from "react";
import { useAuth } from "./auth.jsx";
import { Empty, ErrorBox, Modal, Page, Spinner, errMsg, fmtDate, useAsync, usePaged, useToast } from "./ui.jsx";

const REASONS = [["receive", "Received stock"], ["correction", "Count correction"], ["damage", "Damaged or lost"], ["return", "Customer return"]];

export function InventoryPage() {
  const { call, can } = useAuth();
  const toast = useToast();
  const [low, setLow] = useState(false);
  const [q, setQ] = useState("");
  const [adjust, setAdjust] = useState(null);
  const [history, setHistory] = useState(null);
  const { items, next, loading, error, more, reload } = usePaged((cursor) =>
    call("get", `/api/v1/merchant/inventory?limit=50${cursor ? `&cursor=${encodeURIComponent(cursor)}` : ""}`), []);

  const needle = q.trim().toLowerCase();
  const shown = items.filter((v) => (!low || v.available <= 3) && (!needle || `${v.productName} ${v.sku}`.toLowerCase().includes(needle)));

  return (
    <Page title="Inventory">
      <div className="adm-toolbar">
        <input className="adm-search" type="search" placeholder="Filter by product or SKU" aria-label="Filter inventory" value={q} onChange={(e) => setQ(e.target.value)} />
        <label className="adm-check"><input type="checkbox" checked={low} onChange={(e) => setLow(e.target.checked)} /> Low stock only (3 or fewer)</label>
      </div>
      {error && <ErrorBox error={error} onRetry={reload} />}
      {!loading && !error && shown.length === 0 && <Empty>Nothing to show.</Empty>}
      {shown.length > 0 && (
        <div className="adm-card flush">
          <table className="adm-table">
            <thead><tr><th>Product</th><th>SKU</th><th>Size</th><th>Color</th><th className="r">On hand</th><th className="r">Reserved</th><th className="r">Available</th><th /></tr></thead>
            <tbody>{shown.map((v) => (
              <tr key={v.variantId} className={!v.isActive ? "off" : ""}>
                <td dir="auto">{v.productName}</td><td>{v.sku}</td><td>{v.size}</td><td>{v.color}</td>
                <td className="r">{v.onHand}</td><td className="r">{v.reserved}</td>
                <td className={"r " + (v.available === 0 ? "bad" : v.available <= 3 ? "warn" : "")}><b>{v.available}</b></td>
                <td className="r">
                  <button className="adm-btn small" onClick={() => setHistory(v)}>History</button>{" "}
                  {can("inventory.adjust") && <button className="adm-btn small primary" onClick={() => setAdjust(v)}>Adjust</button>}
                </td>
              </tr>))}</tbody>
          </table>
        </div>
      )}
      {loading && <Spinner />}
      {next && !loading && <button className="adm-btn" onClick={more}>Load more</button>}

      {adjust && <AdjustModal v={adjust} onClose={() => setAdjust(null)} onDone={() => { setAdjust(null); toast("Stock updated."); reload(); }} />}
      {history && <HistoryModal v={history} onClose={() => setHistory(null)} />}
    </Page>
  );
}

function AdjustModal({ v, onClose, onDone }) {
  const { call } = useAuth();
  const [delta, setDelta] = useState("");
  const [reason, setReason] = useState("receive");
  const [note, setNote] = useState("");
  const [error, setError] = useState("");
  const [busy, setBusy] = useState(false);
  const n = parseInt(delta, 10);
  const submit = async (e) => {
    e.preventDefault(); setBusy(true); setError("");
    try { await call("post", `/api/v1/merchant/variants/${v.variantId}/stock/adjust`, { delta: n, reason, note: note || null }); onDone(); }
    catch (err) { setError(err.status === 409 ? "That would take stock below what shoppers already hold in their carts." : errMsg(err)); }
    finally { setBusy(false); }
  };
  return (
    <Modal title={`Adjust stock: ${v.productName} (${v.sku})`} onClose={onClose}>
      <form onSubmit={submit}>
        <p className="adm-muted">On hand now: <b>{v.onHand}</b>. Use a positive number to add and a negative number to remove.</p>
        <label className="adm-fld">Change<input type="number" value={delta} onChange={(e) => setDelta(e.target.value)} placeholder="+10 or -2" autoFocus required /></label>
        <label className="adm-fld">Reason<select value={reason} onChange={(e) => setReason(e.target.value)}>{REASONS.map(([k, l]) => <option key={k} value={k}>{l}</option>)}</select></label>
        <label className="adm-fld">Note (optional)<input value={note} onChange={(e) => setNote(e.target.value)} maxLength={200} /></label>
        {Number.isFinite(n) && n !== 0 && <p className="adm-muted">New on-hand total: <b>{v.onHand + n}</b></p>}
        {error && <p className="adm-err" role="alert">{error}</p>}
        <div className="adm-row end"><button type="button" className="adm-btn" onClick={onClose}>Cancel</button><button className="adm-btn primary" disabled={busy || !Number.isFinite(n) || n === 0}>Save</button></div>
      </form>
    </Modal>
  );
}

function HistoryModal({ v, onClose }) {
  const { call } = useAuth();
  const { data, error, loading } = useAsync(() => call("get", `/api/v1/merchant/variants/${v.variantId}/stock/movements?limit=30`), []);
  return (
    <Modal title={`Stock history: ${v.sku}`} onClose={onClose}>
      {loading && <Spinner />}{error && <ErrorBox error={error} />}
      {data && (data.length === 0 ? <Empty>No movements yet.</Empty> : (
        <table className="adm-table"><thead><tr><th>When</th><th>Reason</th><th className="r">Change</th><th>Note</th></tr></thead>
          <tbody>{data.map((m) => <tr key={m.movementId}><td>{fmtDate(m.createdAtUtc)}</td><td>{m.reason}</td><td className={"r " + (m.delta < 0 ? "bad" : "ok")}>{m.delta > 0 ? "+" : ""}{m.delta}</td><td dir="auto">{m.note ?? (m.reference ? `Order ${m.reference.slice(0, 8)}` : "")}</td></tr>)}</tbody></table>
      ))}
    </Modal>
  );
}
