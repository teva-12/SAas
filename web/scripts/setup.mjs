// Runs after `npm install`. Self-hosts the MediaPipe WASM runtime and the pose model,
// so the shopper's browser loads everything from your own domain (no third-party calls at runtime).
import { cpSync, existsSync, mkdirSync, writeFileSync } from "node:fs";
import path from "node:path";
import { fileURLToPath } from "node:url";

const root = path.resolve(path.dirname(fileURLToPath(import.meta.url)), "..");
const MODEL_URL =
  "https://storage.googleapis.com/mediapipe-models/pose_landmarker/pose_landmarker_lite/float16/1/pose_landmarker_lite.task";

try {
  cpSync(path.join(root, "node_modules/@mediapipe/tasks-vision/wasm"), path.join(root, "public/wasm"), { recursive: true });
  const model = path.join(root, "public/models/pose_landmarker_lite.task");
  if (!existsSync(model)) {
    mkdirSync(path.dirname(model), { recursive: true });
    const res = await fetch(MODEL_URL);
    if (!res.ok) throw new Error(`Model download failed: HTTP ${res.status}`);
    writeFileSync(model, Buffer.from(await res.arrayBuffer()));
  }
  console.log("Try-on assets ready (public/wasm, public/models).");
} catch (e) {
  console.warn("Setup could not finish:", e.message);
  console.warn("Download the model manually from:\n" + MODEL_URL + "\nand save it as public/models/pose_landmarker_lite.task");
}
