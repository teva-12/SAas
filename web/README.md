# Nile Fashion web: live try-on (React + Vite)

Customer-side live try-on and size suggestion, running fully in the browser (MediaPipe Pose, no video upload).

## Run
```bash
npm install        # also copies the WASM runtime and downloads the pose model into public/ (needs internet once)
npm run dev        # open http://localhost:5173 and allow the camera
```
The camera only works on `localhost` or HTTPS.

## How it works
1. `PoseLandmarker` (MediaPipe, lite model) finds 33 body landmarks per video frame, on the GPU when available.
2. `TryOn.jsx` smooths the landmarks and stretches a garment silhouette onto shoulders/hips/knees/ankles (`fit` + `draw`).
3. "Measure my size": your height gives a cm-per-pixel scale (nose-to-ankle distance), the median of 40 frames gives shoulder width, `sizing.js` maps it to a size.

## Honest limits
- The overlay is a 2D silhouette that follows the body. It does not drape or show fabric. Photorealistic try-on needs a server-side generative model (not live).
- Size is an estimate from one camera. It assumes a standing, front-facing pose and an average body ratio. The size bands in `sizing.js` are placeholders: calibrate per store and compare with real returns.
- Pinned dependency versions were chosen without internet access here; update them at kickoff.

## Next
- Port the storefront into this project and add a "Try it on" button to the product dialog.
- Load garments and size charts from the products API; use real transparent product photos (PNG) instead of silhouettes.
- Serve with HTTPS and a Permissions-Policy that allows `camera=(self)`.
