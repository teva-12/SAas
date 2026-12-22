import { useEffect, useState } from "react";
import { api } from "../lib/api.js";
import { Link } from "../lib/router.jsx";
import { colorHex } from "../lib/i18n.js";
import { useStore } from "./StoreContext.jsx";
import { Tile } from "./Garment.jsx";

export default function Home() {
  const { store, t, money } = useStore();
  const [cats, setCats] = useState([]);
  const [cat, setCat] = useState("");
  const [items, setItems] = useState([]);
  const [next, setNext] = useState(null);
  const [loading, setLoading] = useState(true);

  useEffect(() => { api.get("/api/v1/storefront/categories").then(setCats).catch(() => {}); }, []);

  const load = async (cursor) => {
    setLoading(true);
    const qs = new URLSearchParams({ limit: "12" });
    if (cat) qs.set("category", cat);
    if (cursor) qs.set("cursor", cursor);
    try {
      const page = await api.get(`/api/v1/storefront/products?${qs}`);
      setItems((x) => (cursor ? [...x, ...page.items] : page.items));
      setNext(page.nextCursor);
    } finally { setLoading(false); }
  };
  useEffect(() => { setItems([]); load(null); }, [cat]);

  return (
    <>
      <section className="hero">
        <div>
          <h1>{store.name}</h1>
          <p className="lead">{t.tagline}</p>
          <a className="btn inline" href="#shop">{t.shop}</a>
          {store.freeShippingOverMinor && <p className="sm">{t.freeOver.replace("{amount}", money(store.freeShippingOverMinor))}</p>}
        </div>
        <div className="art">
          {items[0] && <Tile type={items[0].garmentType} color={colorHex(items[0].colors?.[0])} image={items[0].imageUrl} w="62%" />}
        </div>
      </section>

      <section className="shop" id="shop">
        <div className="tabs" role="tablist">
          <button role="tab" aria-selected={cat === ""} className={"tab" + (cat === "" ? " on" : "")} onClick={() => setCat("")}>{t.all}</button>
          {cats.map((c) => (
            <button key={c.categoryId} role="tab" aria-selected={cat === c.slug} className={"tab" + (cat === c.slug ? " on" : "")} onClick={() => setCat(c.slug)}>{c.name}</button>
          ))}
        </div>
        {!loading && items.length === 0 && <p className="muted">{t.none}</p>}
        <div className="grid">
          {items.map((p) => (
            <Link key={p.productId} to={`/p/${p.slug}`} className="card">
              <Tile type={p.garmentType} color={colorHex(p.colors?.[0])} image={p.imageUrl} alt={p.name} />
              <span className="cn">{p.name}</span>
              <span className="cp">{t.from} {money(p.priceFromMinor)}</span>
              <span className="dots">{(p.colors ?? []).map((c) => <i key={c} style={{ background: colorHex(c) }} />)}</span>
            </Link>
          ))}
        </div>
        {next && <button className="btn ghost inline" onClick={() => load(next)} disabled={loading}>{t.loadMore}</button>}
      </section>
    </>
  );
}
