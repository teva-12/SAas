import { Link, usePath } from "../lib/router.jsx";
import { AuthProvider, useAuth } from "./auth.jsx";
import { CreateStore, Login } from "./Login.jsx";
import { Dashboard } from "./Dashboard.jsx";
import { OrderDetail, OrdersPage } from "./Orders.jsx";
import { ProductEditor, ProductsPage } from "./Products.jsx";
import { InventoryPage } from "./Inventory.jsx";
import { SettingsPage } from "./Settings.jsx";
import { ActivityPage, TeamPage } from "./Team.jsx";
import { NavLink, ToastProvider } from "./ui.jsx";
import "./admin.css";

function Shell({ path }) {
  const { ready, token, tenants, tenantId, current, me, selectTenant, logout, can } = useAuth();
  if (!ready) return <div className="adm-center">Loading...</div>;
  if (!token) return <Login />;
  if (tenants.length === 0) return <CreateStore />;
  if (!me) return <div className="adm-center"><div>Loading your store...<br /><button className="adm-link" onClick={logout}>Sign out</button></div></div>;

  const route = path.split("?")[0].replace(/\/+$/, "") || "/admin";
  const parts = route.split("/").filter(Boolean); // ["admin", section, id]
  let page;
  if (parts[1] === "orders") page = parts[2] ? <OrderDetail id={parts[2]} /> : <OrdersPage path={path} />;
  else if (parts[1] === "products") page = parts[2] ? <ProductEditor id={parts[2]} /> : <ProductsPage />;
  else if (parts[1] === "inventory") page = <InventoryPage />;
  else if (parts[1] === "settings") page = <SettingsPage />;
  else if (parts[1] === "team" && can("staff.invite")) page = <TeamPage />;
  else if (parts[1] === "activity" && can("staff.invite")) page = <ActivityPage />;
  else page = <Dashboard />;

  const store = `http://${current.slug}.localhost${location.port ? ":" + location.port : ""}`;
  return (
    <div className="adm-shell">
      <aside className="adm-side">
        <div className="adm-brand">Merchant</div>
        {tenants.length > 1
          ? <select aria-label="Store" value={tenantId} onChange={(e) => selectTenant(e.target.value)}>{tenants.map((t) => <option key={t.tenantId} value={t.tenantId}>{t.name}</option>)}</select>
          : <div className="adm-store" dir="auto">{current.name}</div>}
        <nav>
          <NavLink to="/admin" current={route}>Dashboard</NavLink>
          {can("orders.read") && <NavLink to="/admin/orders" current={route}>Orders</NavLink>}
          {can("catalog.read") && <NavLink to="/admin/products" current={route}>Products</NavLink>}
          {can("catalog.read") && <NavLink to="/admin/inventory" current={route}>Inventory</NavLink>}
          {can("catalog.read") && <NavLink to="/admin/settings" current={route}>Settings</NavLink>}
          {can("staff.invite") && <NavLink to="/admin/team" current={route}>Team</NavLink>}
          {can("staff.invite") && <NavLink to="/admin/activity" current={route}>Activity</NavLink>}
        </nav>
        <div className="adm-foot">
          <a href={store} target="_blank" rel="noreferrer">View storefront</a>
          <span className="adm-muted">Role: {me.role}</span>
          <button className="adm-link" onClick={logout}>Sign out</button>
          <Link to="/" className="adm-muted">Demo hub</Link>
        </div>
      </aside>
      <main className="adm-main">{page}</main>
    </div>
  );
}

export default function Admin() {
  const path = usePath();
  return <AuthProvider><ToastProvider><Shell path={path} /></ToastProvider></AuthProvider>;
}
