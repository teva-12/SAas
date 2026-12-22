const STORES = [
  { slug: "nile-atelier", name: "Nile Atelier", note: "Women's wear, English storefront", email: "owner@nile-atelier.demo" },
  { slug: "cairo-street", name: "Cairo Street", note: "Streetwear for men, English storefront", email: "owner@cairo-street.demo" },
  { slug: "zilal-modest", name: "ظلال | أزياء محتشمة", note: "Modest fashion, Arabic storefront (RTL)", email: "owner@zilal.demo" },
];

export default function Landing() {
  const port = location.port ? `:${location.port}` : "";
  return (
    <main className="wrap hub">
      <h1>Demo stores</h1>
      <p className="lead">Three fictional stores running on the same platform, each isolated from the others. Open a storefront, place a cash-on-delivery order, and try a piece on with your camera.</p>
      <div className="stores">
        {STORES.map((s) => (
          <a key={s.slug} className="store-card" href={`http://${s.slug}.localhost${port}/`}>
            <b dir="auto">{s.name}</b>
            <span>{s.note}</span>
            <small>Merchant login: {s.email}</small>
          </a>
        ))}
      </div>
      <p><a className="btn inline" href="/admin">Open the merchant dashboard</a></p>
      <p className="muted">Demo password for every merchant: Demo#Pass2026. <a href="/lab">Open the standalone try-on lab</a>.</p>
    </main>
  );
}
