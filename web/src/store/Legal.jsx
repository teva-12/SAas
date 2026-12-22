import { LEGAL } from "../lib/i18n.js";
import { Link } from "../lib/router.jsx";
import { useStore } from "./StoreContext.jsx";

export default function Legal({ kind }) {
  const { lang, store, t } = useStore();
  const doc = LEGAL[lang][kind];
  return (
    <div className="wrap legal">
      <Link to="/" className="back">← {t.back}</Link>
      <h1>{doc.title}</h1>
      {doc.sections.map(([h, body]) => (
        <section key={h}><h2>{h}</h2><p>{body.replace("{store}", store.name)}</p></section>
      ))}
      <p className="muted sm">{LEGAL[lang].note}</p>
    </div>
  );
}
