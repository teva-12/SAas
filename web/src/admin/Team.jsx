import { useState } from "react";
import { useAuth } from "./auth.jsx";
import { Badge, Empty, ErrorBox, Page, Spinner, errMsg, fmtDate, useAsync, usePaged, useToast } from "./ui.jsx";

const ROLE_LABELS = {
  owner: ["Owner", "Everything, including the team"],
  store_manager: ["Store manager", "Products, orders, stock and delivery settings"],
  catalog_editor: ["Catalog editor", "Create and edit products"],
  inventory_operator: ["Inventory operator", "See products and adjust stock"],
  support_agent: ["Support agent", "See and confirm orders"],
  marketing: ["Marketing", "See the catalog"],
};
const label = (r) => ROLE_LABELS[r]?.[0] ?? r;

export function TeamPage() {
  const { call } = useAuth();
  const toast = useToast();
  const team = useAsync(() => call("get", "/api/v1/merchant/staff"), []);
  const roles = useAsync(() => call("get", "/api/v1/merchant/roles"), []);
  const [email, setEmail] = useState("");
  const [role, setRole] = useState("support_agent");
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState("");

  const add = async (e) => {
    e.preventDefault(); setBusy(true); setError("");
    try { await call("post", "/api/v1/merchant/staff", { email, role }); toast("Added to the team."); setEmail(""); team.reload(); }
    catch (err) { setError(errMsg(err)); } finally { setBusy(false); }
  };
  const change = async (id, body, msg) => {
    try { await call("put", `/api/v1/merchant/staff/${id}`, body); toast(msg); team.reload(); } catch (err) { toast(errMsg(err), "bad"); team.reload(); }
  };
  const remove = async (m) => {
    if (!confirm(`Remove ${m.email} from the team? They lose access immediately.`)) return;
    try { await call("del", `/api/v1/merchant/staff/${m.tenantMembershipId}`); toast("Removed."); team.reload(); } catch (err) { toast(errMsg(err), "bad"); }
  };

  const codes = (roles.data ?? []).map((r) => r.role);
  return (
    <Page title="Team">
      <form className="adm-card" onSubmit={add}>
        <h2>Add someone</h2>
        <p className="adm-muted">They need an account first: ask them to create one on the sign-in page, then add their email here. Their access starts immediately.</p>
        <div className="adm-row">
          <input type="email" placeholder="name@example.com" aria-label="Email" value={email} onChange={(e) => setEmail(e.target.value)} required />
          <select aria-label="Role" value={role} onChange={(e) => setRole(e.target.value)}>{codes.map((r) => <option key={r} value={r}>{label(r)}</option>)}</select>
          <button className="adm-btn primary" disabled={busy}>Add</button>
        </div>
        {error && <p className="adm-err" role="alert">{error}</p>}
      </form>

      {team.loading && <Spinner />}
      {team.error && <ErrorBox error={team.error} onRetry={team.reload} />}
      {team.data && (
        <div className="adm-card flush">
          <table className="adm-table">
            <thead><tr><th>Person</th><th>Role</th><th>Status</th><th>Added</th><th /></tr></thead>
            <tbody>{team.data.map((m) => (
              <tr key={m.tenantMembershipId}>
                <td>{m.email} {m.isYou && <span className="adm-badge info">You</span>}</td>
                <td>
                  {m.isYou ? label(m.role) : (
                    <select aria-label={`Role for ${m.email}`} value={m.role} onChange={(e) => change(m.tenantMembershipId, { role: e.target.value }, "Role updated.")}>
                      {codes.map((r) => <option key={r} value={r}>{label(r)}</option>)}
                    </select>
                  )}
                </td>
                <td><Badge value={m.status === "Suspended" ? "Cancelled" : "Active"} /> <span className="adm-muted small">{m.status}</span></td>
                <td>{fmtDate(m.createdAtUtc)}</td>
                <td className="r">{!m.isYou && (
                  <span className="adm-row end" style={{ margin: 0 }}>
                    <button className="adm-btn small" onClick={() => change(m.tenantMembershipId, { status: m.status === "Active" ? "Suspended" : "Active" }, m.status === "Active" ? "Suspended." : "Reactivated.")}>{m.status === "Active" ? "Suspend" : "Reactivate"}</button>
                    <button className="adm-btn small danger" onClick={() => remove(m)}>Remove</button>
                  </span>)}</td>
              </tr>))}</tbody>
          </table>
        </div>
      )}

      <div className="adm-card">
        <h2>What each role can do</h2>
        <ul className="adm-list">{codes.map((r) => <li key={r}><span><b>{label(r)}</b><br /><span className="adm-muted small">{ROLE_LABELS[r]?.[1]}</span></span></li>)}</ul>
      </div>
    </Page>
  );
}

const ACTIONS = {
  "staff.added": "Added to the team", "staff.removed": "Removed from the team", "staff.role_changed": "Role changed",
  "staff.suspended": "Access suspended", "staff.reactivated": "Access restored",
};

export function ActivityPage() {
  const { call } = useAuth();
  const { items, next, loading, error, more, reload } = usePaged((cursor) =>
    call("get", `/api/v1/merchant/audit?limit=50${cursor ? `&cursor=${encodeURIComponent(cursor)}` : ""}`), []);
  return (
    <Page title="Activity">
      <p className="adm-muted">A permanent record of sensitive changes: who did what, and when.</p>
      {error && <ErrorBox error={error} onRetry={reload} />}
      {!loading && !error && items.length === 0 && <Empty>Nothing recorded yet.</Empty>}
      {items.length > 0 && (
        <div className="adm-card flush">
          <table className="adm-table">
            <thead><tr><th>When</th><th>Who</th><th>What</th><th>Details</th></tr></thead>
            <tbody>{items.map((a) => (
              <tr key={a.auditEventId}><td>{fmtDate(a.createdAtUtc)}</td><td>{a.actorEmail ?? "System"}</td><td>{ACTIONS[a.action] ?? a.action}</td><td dir="auto">{a.detail}</td></tr>))}</tbody>
          </table>
        </div>
      )}
      {loading && <Spinner />}
      {next && !loading && <button className="adm-btn" onClick={more}>Load more</button>}
    </Page>
  );
}
