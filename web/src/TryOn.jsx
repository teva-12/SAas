import { useEffect, useRef, useState } from "react";
import { FilesetResolver, PoseLandmarker } from "@mediapipe/tasks-vision";
import { GARMENTS, SHAPES } from "./garments.js";
import { median, recommendSize } from "./sizing.js";

const VISIBLE = 0.5; // minimum landmark visibility to trust a point
const SAMPLES = 40; // frames collected for one size measurement
const SMOOTHING = 0.6; // 0..1, higher follows the body faster but jitters more
const NOSE_TO_ANKLE = 0.86; // nose-to-ankle is about 86% of standing height (rough average)

const mid = (a, b) => ({ x: (a.x + b.x) / 2, y: (a.y + b.y) / 2 });
const dist = (a, b) => Math.hypot(a.x - b.x, a.y - b.y);
const ok = (...pts) => pts.every((p) => p && p.v >= VISIBLE);
const PATHS = {};

// Work out where a garment goes on the body: anchor point, width, height and rotation (all in pixels).
function fit(type, p) {
  const { ls, rs, lh, rh, lk, rk, la, ra } = p;
  const sh = mid(ls, rs);
  const hp = mid(lh, rh);
  const torso = dist(sh, hp);
  const shoulderAngle = Math.atan2(ls.y - rs.y, ls.x - rs.x);
  const hipAngle = Math.atan2(lh.y - rh.y, lh.x - rh.x);
  const knees = ok(lk, rk) ? mid(lk, rk) : null;
  const ankles = ok(la, ra) ? mid(la, ra) : null;

  if (type === "top") {
    if (!ok(ls, rs)) return { hint: "Step back so your shoulders are in view." };
    const len = ok(lh, rh) ? torso : dist(ls, rs) * 1.35; // desk distance: hips are out of frame, so estimate the torso
    return { C: sh, W: dist(ls, rs), H: len * 1.1, theta: shoulderAngle };
  }
  if (type === "dress") {
    if (!ok(ls, rs, lh, rh)) return { hint: "Step back so your shoulders and hips are in view." };
    const end = knees || { x: hp.x, y: hp.y + torso * 0.9 };
    return { C: sh, W: dist(ls, rs) * 1.05, H: dist(sh, end) * 1.05, theta: shoulderAngle };
  }
  if (type === "pants") {
    if (!ok(lh, rh, la, ra)) return { hint: "Step back so your hips and ankles are in view." };
    return { C: { x: hp.x, y: hp.y - torso * 0.12 }, W: dist(lh, rh) * 1.25, H: dist(hp, ankles) * 1.08, theta: hipAngle };
  }
  if (!ok(lh, rh)) return { hint: "Step back so your hips are in view." };
  const end = knees || { x: hp.x, y: hp.y + torso * 0.8 };
  return { C: { x: hp.x, y: hp.y - torso * 0.12 }, W: dist(lh, rh) * 1.3, H: dist(hp, end), theta: hipAngle };
}

function draw(ctx, shape, type, color, f) {
  PATHS[type] ||= new Path2D(shape.d);
  ctx.save();
  ctx.translate(f.C.x, f.C.y);
  ctx.rotate(f.theta);
  ctx.scale(f.W / (shape.xr - shape.xl), f.H / (shape.yb - shape.yt));
  ctx.translate(-(shape.xl + shape.xr) / 2, -shape.yt);
  ctx.globalAlpha = 0.86;
  ctx.fillStyle = color;
  ctx.fill(PATHS[type]);
  const shade = ctx.createLinearGradient(0, shape.yt, 0, shape.yb); // lighter at the top, deeper toward the hem
  shade.addColorStop(0, "rgba(255,255,255,0.16)");
  shade.addColorStop(1, "rgba(0,0,0,0.24)");
  ctx.fillStyle = shade;
  ctx.fill(PATHS[type]);
  ctx.globalAlpha = 1;
  ctx.lineJoin = "round";
  ctx.lineWidth = 0.9;
  ctx.strokeStyle = "rgba(0,0,0,0.3)";
  ctx.stroke(PATHS[type]);
  ctx.restore();
}

