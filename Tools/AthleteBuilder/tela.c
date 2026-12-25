// Tela por posiciones (XPBD con subpasos): estira poco, se arruga fácil y choca con un cuerpo que se mueve de una pose a otra. La llama tela.py.
#include <math.h>
#include <stdlib.h>
#include <string.h>
#include <float.h>
typedef double R; typedef struct { R x, y, z; } V;
static inline V sub(V a, V b) { return (V){a.x - b.x, a.y - b.y, a.z - b.z}; }
static inline V add(V a, V b) { return (V){a.x + b.x, a.y + b.y, a.z + b.z}; }
static inline V mul(V a, R k) { return (V){a.x * k, a.y * k, a.z * k}; }
static inline R dot(V a, V b) { return a.x * b.x + a.y * b.y + a.z * b.z; }
static inline V cross(V a, V b) { return (V){a.y * b.z - a.z * b.y, a.z * b.x - a.x * b.z, a.x * b.y - a.y * b.x}; }
static inline R len(V a) { return sqrt(dot(a, a)); }

static void bary(V p, V a, V b, V c, R *u, R *v, R *w) { // punto más cercano de un triángulo (Ericson)
  V ab = sub(b, a), ac = sub(c, a), ap = sub(p, a); R d1 = dot(ab, ap), d2 = dot(ac, ap);
  if (d1 <= 0 && d2 <= 0) { *u = 1; *v = *w = 0; return; }
  V bp = sub(p, b); R d3 = dot(ab, bp), d4 = dot(ac, bp); if (d3 >= 0 && d4 <= d3) { *v = 1; *u = *w = 0; return; }
  R vc = d1 * d4 - d3 * d2; if (vc <= 0 && d1 >= 0 && d3 <= 0) { R t = d1 / (d1 - d3); *u = 1 - t; *v = t; *w = 0; return; }
  V cp = sub(p, c); R d5 = dot(ab, cp), d6 = dot(ac, cp); if (d6 >= 0 && d5 <= d6) { *w = 1; *u = *v = 0; return; }
  R vb = d5 * d2 - d1 * d6; if (vb <= 0 && d2 >= 0 && d6 <= 0) { R t = d2 / (d2 - d6); *u = 1 - t; *v = 0; *w = t; return; }
  R va = d3 * d6 - d5 * d4; if (va <= 0 && d4 - d3 >= 0 && d5 - d6 >= 0) { R t = (d4 - d3) / ((d4 - d3) + (d5 - d6)); *u = 0; *v = 1 - t; *w = t; return; }
  R s = 1 / (va + vb + vc); *v = vb * s; *w = vc * s; *u = 1 - *v - *w;
}

typedef struct { R cell; V lo; int nx, ny, nz; int *start, *item; } Grid;
static int clampi(int a, int lo, int hi) { return a < lo ? lo : a > hi ? hi : a; }
static void grid_build(Grid *g, const V *p, const int *t, int nt, R cell, R pad) {
  V lo = {1e9, 1e9, 1e9}, hi = {-1e9, -1e9, -1e9};
  for (int i = 0; i < nt * 3; i++) { V q = p[t[i]]; lo.x = fmin(lo.x, q.x); lo.y = fmin(lo.y, q.y); lo.z = fmin(lo.z, q.z); hi.x = fmax(hi.x, q.x); hi.y = fmax(hi.y, q.y); hi.z = fmax(hi.z, q.z); }
  lo = sub(lo, (V){pad + cell, pad + cell, pad + cell}); g->lo = lo; g->cell = cell; g->nx = (hi.x - lo.x + pad) / cell + 2; g->ny = (hi.y - lo.y + pad) / cell + 2; g->nz = (hi.z - lo.z + pad) / cell + 2;
  int n = g->nx * g->ny * g->nz; int *count = calloc(n + 1, sizeof(int));
  for (int pass = 0; pass < 2; pass++) {
    if (pass) { g->start = malloc((n + 1) * sizeof(int)); int s = 0; for (int i = 0; i <= n; i++) { g->start[i] = s; if (i < n) s += count[i]; } g->item = malloc((s + 1) * sizeof(int)); memset(count, 0, n * sizeof(int)); }
    for (int i = 0; i < nt; i++) {
      V a = p[t[i * 3]], b = p[t[i * 3 + 1]], c = p[t[i * 3 + 2]];
      int x0 = (fmin(a.x, fmin(b.x, c.x)) - pad - lo.x) / cell, x1 = (fmax(a.x, fmax(b.x, c.x)) + pad - lo.x) / cell, y0 = (fmin(a.y, fmin(b.y, c.y)) - pad - lo.y) / cell, y1 = (fmax(a.y, fmax(b.y, c.y)) + pad - lo.y) / cell, z0 = (fmin(a.z, fmin(b.z, c.z)) - pad - lo.z) / cell, z1 = (fmax(a.z, fmax(b.z, c.z)) + pad - lo.z) / cell;
      for (int z = clampi(z0, 0, g->nz - 1); z <= clampi(z1, 0, g->nz - 1); z++) for (int y = clampi(y0, 0, g->ny - 1); y <= clampi(y1, 0, g->ny - 1); y++) for (int x = clampi(x0, 0, g->nx - 1); x <= clampi(x1, 0, g->nx - 1); x++) {
        int k = (z * g->ny + y) * g->nx + x; if (pass) g->item[g->start[k] + count[k]] = i; count[k]++;
      }
    }
  }
  free(count);
}
static void grid_free(Grid *g) { free(g->start); free(g->item); }

