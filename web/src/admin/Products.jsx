import { useEffect, useState } from "react";
import { Link, navigate } from "../lib/router.jsx";
import { useAuth } from "./auth.jsx";
import { Badge, Empty, ErrorBox, Page, Spinner, errMsg, fmtDate, fromMinor, slugify, toMinor, useAsync, usePaged, useToast } from "./ui.jsx";

const GARMENTS = [["", "No try-on"], ["top", "Top, shirt or jacket"], ["dress", "Dress or abaya"], ["pants", "Trousers"], ["skirt", "Skirt"]];

export function ProductsPage() {
  const { call, money, can } = useAuth();
  const [status, setStatus] = useState("");
  const [q, setQ] = useState("");
  const [term, setTerm] = useState("");
  useEffect(() => { const id = setTimeout(() => setTerm(q.trim()), 300); return () => clearTimeout(id); }, [q]);
  const { items, next, loading, error, more, reload } = usePaged((cursor) => {
    const qs = new URLSearchParams({ limit: "25" });
    if (status) qs.set("status", status);
    if (term) qs.set("q", term);
    if (cursor) qs.set("cursor", cursor);
    return call("get", `/api/v1/merchant/products?${qs}`);
  }, [status, term]);

  return (
    <Page title="Products" actions={can("catalog.write") && <Link to="/admin/products/new" className="adm-btn primary">New product</Link>}>
      <div className="adm-toolbar">
        <div className="adm-tabs" role="tablist">
          {["", "Draft", "Active", "Archived"].map((s) => <button key={s} role="tab" aria-selected={status === s} className={"adm-tab" + (status === s ? " on" : "")} onClick={() => setStatus(s)}>{s || "All"}</button>)}
        </div>
        <input className="adm-search" type="search" placeholder="Search by name or slug" aria-label="Search products" value={q} onChange={(e) => setQ(e.target.value)} />
      </div>
      {error && <ErrorBox error={error} onRetry={reload} />}
      {!loading && !error && items.length === 0 && <Empty>No products yet. Create the first one to start selling.</Empty>}
      {items.length > 0 && (
        <div className="adm-card flush">
          <table className="adm-table">
            <thead><tr><th>Product</th><th>Status</th><th className="r">Variants</th><th className="r">From</th><th>Created</th></tr></thead>
            <tbody>{items.map((p) => (
              <tr key={p.productId}>
                <td><Link to={`/admin/products/${p.productId}`}><b dir="auto">{p.name}</b></Link><br /><small className="adm-muted">{p.slug}</small></td>
                <td><Badge value={p.status} /></td><td className="r">{p.variantCount}</td><td className="r">{p.priceFromMinor != null ? money(p.priceFromMinor) : "-"}</td><td>{fmtDate(p.createdAtUtc)}</td>
              </tr>))}</tbody>
          </table>
        </div>
      )}
      {loading && <Spinner />}
      {next && !loading && <button className="adm-btn" onClick={more}>Load more</button>}
    </Page>
  );
}

const blankRow = () => ({ sku: "", size: "", color: "", price: "", compare: "" });
const variantBody = (r) => ({ sku: r.sku.trim(), size: r.size.trim() || null, color: r.color.trim() || null, priceMinor: toMinor(r.price), compareAtPriceMinor: r.compare.trim() === "" ? null : toMinor(r.compare) });

