// Garment silhouettes in a 100x120 design space. xl/xr = the reference width on the top line (yt);
// yt/yb = top and bottom reference lines. The try-on stretches these onto the shopper's body landmarks,
// and the storefront reuses them as product placeholders when a product has no photo.
export const SHAPES = {
  top:   { d: "M30 15 L21 30 L27 44 L30 40 V105 H70 V40 L73 44 L79 30 L70 15 Q50 28 30 15Z", xl: 30, xr: 70, yt: 15, yb: 105 },
  dress: { d: "M38 12 Q50 24 62 12 L66 40 L84 108 H16 L34 40Z", xl: 38, xr: 62, yt: 12, yb: 108 },
  pants: { d: "M28 12 H72 L78 108 H55 L50 50 L45 108 H22Z", xl: 28, xr: 72, yt: 12, yb: 108 },
  skirt: { d: "M30 20 H70 L86 100 H14Z", xl: 30, xr: 70, yt: 20, yb: 100 },
};

// Sample pieces for the standalone try-on lab (/lab).
export const GARMENTS = [
  { id: 1, name: "Linen Shirt", type: "top", color: "#c8b48a" },
  { id: 2, name: "Cotton Boxy Tee", type: "top", color: "#27435f" },
  { id: 3, name: "Wrap Midi Dress", type: "dress", color: "#7d8a63" },
  { id: 4, name: "Tiered Maxi Dress", type: "dress", color: "#b98a7d" },
  { id: 5, name: "Wide-Leg Trousers", type: "pants", color: "#3b3f4a" },
  { id: 6, name: "Pleated Skirt", type: "skirt", color: "#9fb3c4" },
  { id: 7, name: "Cropped Linen Jacket", type: "top", color: "#d9d4c7" },
  { id: 8, name: "Relaxed Overshirt", type: "top", color: "#a65f4b" },
];
