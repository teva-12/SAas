import { useState } from "react";
import { CONSENT } from "../lib/i18n.js";
import { useStore } from "./StoreContext.jsx";

// Consent is remembered per browser and per version: bump the version if the wording changes materially.
const KEY = "consent:camera:v1";
export const hasConsent = () => { try { return localStorage.getItem(KEY) === "yes"; } catch { return false; } };
export const giveConsent = () => { try { localStorage.setItem(KEY, "yes"); } catch { /* stays for this page only */ } };

export function CameraConsent({ onAccept, onCancel }) {
  const { lang } = useStore();
  const c = CONSENT[lang];
  const [agreed, setAgreed] = useState(false);
  return (
    <div className="consent">
      <h2>{c.title}</h2>
      <ul>{c.points.map((x) => <li key={x}>{x}</li>)}</ul>
      <label className="check"><input type="checkbox" checked={agreed} onChange={(e) => setAgreed(e.target.checked)} /> {c.check}</label>
      <div className="row">
        <button className="btn ghost" onClick={onCancel}>{c.cancel}</button>
        <button className="btn" disabled={!agreed} onClick={() => { giveConsent(); onAccept(); }}>{c.accept}</button>
      </div>
    </div>
  );
}