// x: posiciones (entrada y salida); w: 1 = libre, 0 = fijo; e: pares; l0: largo; cs, cc: blandura al estirar y al comprimir; A, B: cuerpo al empezar y al terminar de moverse; bn: tolerancia
int simular(int nv, V *x, const R *w, int ne, const int *e, const R *l0, const R *cs, const R *cc, int nb, const V *A, const V *B, int nt, const int *t, int frames, int substeps, int move, R thick, R mu, R gravity, R damp, R reach, R selfd, int threads) {
  V *v = calloc(nv, sizeof(V)), *p = malloc(nv * sizeof(V)), *P = malloc(nb * sizeof(V)), *Q = malloc(nb * sizeof(V)), *N = malloc(nb * sizeof(V)); int *near = malloc(nv * sizeof(int)); R dt = 1.0 / 60 / substeps; R *lam = malloc(ne * sizeof(R));
  int *order = malloc(ne * sizeof(int)); unsigned s = 12345; for (int i = 0; i < ne; i++) order[i] = i; for (int i = ne - 1; i > 0; i--) { s = s * 1103515245 + 12345; int j = (s >> 8) % (i + 1); int q = order[i]; order[i] = order[j]; order[j] = q; }
  for (int f = 0; f < frames; f++) {
    for (int k = 0; k < substeps; k++) {
      R u0 = move > 0 ? fmin(1, (f + (R)k / substeps) / move) : 1, u1 = move > 0 ? fmin(1, (f + (R)(k + 1) / substeps) / move) : 1; u0 = u0 * u0 * (3 - 2 * u0); u1 = u1 * u1 * (3 - 2 * u1);
      if (k == 0 || u0 != u1) for (int i = 0; i < nb; i++) { Q[i] = add(A[i], mul(sub(B[i], A[i]), u0)); P[i] = add(A[i], mul(sub(B[i], A[i]), u1)); }
      if (k % (substeps / 4 > 0 ? substeps / 4 : 1) == 0) {
        memset(N, 0, nb * sizeof(V)); for (int i = 0; i < nt; i++) { V a = P[t[i * 3]], n = cross(sub(P[t[i * 3 + 1]], a), sub(P[t[i * 3 + 2]], a)); for (int j = 0; j < 3; j++) N[t[i * 3 + j]] = add(N[t[i * 3 + j]], n); }
        for (int i = 0; i < nb; i++) N[i] = mul(N[i], 1 / fmax(len(N[i]), 1e-12));
        Grid g; grid_build(&g, P, t, nt, .02, reach);
#pragma omp parallel for num_threads(threads) schedule(dynamic, 256)
        for (int i = 0; i < nv; i++) {
          near[i] = -1; int cx = (x[i].x - g.lo.x) / g.cell, cy = (x[i].y - g.lo.y) / g.cell, cz = (x[i].z - g.lo.z) / g.cell; if (cx < 0 || cy < 0 || cz < 0 || cx >= g.nx || cy >= g.ny || cz >= g.nz) continue;
          int c = (cz * g.ny + cy) * g.nx + cx; R best = reach * reach * 4; for (int j = g.start[c]; j < g.start[c + 1]; j++) { int q = g.item[j]; R a, b, d; bary(x[i], P[t[q * 3]], P[t[q * 3 + 1]], P[t[q * 3 + 2]], &a, &b, &d); V h = add(add(mul(P[t[q * 3]], a), mul(P[t[q * 3 + 1]], b)), mul(P[t[q * 3 + 2]], d)); R m = dot(sub(x[i], h), sub(x[i], h)); if (m < best) { best = m; near[i] = q; } }
        }
        grid_free(&g);
      }
      for (int i = 0; i < nv; i++) { p[i] = x[i]; if (w[i] > 0) { v[i].y -= gravity * dt; v[i] = mul(v[i], 1 - damp); R sp = len(v[i]); if (sp > 3) v[i] = mul(v[i], 3 / sp); x[i] = add(x[i], mul(v[i], dt)); } }
      memset(lam, 0, ne * sizeof(R));
      for (int q = 0; q < ne; q++) {
        int c = order[q], a = e[c * 2], b = e[c * 2 + 1]; V d = sub(x[a], x[b]); R l = len(d), C = l - l0[c], W = w[a] + w[b]; if (W <= 0 || l < 1e-9) continue;
        R al = (C > 0 ? cs[c] : cc[c]) / (dt * dt); if (al > 1e9) continue; R dl = -C / (W + al); V g = mul(d, dl / l); x[a] = add(x[a], mul(g, w[a])); x[b] = sub(x[b], mul(g, w[b]));
      }
      for (int i = 0; i < nv; i++) {
        int q = near[i]; if (q < 0 || w[i] <= 0) continue; const int *c = t + q * 3; R a, b, d; bary(x[i], P[c[0]], P[c[1]], P[c[2]], &a, &b, &d);
        V h = add(add(mul(P[c[0]], a), mul(P[c[1]], b)), mul(P[c[2]], d)), h0 = add(add(mul(Q[c[0]], a), mul(Q[c[1]], b)), mul(Q[c[2]], d)), n = add(add(mul(N[c[0]], a), mul(N[c[1]], b)), mul(N[c[2]], d)); n = mul(n, 1 / fmax(len(n), 1e-12));
        R depth = thick - dot(sub(x[i], h), n); if (depth <= 0) continue;
        x[i] = add(x[i], mul(n, depth)); V m = sub(sub(x[i], p[i]), sub(h, h0)); m = sub(m, mul(n, dot(m, n))); R L = len(m); if (L > 1e-12) x[i] = sub(x[i], mul(m, fmin(1, mu * depth / L)));
      }
      for (int i = 0; i < nv; i++) if (w[i] > 0) v[i] = mul(sub(x[i], p[i]), 1 / dt);
    }
    // Roce de la tela consigo misma: vértices que no son vecinos no se acercan a menos de selfd.
    if (selfd > 0) {
      R cell = selfd; int H = 1 << 17; int *head = malloc(H * sizeof(int)), *next = malloc(nv * sizeof(int)); memset(head, -1, H * sizeof(int));
      #define KEY(a, b, c) (((unsigned)((a) * 73856093) ^ (unsigned)((b) * 19349663) ^ (unsigned)((c) * 83492791)) & (H - 1))
      for (int i = 0; i < nv; i++) { int k = KEY((int)floor(x[i].x / cell), (int)floor(x[i].y / cell), (int)floor(x[i].z / cell)); next[i] = head[k]; head[k] = i; }
      for (int i = 0; i < nv; i++) { int X = floor(x[i].x / cell), Y = floor(x[i].y / cell), Z = floor(x[i].z / cell);
        for (int a = -1; a < 2; a++) for (int b = -1; b < 2; b++) for (int c = -1; c < 2; c++) for (int j = head[KEY(X + a, Y + b, Z + c)]; j >= 0; j = next[j]) if (j > i) { V d = sub(x[i], x[j]); R l = len(d); if (l < selfd && l > 1e-9) { V g = mul(d, .5 * (selfd - l) / l * .5); if (w[i] > 0) x[i] = add(x[i], g); if (w[j] > 0) x[j] = sub(x[j], g); } } }
      free(head); free(next);
    }
  }
  free(v); free(p); free(P); free(Q); free(N); free(near); free(lam); free(order); return 0;
}

