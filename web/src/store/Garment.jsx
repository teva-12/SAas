import { SHAPES } from "../garments.js";

/** Product visual: the photo when there is one, otherwise a tinted garment silhouette. */
export function Tile({ type, color, image, alt = "", w = "58%" }) {
  if (image) return <div className="tile"><img src={image} alt={alt} loading="lazy" /></div>;
  const shape = SHAPES[type] ?? SHAPES.top;
  return (
    <div className="tile" style={{ background: `color-mix(in srgb, ${color} 24%, var(--surface))` }}>
      <svg viewBox="0 0 100 120" aria-hidden="true" style={{ width: w }}><path d={shape.d} fill={color} /></svg>
    </div>
  );
}
