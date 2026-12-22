import { lazy, Suspense, useEffect, useMemo, useState } from "react";
import { api } from "../lib/api.js";
import { Link } from "../lib/router.jsx";
import { colorHex, colorLabel } from "../lib/i18n.js";
import { useStore } from "./StoreContext.jsx";
import { Tile } from "./Garment.jsx";
import { CameraConsent, hasConsent } from "./Consent.jsx";

const TryOn = lazy(() => import("../TryOn.jsx")); // the camera engine only loads when someone asks for it
const ORDER = ["XS", "S", "M", "L", "XL", "XXL"];

export default function Product({ slug }) {
  const { t, lang, money, addToCart } = useStore();
  const [p, setP] = useState(undefined); // undefined = loading, null = missing
  const [color, setColor] = useState(null);
  const [size, setSize] = useState(null);
  const [warn, setWarn] = useState(false);
  const [tryOn, setTryOn] = useState(false);
  const [picked, setPicked] = useState("");
  const [consented, setConsented] = useState(hasConsent());

  useEffect(() => {
    setP(undefined); setSize(null); setWarn(false);
    api.get(`/api/v1/storefront/products/${encodeURIComponent(slug)}`)
      .then((d) => { setP(d); setColor(d.variants[0].color ?? null); })
      .catch(() => setP(null));
  }, [slug]);

  const colors = useMemo(() => (p ? [...new Set(p.variants.map((v) => v.color).filter(Boolean))] : []), [p]);
  const sizes = useMemo(
    () => (p ? p.variants.filter((v) => (v.color ?? null) === color).sort((a, b) => ORDER.indexOf(a.size) - ORDER.indexOf(b.size)) : []),
    [p, color],
  );

  if (p === undefined) return <div className="wrap muted">...</div>;
  if (p === null) return <div className="wrap"><p>{t.productMissing}</p><Link to="/">{t.back}</Link></div>;

  const variant = sizes.find((v) => v.size === size) ?? null;
  const shown = variant ?? sizes[0];
  const hex = colorHex(color);

  const add = () => {
    if (!variant) { setWarn(true); return; }
    if (variant.inStock) addToCart(variant.variantId);
  };
  const useSize = (sz) => {
    const v = sizes.find((x) => x.size === sz && x.inStock);
    if (v) { setSize(sz); setWarn(false); setPicked(`${t.sizeChosen}: ${sz}`); } else setPicked(`${sz}: ${t.out}`);
  };

  return (
    <div className="wrap pdp">
      <Link to="/" className="back">← {t.back}</Link>
      <div className="pgrid">
        <Tile type={p.garmentType} color={hex} image={p.images?.[0]?.url} alt={p.name} w="62%" />
        <div className="info">
          <h1>{p.name}</h1>
          <p className="price">
            {money(shown.priceMinor)}
            {shown.compareAtPriceMinor && <s>{money(shown.compareAtPriceMinor)}</s>}
          </p>
          {p.description && <p className="desc">{p.description}</p>}

          {colors.length > 0 && (
            <>
              <p className="lb">{t.color}: {colorLabel(color, lang)}</p>
              <div className="sw">
                {colors.map((c) => (
                  <button key={c} className={"swatch" + (c === color ? " on" : "")} style={{ background: colorHex(c) }} aria-label={colorLabel(c, lang)} aria-pressed={c === color}
                    onClick={() => { setColor(c); setSize(null); }} />
                ))}
              </div>
            </>
          )}

          <p className="lb">{t.size}</p>
          <div className="sz">
            {sizes.map((v) => (
              <button key={v.variantId} className={"pill" + (v.size === size ? " on" : "")} disabled={!v.inStock} aria-pressed={v.size === size}
                onClick={() => { setSize(v.size); setWarn(false); }}>{v.size}</button>
            ))}
          </div>
          {warn && <p className="err" role="alert">{t.pickSize}</p>}
          {picked && <p className="sm">{picked}</p>}

          <button className="btn" onClick={add} disabled={variant && !variant.inStock}>{variant && !variant.inStock ? t.out : t.add}</button>
          {p.garmentType && <button className="btn ghost" onClick={() => setTryOn(true)}>{t.tryOn}</button>}
        </div>
      </div>

      {tryOn && (
        <div className="ov" onClick={() => setTryOn(false)}>
          <div className="dlg wide" role="dialog" aria-modal="true" aria-label={t.tryOn} onClick={(e) => e.stopPropagation()}>
            <button className="x" aria-label={t.close} onClick={() => setTryOn(false)}>×</button>
            {consented ? (
              <Suspense fallback={<p className="muted">...</p>}>
                <TryOn garments={[{ id: p.productId, name: p.name, type: p.garmentType, color: hex }]} onUseSize={useSize} useSizeLabel={t.useSize} />
              </Suspense>
            ) : <CameraConsent onAccept={() => setConsented(true)} onCancel={() => setTryOn(false)} />}
          </div>
        </div>
      )}
    </div>
  );
}