export function ProductEditor({ id }) {
  const isNew = id === "new";
  const { call, can, currency } = useAuth();
  const toast = useToast();
  const writable = can("catalog.write");
  const cats = useAsync(() => call("get", "/api/v1/merchant/categories"), []);
  const prod = useAsync(() => (isNew ? Promise.resolve(null) : call("get", `/api/v1/merchant/products/${id}`)), [id]);
  const [f, setF] = useState({ name: "", slug: "", description: "", categoryId: "", garmentType: "" });
  const [slugTouched, setSlugTouched] = useState(false);
  const [rows, setRows] = useState([blankRow()]);
  const [busy, setBusy] = useState(false);
  const [newCat, setNewCat] = useState(null);
  const p = prod.data;

  useEffect(() => { if (p) setF({ name: p.name, slug: p.slug, description: p.description ?? "", categoryId: p.categoryId ?? "", garmentType: p.garmentType ?? "" }); }, [p]);
  const set = (k) => (e) => setF((x) => ({ ...x, [k]: e.target.value }));

  const guard = async (fn, okMsg) => {
    setBusy(true);
    try { const r = await fn(); if (okMsg) toast(okMsg); return r; } catch (e) { toast(errMsg(e), "bad"); } finally { setBusy(false); }
  };

  const create = (e) => {
    e.preventDefault();
    return guard(async () => {
      const res = await call("post", "/api/v1/merchant/products", {
        name: f.name, slug: f.slug, description: f.description || null, categoryId: f.categoryId || null, garmentType: f.garmentType || null,
        variants: rows.filter((r) => r.sku.trim()).map(variantBody),
      });
      toast("Product created as a draft."); navigate(`/admin/products/${res.productId}`);
    });
  };
  const save = (e) => {
    e.preventDefault();
    return guard(async () => { await call("put", `/api/v1/merchant/products/${id}`, { name: f.name, description: f.description || null, categoryId: f.categoryId || null, garmentType: f.garmentType || null }); prod.reload(); }, "Product saved.");
  };
  const act = (step, msg) => guard(async () => { await call("post", `/api/v1/merchant/products/${id}/${step}`); prod.reload(); }, msg);

  const addCategory = () => guard(async () => {
    const c = await call("post", "/api/v1/merchant/categories", { name: newCat.name, slug: newCat.slug || slugify(newCat.name), sortOrder: 0 });
    cats.reload(); setF((x) => ({ ...x, categoryId: c.categoryId })); setNewCat(null);
  }, "Category added.");

  if (!isNew && prod.loading) return <Page title="Product"><Spinner /></Page>;
  if (!isNew && prod.error) return <Page title="Product">{prod.error.status === 404 ? <Empty>This product does not exist.</Empty> : <ErrorBox error={prod.error} onRetry={prod.reload} />}<Link to="/admin/products">Back to products</Link></Page>;

  return (
    <Page title={isNew ? "New product" : f.name || "Product"} actions={!isNew && <Badge value={p.status} />}>
      <Link to="/admin/products" className="adm-back">← All products</Link>

      <form className="adm-card" onSubmit={isNew ? create : save}>
        <h2>Details</h2>
        <label className="adm-fld">Name<input dir="auto" value={f.name} maxLength={200} required disabled={!writable}
          onChange={(e) => { set("name")(e); if (isNew && !slugTouched) setF((x) => ({ ...x, name: e.target.value, slug: slugify(e.target.value) })); }} /></label>
        {isNew && <label className="adm-fld">Web address (slug)<input value={f.slug} pattern="[a-z0-9]+(-[a-z0-9]+)*" title="Lowercase letters, digits and single hyphens" required onChange={(e) => { setSlugTouched(true); set("slug")(e); }} /></label>}
        <label className="adm-fld">Description<textarea dir="auto" rows="4" value={f.description} onChange={set("description")} disabled={!writable} /></label>
        <div className="adm-grid2">
          <label className="adm-fld">Category
            <select value={f.categoryId} onChange={set("categoryId")} disabled={!writable}>
              <option value="">No category</option>{(cats.data ?? []).map((c) => <option key={c.categoryId} value={c.categoryId}>{c.name}</option>)}
            </select>
            {writable && !newCat && <button type="button" className="adm-link" onClick={() => setNewCat({ name: "", slug: "" })}>Add a category</button>}
          </label>
          <label className="adm-fld">Live try-on
            <select value={f.garmentType} onChange={set("garmentType")} disabled={!writable}>{GARMENTS.map(([k, l]) => <option key={k} value={k}>{l}</option>)}</select>
            <span className="adm-muted small">Shoppers can try this piece on with their camera.</span>
          </label>
        </div>
        {newCat && (
          <div className="adm-row">
            <input placeholder="Category name" dir="auto" value={newCat.name} onChange={(e) => setNewCat({ name: e.target.value, slug: slugify(e.target.value) })} />
            <input placeholder="slug" value={newCat.slug} onChange={(e) => setNewCat({ ...newCat, slug: e.target.value })} />
            <button type="button" className="adm-btn" disabled={busy || !newCat.name.trim() || !newCat.slug.trim()} onClick={addCategory}>Add</button>
            <button type="button" className="adm-link" onClick={() => setNewCat(null)}>Cancel</button>
          </div>
        )}

        {isNew && (
          <>
            <h2>Variants</h2>
            <p className="adm-muted">One row per size and colour. Prices are in {currency}. You can add more later.</p>
            <VariantGrid rows={rows} setRows={setRows} />
          </>
        )}
        {writable && <button className="adm-btn primary" disabled={busy}>{busy ? "Saving..." : isNew ? "Create product" : "Save changes"}</button>}
      </form>

      {!isNew && (
        <>
          <div className="adm-card adm-row">
            {writable && p.status !== "Active" && <button className="adm-btn primary" disabled={busy} onClick={() => act("publish", "Published: shoppers can see it now.")}>Publish</button>}
            {writable && p.status === "Active" && <button className="adm-btn" disabled={busy} onClick={() => act("unpublish", "Moved back to draft.")}>Unpublish</button>}
            {writable && p.status !== "Archived" && <button className="adm-btn danger" disabled={busy} onClick={() => act("archive", "Archived.")}>Archive</button>}
            <span className="adm-muted">Publishing needs at least one active variant.</span>
          </div>
          <Variants p={p} writable={writable} onChanged={prod.reload} />
          <Images p={p} writable={writable} onChanged={prod.reload} />
        </>
      )}
    </Page>
  );
}