/**
 * Live try-on. Props: garments (list of {id,name,type,color}), onUseSize(size) called when the shopper accepts
 * the suggested size, and title. With a single garment the picker is hidden (product page mode).
 */
export default function TryOn({ garments = GARMENTS, onUseSize, useSizeLabel = "Use this size" }) {
  const videoRef = useRef(null);
  const canvasRef = useRef(null);
  const s = useRef({ lm: null, stream: null, raf: 0, run: false, smooth: null, last: -1, samples: [], measuring: false, hint: "", garment: garments[0], height: 170 });
  const [status, setStatus] = useState("idle"); // idle | loading | live | error
  const [hint, setHint] = useState("");
  const [garmentId, setGarmentId] = useState(garments[0].id);
  const [height, setHeight] = useState(170);
  const [progress, setProgress] = useState(null);
  const [result, setResult] = useState(null);
  const [error, setError] = useState("");

  s.current.garment = garments.find((g) => g.id === garmentId) ?? garments[0]; // follows prop changes such as a new colour
  useEffect(() => { s.current.height = Number(height) || 170; }, [height]);
  useEffect(() => () => { stop(); s.current.lm?.close(); }, []);

  const say = (m) => { if (s.current.hint !== m) { s.current.hint = m; setHint(m); } };

  function stop() {
    const c = s.current;
    c.run = false;
    c.measuring = false;
    cancelAnimationFrame(c.raf);
    c.stream?.getTracks().forEach((t) => t.stop());
    c.stream = null;
    if (videoRef.current) videoRef.current.srcObject = null;
    const cv = canvasRef.current;
    cv?.getContext("2d").clearRect(0, 0, cv.width, cv.height);
  }

  async function start() {
    const c = s.current;
    setStatus("loading");
    setError("");
    setResult(null);
    try {
      if (!c.lm) {
        const files = await FilesetResolver.forVisionTasks("/wasm");
        const make = (delegate) => PoseLandmarker.createFromOptions(files, {
          baseOptions: { modelAssetPath: "/models/pose_landmarker_lite.task", delegate },
          runningMode: "VIDEO",
          numPoses: 1,
        });
        try { c.lm = await make("GPU"); } catch { c.lm = await make("CPU"); }
      }
      c.stream = await navigator.mediaDevices.getUserMedia({ video: { facingMode: "user", width: { ideal: 1280 }, height: { ideal: 720 } }, audio: false });
      const v = videoRef.current;
      v.srcObject = c.stream;
      await v.play();
      canvasRef.current.width = v.videoWidth;
      canvasRef.current.height = v.videoHeight;
      c.run = true;
      c.smooth = null;
      setStatus("live");
      loop();
    } catch (e) {
      stop();
      setError(e.name === "NotAllowedError"
        ? "Camera access was blocked. Allow the camera for this site in your browser, then try again."
        : "Could not start the try-on: " + e.message);
      setStatus("error");
    }
  }

  function loop() {
    const c = s.current;
    if (!c.run) return;
    const v = videoRef.current;
    if (v.readyState >= 2 && v.currentTime !== c.last) {
      c.last = v.currentTime;
      frame(c.lm.detectForVideo(v, performance.now()));
    }
    c.raf = requestAnimationFrame(loop);
  }

  function frame(res) {
    const c = s.current;
    const cv = canvasRef.current;
    const ctx = cv.getContext("2d");
    ctx.clearRect(0, 0, cv.width, cv.height);

    const raw = res.landmarks?.[0];
    if (!raw) { say("No person detected. Step into view."); return; }

    c.smooth = raw.map((p, i) => {
      const x = p.x * cv.width, y = p.y * cv.height, o = c.smooth?.[i];
      const v = x < 0 || x > cv.width || y < 0 || y > cv.height ? 0 : (p.visibility ?? 0); // off-screen points are guesses
      return o ? { x: o.x + (x - o.x) * SMOOTHING, y: o.y + (y - o.y) * SMOOTHING, v } : { x, y, v };
    });
    const L = c.smooth;
    const pts = { nose: L[0], ls: L[11], rs: L[12], lh: L[23], rh: L[24], lk: L[25], rk: L[26], la: L[27], ra: L[28] };

    const g = c.garment;
    const f = fit(g.type, pts);
    if (f.hint) say(f.hint);
    else { draw(ctx, SHAPES[g.type], g.type, g.color, f); if (!c.measuring) say(""); }

    if (c.measuring) measure(pts);
  }

  // Estimates real shoulder width: nose-to-ankle pixels give a cm-per-pixel scale from the shopper's height.
  function measure({ nose, ls, rs, lh, rh, la, ra }) {
    const c = s.current;
    if (!ok(nose, ls, rs, lh, rh, la, ra)) { say("Measuring: stand back so your whole body is in view."); return; }
    const torso = dist(mid(ls, rs), mid(lh, rh));
    if (dist(ls, rs) / torso < 0.65) { say("Measuring: face the camera straight on, arms relaxed."); return; }
    say("Hold still...");
    const bodyPx = (mid(la, ra).y - nose.y) / NOSE_TO_ANKLE;
    c.samples.push(dist(ls, rs) * (c.height / bodyPx));
    setProgress(c.samples.length / SAMPLES);
    if (c.samples.length >= SAMPLES) {
      c.measuring = false;
      const cm = median(c.samples);
      setResult({ cm, ...recommendSize(cm) });
      setProgress(null);
      say("");
    }
  }

  function startMeasure() {
    const c = s.current;
    c.samples = [];
    c.measuring = true;
    setResult(null);
    setProgress(0);
  }

  const live = status === "live";
  return (
    <div className="tryon">
      <div className="stage-wrap">
        <div className="stage">
          <video ref={videoRef} playsInline muted />
          <canvas ref={canvasRef} />
        </div>
        {!live && (
          <div className="ph">
            <p>{status === "loading" ? "Loading the try-on engine..." : "Turn on your camera to see the piece on you, live."}</p>
            <small>Your video is processed on this device and is never uploaded.</small>
          </div>
        )}
        {hint && <p className="hint" role="status">{hint}</p>}
      </div>

      <aside className="panel">
        {live
          ? <button className="btn ghost" onClick={() => { stop(); setStatus("idle"); setHint(""); s.current.hint = ""; setProgress(null); }}>Turn camera off</button>
          : <button className="btn" onClick={start} disabled={status === "loading"}>{status === "loading" ? "Starting..." : "Start live try-on"}</button>}
        {error && <p className="err" role="alert">{error}</p>}

        {garments.length > 1 && (
          <>
            <h2>Pick a piece</h2>
            <div className="picks">
              {garments.map((g) => (
                <button key={g.id} className={"pick" + (g.id === garmentId ? " on" : "")} aria-pressed={g.id === garmentId} onClick={() => setGarmentId(g.id)}>
                  <i style={{ background: g.color }} />{g.name}
                </button>
              ))}
            </div>
          </>
        )}

        <h2>Find my size</h2>
        <label className="fld">Your height (cm)
          <input type="number" min="120" max="220" value={height} onChange={(e) => setHeight(e.target.value)} />
        </label>
        <button className="btn ghost" onClick={startMeasure} disabled={!live || progress !== null}>
          {progress !== null ? `Measuring ${Math.round(progress * 100)}%` : "Measure my size"}
        </button>
        <p className="note">Stand 2 to 3 metres from the camera, facing it, whole body in view.</p>

        {result && (
          <div className="res" role="status">
            <b>Suggested size: {result.size}</b>
            {result.alt && <span>Between {result.size} and {result.alt}. Choose by how loose you like the fit.</span>}
            <small>Estimated shoulder width {result.cm.toFixed(1)} cm. This is an estimate from one camera, so check the size chart too.</small>
            {onUseSize && <button className="btn" onClick={() => onUseSize(result.size, result.alt)}>{useSizeLabel} {result.size}</button>}
          </div>
        )}
      </aside>
    </div>
  );
}
