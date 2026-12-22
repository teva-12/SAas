import { Link } from "../lib/router.jsx";
import { useAuth } from "./auth.jsx";
import { Badge, Empty, ErrorBox, Page, Spinner, fmtDate, useAsync } from "./ui.jsx";

function Chart({ daily, money }) {
  const days = [];
  for (let i = 13; i >= 0; i--) { const d = new Date(); d.setUTCHours(0, 0, 0, 0); d.setUTCDate(d.getUTCDate() - i); days.push(d.toISOString().slice(0, 10)); }
  const by = Object.fromEntries(daily.map((x) => [x.day, x]));
  const max = Math.max(1, ...days.map((d) => by[d]?.salesMinor ?? 0));
  return (
    <svg viewBox="0 0 560 170" className="adm-chart" role="img" aria-label="Sales over the last 14 days">
      {days.map((d, i) => {
        const v = by[d]?.salesMinor ?? 0, h = Math.round((v / max) * 120), x = 8 + i * 39;
        return (
          <g key={d}>
            <title>{`${d}: ${money(v)} from ${by[d]?.orders ?? 0} orders`}</title>
            <rect x={x} y={130 - h} width="28" height={Math.max(h, v ? 2 : 0)} rx="4" className="bar" />
            {i % 2 === 0 && <text x={x + 14} y="152" textAnchor="middle" className="axis">{d.slice(8)}</text>}
          </g>
        );
      })}
      <line x1="0" x2="560" y1="130" y2="130" className="base" />
    </svg>
  );
}

export function Dashboard() {
  const { call, money, can } = useAuth();
  const { data, error, loading, reload } = useAsync(() => (can("orders.read") ? call("get", "/api/v1/merchant/dashboard") : Promise.resolve(null)), []);
  if (!can("orders.read")) return <Page title="Dashboard"><Empty>Your role does not include order reports.</Empty></Page>;
  if (loading) return <Page title="Dashboard"><Spinner /></Page>;
  if (error) return <Page title="Dashboard"><ErrorBox error={error} onRetry={reload} /></Page>;
  const count = (s) => data.byStatus.find((x) => x.status === s)?.count ?? 0;
  const open = count("Placed") + count("Confirmed") + count("Shipped");
  return (
    <Page title="Dashboard">
      <div className="adm-kpis">
        <div className="adm-kpi"><span>Sales</span><b>{money(data.salesMinor)}</b><small>excluding cancelled and returned</small></div>
        <div className="adm-kpi"><span>Open orders</span><b>{open}</b><small>{count("Placed")} waiting for confirmation</small></div>
        <div className="adm-kpi"><span>Cash to collect</span><b>{money(data.cashToCollectMinor)}</b><small>delivered, not yet recorded</small></div>
        <div className="adm-kpi"><span>Low stock</span><b>{data.lowStockVariants}</b><small>variants with 3 or fewer left</small></div>
      </div>

      <div className="adm-grid2">
        <div className="adm-card"><h2>Sales, last 14 days</h2><Chart daily={data.daily} money={money} /></div>
        <div className="adm-card">
          <h2>Orders by status</h2>
          {data.byStatus.length === 0 ? <Empty>No orders yet.</Empty> : (
            <ul className="adm-list">{data.byStatus.map((s) => <li key={s.status}><Link to={`/admin/orders?status=${s.status}`}><Badge value={s.status} /></Link><b>{s.count}</b></li>)}</ul>
          )}
        </div>
      </div>

      <div className="adm-card">
        <h2>Recent orders</h2>
        {data.recent.length === 0 ? <Empty>Orders will appear here as soon as shoppers check out.</Empty> : (
          <table className="adm-table">
            <thead><tr><th>Order</th><th>Customer</th><th>Status</th><th className="r">Total</th><th>Placed</th></tr></thead>
            <tbody>{data.recent.map((o) => (
              <tr key={o.orderId}>
                <td><Link to={`/admin/orders/${o.orderId}`}>#{o.number}</Link></td><td dir="auto">{o.customerName}</td>
                <td><Badge value={o.status} /></td><td className="r">{money(o.totalMinor)}</td><td>{fmtDate(o.createdAtUtc)}</td>
              </tr>))}</tbody>
          </table>
        )}
      </div>
    </Page>
  );
}