function VariantGrid({ rows, setRows }) {
  const upd = (i, k) => (e) => setRows((r) => r.map((x, j) => (j === i ? { ...x, [k]: e.target.value } : x)));
  return (
    <div className="adm-vgrid">
      <div className="adm-vhead"><span>SKU</span><span>Size</span><span>Color</span><span>Price</span><span>Compare at</span><span /></div>
      {rows.map((r, i) => (
        <div className="adm-vrow" key={i}>
          <input aria-label="SKU" value={r.sku} onChange={upd(i, "sku")} />
          <input aria-label="Size" value={r.size} onChange={upd(i, "size")} maxLength={32} />
          <input aria-label="Color" value={r.color} onChange={upd(i, "color")} maxLength={32} />
          <input aria-label="Price" type="number" min="0.01" step="0.01" value={r.price} onChange={upd(i, "price")} />
          <input aria-label="Compare at price" type="number" min="0" step="0.01" value={r.compare} onChange={upd(i, "compare")} />
          <button type="button" className="adm-x" aria-label="Remove row" onClick={() => setRows((x) => (x.length > 1 ? x.filter((_, j) => j !== i) : x))}>×</button>
        </div>
      ))}
      <button type="button" className="adm-link" onClick={() => setRows((r) => [...r, { ...blankRow(), color: r.at(-1)?.color ?? "", price: r.at(-1)?.price ?? "" }])}>Add another variant</button>
    </div>
  );
}

function Variants({ p, writable, onChanged }) {
  const { call, currency } = useAuth();
  const toast = useToast();
  const [row, setRow] = useState(blankRow());
  const [busy, setBusy] = useState(false);
  const add = async (e) => {
    e.preventDefault(); setBusy(true);
    try { await call("post", `/api/v1/merchant/products/${p.productId}/variants`, variantBody(row)); toast("Variant added."); setRow(blankRow()); onChanged(); }
    catch (err) { toast(err.status === 409 ? "That SKU is already in use." : errMsg(err), "bad"); } finally { setBusy(false); }
  };
  return (
    <div className="adm-card">
      <h2>Variants ({p.variants.length})</h2>
      <p className="adm-muted">Prices in {currency}. Stock is managed in Inventory.</p>
      <div className="adm-vgrid">
        <div className="adm-vhead"><span>SKU</span><span>Size</span><span>Color</span><span>Price</span><span>Compare at</span><span>Active</span><span /></div>
        {p.variants.map((v) => <VariantRow key={v.variantId + v.priceMinor + v.isActive} p={p} v={v} writable={writable} onChanged={onChanged} />)}
      </div>
      {writable && (
        <form onSubmit={add} className="adm-vrow add">
          <input aria-label="SKU" placeholder="New SKU" value={row.sku} onChange={(e) => setRow({ ...row, sku: e.target.value })} required />
          <input aria-label="Size" placeholder="Size" value={row.size} onChange={(e) => setRow({ ...row, size: e.target.value })} />
          <input aria-label="Color" placeholder="Color" value={row.color} onChange={(e) => setRow({ ...row, color: e.target.value })} />
          <input aria-label="Price" type="number" min="0.01" step="0.01" placeholder="Price" value={row.price} onChange={(e) => setRow({ ...row, price: e.target.value })} required />
          <input aria-label="Compare at price" type="number" min="0" step="0.01" placeholder="Compare at" value={row.compare} onChange={(e) => setRow({ ...row, compare: e.target.value })} />
          <button className="adm-btn small primary" disabled={busy}>Add</button>
        </form>
      )}
    </div>
  );
}

