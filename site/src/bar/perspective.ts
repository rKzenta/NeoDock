/** A point (x, y) in pixels. */
export type Pt = readonly [number, number];

/**
 * CSS `matrix3d` that maps the rectangle (0,0)-(w,h) onto a quadrilateral (corners clockwise from top-left), so flat
 * content placed with `transform-origin: 0 0` lands on a surface drawn in perspective (a TV screen in the art).
 * Projective mapping of the unit square (Heckbert, "Fundamentals of Texture Mapping"), pre-scaled by w and h.
 */
export function quadMatrix(w: number, h: number, [p0, p1, p2, p3]: readonly [Pt, Pt, Pt, Pt]) {
  const [x0, y0] = p0, [x1, y1] = p1, [x2, y2] = p2, [x3, y3] = p3;
  const dx1 = x1 - x2, dx2 = x3 - x2, dx3 = x0 - x1 + x2 - x3;
  const dy1 = y1 - y2, dy2 = y3 - y2, dy3 = y0 - y1 + y2 - y3;
  let g = 0, k = 0;
  if (Math.abs(dx3) > 1e-9 || Math.abs(dy3) > 1e-9) {
    const den = dx1 * dy2 - dx2 * dy1;
    g = (dx3 * dy2 - dx2 * dy3) / den;
    k = (dx1 * dy3 - dx3 * dy1) / den;
  }
  const a = x1 - x0 + g * x1, b = x3 - x0 + k * x3, c = x0;
  const d = y1 - y0 + g * y1, e = y3 - y0 + k * y3, f = y0;
  // Column-major: x' = (a/w)x + (b/h)y + c, y' = (d/w)x + (e/h)y + f, w' = (g/w)x + (k/h)y + 1.
  const m = [a / w, d / w, 0, g / w, b / h, e / h, 0, k / h, 0, 0, 1, 0, c, f, 0, 1];
  return `matrix3d(${m.map((v) => +v.toFixed(8)).join(",")})`;
}
