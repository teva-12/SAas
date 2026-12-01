export const median = (a) => {
  const s = [...a].sort((x, y) => x - y);
  const m = s.length >> 1;
  return s.length % 2 ? s[m] : (s[m - 1] + s[m]) / 2;
};

// Shoulder-joint to shoulder-joint width in cm. Starting values only: calibrate against each
// store's own size chart (and gather returns data) before relying on them.
const BANDS = [
  ["XS", 0, 37],
  ["S", 37, 39.5],
  ["M", 39.5, 42],
  ["L", 42, 44.5],
  ["XL", 44.5, 999],
];

export function recommendSize(shoulderCm) {
  const i = BANDS.findIndex(([, lo, hi]) => shoulderCm >= lo && shoulderCm < hi);
  const [size, lo, hi] = BANDS[i];
  let alt = null;
  if (hi - shoulderCm < 0.6 && BANDS[i + 1]) alt = BANDS[i + 1][0];
  else if (shoulderCm - lo < 0.6 && BANDS[i - 1]) alt = BANDS[i - 1][0];
  return { size, alt };
}