function VariantRow({ p, v, writable, onChanged }) {
  const { call } = useAuth();
  const toast = useToast();
  const [r, setR] = useState({ size: v.size ?? "", color: v.color ?? "", price: fromMinor(v.priceMinor), compare: fromMinor(v.compareAtPriceMinor), active: v.isActive });
  const [busy, setBusy] = useState(false);
  const dirty = r.size !== (v.size ?? "") || r.color !== (v.color ?? "") || r.price !== fromMinor(v.priceMinor) || r.compare !== fromMinor(v.compareAtPriceMinor) || r.active !== v.isActive;
  const url = `/api/v1/merchant/products/${p.productId}/variants/${v.variantId}`;
  const save = async () => {
    setBusy(true);
    try { await call("put", url, { size: r.size.trim() || null, color: r.color.trim() || null, priceMinor: toMinor(r.price), compareAtPriceMinor: r.compare.trim() === "" ? null : toMinor(r.compare), isActive: r.active }); toast("Variant saved."); onChanged(); }
    catch (e) { toast(errMsg(e), "bad"); } finally { setBusy(false); }
  };
  const del = async () => {
    if (!confirm(`Delete ${v.sku}?`)) return;
    setBusy(true);
    try { await call("del", url); toast("Variant deleted."); onChanged(); } catch (e) { toast(errMsg(e), "bad"); } finally { setBusy(false); }
  };
  return (
    <div className="adm-vrow">
      <span className="sku">{v.sku}</span>
      <input aria-label="Size" value={r.size} onChange={(e) => setR({ ...r, size: e.target.value })} disabled={!writable} />
      <input aria-label="Color" value={r.color} onChange={(e) => setR({ ...r, color: e.target.value })} disabled={!writable} />
      <input aria-label="Price" type="number" min="0.01" step="0.01" value={r.price} onChange={(e) => setR({ ...r, price: e.target.value })} disabled={!writable} />
      <input aria-label="Compare at price" type="number" min="0" step="0.01" value={r.compare} onChange={(e) => setR({ ...r, compare: e.target.value })} disabled={!writable} />
      <input aria-label="Active" type="checkbox" checked={r.active} onChange={(e) => setR({ ...r, active: e.target.checked })} disabled={!writable} />
      {writable && <span className="adm-row"><button className="adm-btn small primary" disabled={busy || !dirty} onClick={save}>Save</button><button className="adm-btn small danger" disabled={busy} onClick={del}>Delete</button></span>}
    </div>
  );
}

function Images({ p, writable, onChanged }) {
  const { call } = useAuth();
  const toast = useToast();
  const [url, setUrl] = useState("");
  const [alt, setAlt] = useState("");
  const add = async (e) => {
    e.preventDefault();
    try { await call("post", `/api/v1/merchant/products/${p.productId}/images`, { url, altText: alt || null, sortOrder: p.images.length }); setUrl(""); setAlt(""); toast("Image added."); onChanged(); }
    catch (err) { toast(errMsg(err), "bad"); }
  };
  const del = async (id) => { try { await call("del", `/api/v1/merchant/products/${p.productId}/images/${id}`); onChanged(); } catch (err) { toast(errMsg(err), "bad"); } };
  return (
    <div className="adm-card">
      <h2>Images</h2>
      <p className="adm-muted">Paste a secure (https) image address. Direct uploads come later. Without an image, shoppers see a coloured silhouette.</p>
      <div className="adm-thumbs">{p.images.map((i) => (
        <figure key={i.imageId}><img src={i.url} alt={i.altText ?? ""} />{writable && <button className="adm-x" aria-label="Remove image" onClick={() => del(i.imageId)}>×</button>}</figure>))}</div>
      {writable && p.images.length < 10 && (
        <form onSubmit={add} className="adm-row">
          <input type="url" placeholder="https://..." value={url} onChange={(e) => setUrl(e.target.value)} required />
          <input placeholder="Description (optional)" dir="auto" value={alt} onChange={(e) => setAlt(e.target.value)} />
          <button className="adm-btn small primary">Add image</button>
        </form>
      )}
    </div>
  );
}