// Pinta en una imagen W×H (k canales) los atributos de los vértices de cada triángulo según sus UV (0–1, origen abajo). mask: 1 donde pintó.
void pintar(int nt, const double *uv, const double *at, int k, int W, int H, double *out, unsigned char *mask) {
  for (int t = 0; t < nt; t++) {
    const double *u = uv + t * 6, *a = at + t * 3 * k; double x0 = u[0] * W - .5, y0 = u[1] * H - .5, x1 = u[2] * W - .5, y1 = u[3] * H - .5, x2 = u[4] * W - .5, y2 = u[5] * H - .5, d = (x1 - x0) * (y2 - y0) - (x2 - x0) * (y1 - y0); if (fabs(d) < 1e-12) continue;
    int xa = floor(fmin(x0, fmin(x1, x2))), xb = ceil(fmax(x0, fmax(x1, x2))), ya = floor(fmin(y0, fmin(y1, y2))), yb = ceil(fmax(y0, fmax(y1, y2))); xa = xa < 0 ? 0 : xa; ya = ya < 0 ? 0 : ya; xb = xb >= W ? W - 1 : xb; yb = yb >= H ? H - 1 : yb;
    for (int y = ya; y <= yb; y++) for (int x = xa; x <= xb; x++) {
      double b = ((x - x0) * (y2 - y0) - (x2 - x0) * (y - y0)) / d, c = ((x1 - x0) * (y - y0) - (x - x0) * (y1 - y0)) / d, a0 = 1 - b - c; if (a0 < -1e-6 || b < -1e-6 || c < -1e-6) continue;
      double *o = out + (y * W + x) * k; for (int i = 0; i < k; i++) o[i] = a0 * a[i] + b * a[k + i] + c * a[2 * k + i]; mask[y * W + x] = 1;
    }
  }
}
