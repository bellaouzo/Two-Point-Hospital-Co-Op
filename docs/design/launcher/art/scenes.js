// Runs inside VectorCraft (File > Scripts). Draws the launcher's hospital plot, one layer per state.
var OX = 722, OY = 290, U = 22;
var stack = [[]], tint = null, mode = 'solid';

function P(a, b, z) { return [OX + U * (a - b), OY + U / 2 * (a + b) - (z || 0)]; }
function n(v) { return Math.round(v * 100) / 100; }
function hex2(h) { return [1, 3, 5].map(function (i) { return parseInt(h.substr(i, 2), 16); }); }
function toHex(c) { return '#' + c.map(function (v) { v = Math.max(0, Math.min(255, Math.round(v))); return (v < 16 ? '0' : '') + v.toString(16); }).join(''); }
function shade(h, f) { return toHex(hex2(h).map(function (v) { return v * f; })); }
function col(h) { return tint ? toHex(hex2(h).map(function (v, i) { return v * tint[i]; })) : h; }

function path(d, o) {
  o = o || {};
  var id = vc.run('path.create', { anchors: [], d: d }).id;
  vc.run('paint.setFill', o.fill ? { ids: [id], color: col(o.fill), objectOnly: true } : { ids: [id], none: true, objectOnly: true });
  if (o.stroke) {
    vc.run('paint.setStroke', { ids: [id], color: col(o.stroke), objectOnly: true });
    vc.run('stroke.set', { ids: [id], weight: o.w || 1.5, join: 'round', cap: 'round', dash: o.dash || null, objectOnly: true });
  } else vc.run('paint.setStroke', { ids: [id], none: true, objectOnly: true });
  if (o.op != null) vc.run('object.setProps', { ids: [id], opacity: o.op });
  if (o.name) vc.run('object.setProps', { ids: [id], name: o.name });
  stack[stack.length - 1].push(id);
  return id;
}
function dpoly(pts, open) { return pts.map(function (p, i) { return (i ? 'L' : 'M') + n(p[0]) + ' ' + n(p[1]); }).join(' ') + (open ? '' : ' Z'); }
function poly(pts, o) { return path(dpoly(pts), o); }
function ell(x, y, rx, ry, o) {
  var k = 0.5523, a = rx * k, b = ry * k;
  return path('M' + n(x - rx) + ' ' + n(y) + ' C' + [x - rx, y - b, x - a, y - ry, x, y - ry, x + a, y - ry, x + rx, y - b, x + rx, y, x + rx, y + b, x + a, y + ry, x, y + ry, x - a, y + ry, x - rx, y + b, x - rx, y].map(n).join(' ') + ' Z', o);
}
function group(name, fn) {
  stack.push([]); fn();
  var ids = stack.pop();
  if (!ids.length) return;
  var g = vc.run('object.group', { ids: ids }).id;
  vc.run('object.setProps', { ids: [g], name: name });
  stack[stack.length - 1].push(g);
}
function box(a0, a1, b0, b1, z0, z1, top, l, r) {
  var T = [P(a0, b0, z1), P(a1, b0, z1), P(a1, b1, z1), P(a0, b1, z1)];
  var L = [P(a0, b1, z1), P(a1, b1, z1), P(a1, b1, z0), P(a0, b1, z0)];
  var R = [P(a1, b1, z1), P(a1, b0, z1), P(a1, b0, z0), P(a1, b1, z0)];
  if (mode === 'bp') {
    [L, R, T].forEach(function (q) { poly(q, { fill: '#8FDCF7', op: 38 }); });
    [L, R, T].forEach(function (q) { poly(q, { stroke: '#FFFFFF', w: 1.6 }); });
    return;
  }
  poly(L, { fill: l || shade(top, 0.86) }); poly(R, { fill: r || shade(top, 0.72) }); poly(T, { fill: top });
}
// quads lying on the three planes
function onR(a0, a1, z0, z1, o, b) { b = b || 0; return poly([P(a0, b, z1), P(a1, b, z1), P(a1, b, z0), P(a0, b, z0)], o); }
function onL(b0, b1, z0, z1, o, a) { a = a || 0; return poly([P(a, b0, z1), P(a, b1, z1), P(a, b1, z0), P(a, b0, z0)], o); }
function onF(a0, a1, b0, b1, o, z) { return poly([P(a0, b0, z), P(a1, b0, z), P(a1, b1, z), P(a0, b1, z)], o); }

// ---------- outside ----------
function tree(x, y, s) {
  group('Tree', function () {
    ell(x + 16 * s, y + 2 * s, 34 * s, 13 * s, { fill: '#4E9434' });
    poly([[x - 4 * s, y - 14 * s], [x + 4 * s, y - 14 * s], [x + 4 * s, y + 1], [x - 4 * s, y + 1]], { fill: '#7A5232' });
    [[0, 30, 46], [30, 25, 42], [58, 19, 40]].forEach(function (t, i) {
      var by = y - 10 * s - t[0] * s, w = t[1] * s, h = t[2] * s;
      path('M' + n(x) + ' ' + n(by - h) + ' Q' + n(x + w * 0.75) + ' ' + n(by - h * 0.45) + ' ' + n(x + w) + ' ' + n(by) + ' Q' + n(x) + ' ' + n(by + 16 * s) + ' ' + n(x - w) + ' ' + n(by) + ' Q' + n(x - w * 0.75) + ' ' + n(by - h * 0.45) + ' ' + n(x) + ' ' + n(by - h) + ' Z', { fill: ['#2B7A3C', '#33893F', '#3E9A48'][i] });
      path('M' + n(x) + ' ' + n(by - h) + ' Q' + n(x + w * 0.75) + ' ' + n(by - h * 0.45) + ' ' + n(x + w) + ' ' + n(by) + ' Q' + n(x + w * 0.5) + ' ' + n(by + 7 * s) + ' ' + n(x + w * 0.15) + ' ' + n(by + 8 * s) + ' Q' + n(x + w * 0.35) + ' ' + n(by - h * 0.4) + ' ' + n(x) + ' ' + n(by - h) + ' Z', { fill: '#1F6433', op: 45 });
    });
  });
}
function bush(x, y, s) {
  group('Bush', function () {
    ell(x + 6 * s, y + 3 * s, 24 * s, 9 * s, { fill: '#4E9434' });
    ell(x, y - 9 * s, 20 * s, 15 * s, { fill: '#2B7A3C' });
    ell(x - 4 * s, y - 13 * s, 14 * s, 10 * s, { fill: '#3E9A48' });
  });
}
function lawn() {
  group('Lawn', function () {
    poly([[0, 0], [960, 0], [960, 600], [0, 600]], { fill: '#76BC4C' });
    for (var k = -40; k < 50; k += 6) onF(k, k + 3, -40, 40, { fill: '#80C557' }, -10);
    // clip-free: strokes beyond the artboard are cut on export
  });
  group('Path', function () {
    onF(3.7, 6.3, 8, 26, { fill: '#C9B58A' }, -10);
    onF(3.9, 6.1, 8, 26, { fill: '#EADBB6' }, -10);
    for (var b = 9.3; b < 22; b += 1.3) path(dpoly([P(3.9, b, -10), P(6.1, b, -10)], true), { stroke: '#D3C196', w: 1.4 });
  });
  tree(P(-2.4, 4.6)[0], P(-2.4, 4.6)[1] + 8, 0.95);
  tree(P(2.4, -3.2)[0] + 8, P(2.4, -3.2)[1] + 6, 1.05);
  tree(P(-6, 0)[0], P(-6, 0)[1] - 6, 0.85);
  tree(926, 214, 0.95);
}
function front() {
  tree(902, 566, 1.05);
  bush(842, 560, 1); bush(620, 532, 0.9); bush(588, 520, 0.8);
}

// ---------- the room ----------
var CAP = '#FFFFFF';
function floor(bp) {
  group('Floor', function () {
    if (bp) {
      onF(0, 10, 0, 8, { fill: '#1787C2', op: 82 });
      for (var a = 1; a < 10; a++) path(dpoly([P(a, 0), P(a, 8)], true), { stroke: '#FFFFFF', w: 1, op: 38 });
      for (var b = 1; b < 8; b++) path(dpoly([P(0, b), P(10, b)], true), { stroke: '#FFFFFF', w: 1, op: 38 });
      onF(0, 10, 0, 8, { stroke: '#FFFFFF', w: 3 });
      return;
    }
    poly([P(0.4, 8.6, -10), P(10.9, 8.6, -10), P(10.9, 0, -10), P(10, 0, -10), P(10, 8, -10), P(0, 8, -10)], { fill: '#4E9434' });
    poly([P(0, 8), P(10, 8), P(10, 8, -10), P(0, 8, -10)], { fill: '#E9E2D2' });
    poly([P(10, 8), P(10, 0), P(10, 0, -10), P(10, 8, -10)], { fill: '#C9C0AC' });
    onF(0, 10, 0, 8, { fill: '#93D2C8' });
    for (var i = 0; i < 10; i++) for (var j = 0; j < 8; j++) if ((i + j) % 2) onF(i, i + 1, j, j + 1, { fill: '#9FDAD0' });
    onF(4, 6, 7, 8, { fill: '#3C6E78' }); onF(4.12, 5.88, 7.12, 7.88, { fill: '#4C8490' });
  });
}
function wallR(a0, a1, h, end) {
  var t = 0.5;
  onR(a0, a1, 0, h, { fill: '#EAF4F1' });
  onR(a0, a1, 0, Math.min(24, h), { fill: '#27A5BC' });
  if (h > 24) onR(a0, a1, 24, 27, { fill: '#FFFFFF' });
  if (end) poly([P(a1, 0, h), P(a1, -t, h), P(a1, -t, 0), P(a1, 0, 0)], { fill: '#C4B69B' });
  poly([P(a0, 0, h), P(a1, 0, h), P(a1, -t, h), P(a0 - (a0 === 0 ? t : 0), -t, h)], { fill: CAP });
}
function wallL(b0, b1, h, end) {
  var t = 0.5;
  onL(b0, b1, 0, h, { fill: '#CFE4E1' });
  onL(b0, b1, 0, Math.min(24, h), { fill: '#1C8BA1' });
  if (h > 24) onL(b0, b1, 24, 27, { fill: '#EDF5F3' });
  if (end) poly([P(0, b1, h), P(-t, b1, h), P(-t, b1, 0), P(0, b1, 0)], { fill: '#DCCFB4' });
  poly([P(0, b0, h), P(0, b1, h), P(-t, b1, h), P(-t, b0 - (b0 === 0 ? t : 0), h)], { fill: CAP });
}
function windowR(a0, a1) {
  onR(a0, a1, 34, 62, { fill: '#FFFFFF' });
  onR(a0 + 0.14, a1 - 0.14, 37, 59, { fill: '#8FD6EE' });
  poly([P(a0 + 0.5, 0, 59), P(a0 + 1.0, 0, 59), P(a0 + 0.7, 0, 37), P(a0 + 0.2, 0, 37)], { fill: '#C6ECF8' });
  var m = (a0 + a1) / 2; onR(m - 0.05, m + 0.05, 37, 59, { fill: '#FFFFFF' });
}
function walls() {
  group('Walls', function () {
    wallL(0, 8, 74, true); wallR(0, 10, 74, true);
    windowR(1.2, 3.4); windowR(6.8, 9.0);
    onR(4.3, 5.9, 32, 64, { fill: '#FFFFFF' }); onR(4.42, 5.78, 34.5, 61.5, { fill: '#12A9C6' });
    var c = 5.1, k = 0.165, m = 48, v = 3.6;
    poly([[c - k, m + 3 * v], [c + k, m + 3 * v], [c + k, m + v], [c + 3 * k, m + v], [c + 3 * k, m - v], [c + k, m - v], [c + k, m - 3 * v], [c - k, m - 3 * v], [c - k, m - v], [c - 3 * k, m - v], [c - 3 * k, m + v], [c - k, m + v]].map(function (q) { return P(q[0], 0, q[1]); }), { fill: '#FFFFFF' });
    // door and a poster on the left wall
    onL(5.5, 7.1, 0, 54, { fill: '#FFFFFF' }); onL(5.65, 6.95, 0, 51, { fill: '#F0A23A' }); onL(5.95, 6.65, 28, 44, { fill: '#BFE7F1' });
    ell(P(0, 5.85, 22)[0], P(0, 5.85, 22)[1], 2, 2.4, { fill: '#7A4A12' });
    onL(3.6, 4.8, 36, 62, { fill: '#FFFFFF' }); onL(3.7, 4.7, 38, 60, { fill: '#F6CE46' });
    ell(P(0, 4.2, 51)[0], P(0, 4.2, 51)[1], 6, 6.6, { fill: '#E9573F' });
  });
}
function cabinets() {
  group('Cabinets', function () {
    [[0.9, 1.9], [2.0, 3.0]].forEach(function (c) {
      box(0.1, 1.1, c[0], c[1], 0, 40, '#4FAE86', '#3E9673', '#338262');
      if (mode === 'bp') return;
      [6, 18, 30].forEach(function (z) { onL(c[0] + 0.3, c[1] - 0.3, z, z + 3, { fill: '#D8F0E6' }, 1.1); });
    });
  });
}
function plant(a, b) {
  group('Plant', function () {
    var p = P(a, b);
    ell(p[0] + 3, p[1] + 1, 13, 6, { fill: '#6FB3A9' });
    poly([[p[0] - 9, p[1] - 14], [p[0] + 9, p[1] - 14], [p[0] + 6, p[1] + 2], [p[0] - 6, p[1] + 2]], { fill: '#C7613A' });
    ell(p[0], p[1] - 14, 9, 3.6, { fill: '#8A3F22' });
    [[-16, -30], [16, -31], [-9, -42], [10, -43], [0, -47]].forEach(function (t, i) {
      path('M' + n(p[0]) + ' ' + n(p[1] - 14) + ' Q' + n(p[0] + t[0] * 1.3) + ' ' + n(p[1] + t[1] * 0.55 - 8) + ' ' + n(p[0] + t[0]) + ' ' + n(p[1] + t[1]) + ' Q' + n(p[0] + t[0] * 0.1) + ' ' + n(p[1] + t[1] * 0.85) + ' ' + n(p[0]) + ' ' + n(p[1] - 14) + ' Z', { fill: i % 2 ? '#3FA04A' : '#2F8A3E' });
    });
  });
}
function desk(a, name, main) {
  group(name + ' desk', function () {
    if (mode === 'bp') { box(a, a + 3.2, 4.2, 5.5, 0, 27, '#FFFFFF'); return; }
    onF(a + 0.2, a + 3.6, 4.6, 6.0, { fill: '#7DC0B5' });
    box(a, a + 3.2, 4.2, 5.5, 0, 24, main, main, shade(main, 0.78));
    onL(4.2, 5.5, 14, 18, { fill: '#FFFFFF' }, a + 3.2);
    poly([P(a, 5.5, 18), P(a + 3.2, 5.5, 18), P(a + 3.2, 5.5, 14), P(a, 5.5, 14)], { fill: '#FFFFFF' });
    box(a - 0.12, a + 3.32, 4.08, 5.62, 24, 28, '#FFF7E6', '#E8DCC2', '#CDBF9F');
    // monitor, mug and papers
    box(a + 0.55, a + 0.95, 4.6, 4.9, 28, 33, '#4A5A66');
    box(a + 0.2, a + 1.3, 4.62, 4.8, 32, 50, '#5B6E7C', '#3E4D59', '#2F3B45');
    onF(a + 2.1, a + 2.8, 4.7, 5.3, { fill: '#FFFFFF' }, 28); onF(a + 2.2, a + 2.6, 4.82, 4.9, { fill: '#A8C4CC' }, 28);
    var m = P(a + 1.75, 5.2, 28);
    poly([[m[0] - 4, m[1] - 8], [m[0] + 4, m[1] - 8], [m[0] + 4, m[1]], [m[0] - 4, m[1]]], { fill: '#E9573F' }); ell(m[0], m[1] - 8, 4, 1.8, { fill: '#7A2A1C' }); ell(m[0], m[1], 4, 1.8, { fill: '#E9573F' });
  });
}
function bench() {
  group('Bench', function () {
    onF(7.5, 9.9, 6.7, 7.5, { fill: '#7DC0B5' });
    box(7.3, 9.6, 6.3, 7.1, 0, 5, '#6B5A8E'); box(7.2, 9.7, 6.2, 7.2, 5, 13, '#8E79BB', '#7A66A6', '#665391');
  });
}
function person(a, b, name, o) {
  group(name, function () {
    var p = P(a, b), x = p[0], y = p[1];
    var body = 'M' + n(x - 14) + ' ' + n(y) + ' L' + n(x - 14) + ' ' + n(y - 26) + ' Q' + n(x - 14) + ' ' + n(y - 40) + ' ' + n(x) + ' ' + n(y - 40) + ' Q' + n(x + 14) + ' ' + n(y - 40) + ' ' + n(x + 14) + ' ' + n(y - 26) + ' L' + n(x + 14) + ' ' + n(y) + ' Z';
    if (o.ghost) {
      var g = 'M' + n(x - 14) + ' ' + n(y) + ' L' + n(x - 14) + ' ' + n(y - 26) + ' Q' + n(x - 14) + ' ' + n(y - 36) + ' ' + n(x - 7) + ' ' + n(y - 39.5) + ' C' + [x - 22, y - 48, x - 14, y - 68, x, y - 68, x + 14, y - 68, x + 22, y - 48, x + 7, y - 39.5].map(n).join(' ') + ' Q' + n(x + 14) + ' ' + n(y - 36) + ' ' + n(x + 14) + ' ' + n(y - 26) + ' L' + n(x + 14) + ' ' + n(y) + ' Z';
      path(g, { fill: '#FFFFFF', op: 55 }); path(g, { stroke: '#0E3F4C', w: 2.4, dash: [5, 5] });
      return;
    }
    path(body, { fill: o.main });
    path('M' + n(x + 4) + ' ' + n(y) + ' L' + n(x + 4) + ' ' + n(y - 39) + ' Q' + n(x + 14) + ' ' + n(y - 37) + ' ' + n(x + 14) + ' ' + n(y - 26) + ' L' + n(x + 14) + ' ' + n(y) + ' Z', { fill: shade(o.main, 0.84) });
    poly([[x - 6, y - 40], [x + 6, y - 40], [x, y - 29]], { fill: '#FFFFFF' });
    ell(x, y - 53, 13, 13.5, { fill: o.skin });
    path(o.hair === 'bun'
      ? 'M' + n(x - 14) + ' ' + n(y - 51) + ' C' + [x - 17, y - 72, x + 17, y - 72, x + 14, y - 51].map(n).join(' ') + ' C' + [x + 11, y - 60, x + 2, y - 60, x - 3, y - 61].map(n).join(' ') + ' C' + [x - 8, y - 60, x - 12, y - 57, x - 14, y - 51].map(n).join(' ') + ' Z'
      : 'M' + n(x - 14) + ' ' + n(y - 54) + ' C' + [x - 18, y - 68, x - 4, y - 73, x + 4, y - 69].map(n).join(' ') + ' C' + [x + 15, y - 70, x + 17, y - 60, x + 13.5, y - 53].map(n).join(' ') + ' C' + [x + 12, y - 60, x + 6, y - 61, x - 2, y - 60].map(n).join(' ') + ' C' + [x - 8, y - 60, x - 12, y - 58, x - 14, y - 54].map(n).join(' ') + ' Z', { fill: o.hairColor });
    if (o.hair === 'bun') ell(x + 1, y - 71, 6, 5.5, { fill: o.hairColor });
    ell(x - 5, y - 52, 1.8, 2.3, { fill: '#1D2B33' }); ell(x + 5, y - 52, 1.8, 2.3, { fill: '#1D2B33' });
    path('M' + n(x - 4) + ' ' + n(y - 46.5) + ' Q' + n(x) + ' ' + n(y - 43) + ' ' + n(x + 4) + ' ' + n(y - 46.5), { stroke: '#7A3B25', w: 1.6 });
  });
}
var HOST = '#12A9C6', FRIEND = '#F28A2E';
function host() { person(2.7, 3.3, 'Host', { main: HOST, skin: '#B97A50', hair: 'bun', hairColor: '#3B2419' }); }
function friend() { person(7.1, 3.3, 'Friend', { main: FRIEND, skin: '#F3C6A0', hair: 'mop', hairColor: '#A8431F' }); }
function ghost(a, name) { person(a, 3.3, name, { ghost: true }); }
function interior(who) {
  cabinets();
  if (mode !== 'bp') plant(9.35, 0.7);
  if (who) who();
  desk(1.1, 'Host', HOST); desk(5.6, 'Friend', FRIEND);
  if (mode !== 'bp') { bench(); plant(0.7, 7.5); }
}
function cone(x, y) {
  group('Cone', function () {
    poly([[x - 11, y - 1], [x, y - 6], [x + 11, y - 1], [x, y + 4]], { fill: '#C9481F' });
    path('M' + n(x - 7) + ' ' + n(y - 1) + ' L' + n(x - 1.6) + ' ' + n(y - 25) + ' Q' + n(x) + ' ' + n(y - 27) + ' ' + n(x + 1.6) + ' ' + n(y - 25) + ' L' + n(x + 7) + ' ' + n(y - 1) + ' Q' + n(x) + ' ' + n(y + 4) + ' ' + n(x - 7) + ' ' + n(y - 1) + ' Z', { fill: '#F2662E' });
    path('M' + n(x - 5.2) + ' ' + n(y - 9) + ' L' + n(x - 3.6) + ' ' + n(y - 16) + ' Q' + n(x) + ' ' + n(y - 13.5) + ' ' + n(x + 3.6) + ' ' + n(y - 16) + ' L' + n(x + 5.2) + ' ' + n(y - 9) + ' Q' + n(x) + ' ' + n(y - 6) + ' ' + n(x - 5.2) + ' ' + n(y - 9) + ' Z', { fill: '#FFFFFF' });
  });
}
function crate(a0, a1, b0, b1, z, h, tape) {
  group('Crate', function () {
    box(a0, a1, b0, b1, z, z + h, '#D9AE73', '#C4965A', '#A87C44');
    var m = (a0 + a1) / 2, w = 0.18;
    onF(m - w, m + w, b0, b1, { fill: tape }, z + h);
    poly([P(m - w, b1, z + h), P(m + w, b1, z + h), P(m + w, b1, z + h * 0.62), P(m - w, b1, z + h * 0.62)], { fill: shade(tape, 0.9) });
  });
}
function bubble(x, y, color, glyph) {
  group('Status bubble', function () {
    path('M' + (x - 8) + ' ' + (y + 18) + ' L' + x + ' ' + (y + 34) + ' L' + (x + 8) + ' ' + (y + 18) + ' Z', { fill: '#FFFFFF' });
    ell(x, y, 25, 25, { fill: '#FFFFFF' }); ell(x, y, 20.5, 20.5, { fill: color });
    glyph(x, y);
  });
}
function sign() {
  group('Sign', function () {
    var p = P(5, 4, -10), x = p[0], y = p[1];
    ell(x + 8, y + 1, 22, 8, { fill: '#4E9434' });
    poly([[x - 4, y - 44], [x + 4, y - 44], [x + 4, y], [x - 4, y]], { fill: '#8A5C36' });
    path('M' + (x - 40) + ' ' + (y - 100) + ' h80 q8 0 8 8 v42 q0 8 -8 8 h-80 q-8 0 -8 -8 v-42 q0 -8 8 -8 Z', { fill: '#FFFFFF' });
    path('M' + (x - 38) + ' ' + (y - 95) + ' h76 q5 0 5 5 v38 q0 5 -5 5 h-76 q-5 0 -5 -5 v-38 q0 -5 5 -5 Z', { fill: '#F28A2E' });
    path('M' + (x - 9) + ' ' + (y - 80) + ' C' + [x - 9, y - 92, x + 10, y - 92, x + 10, y - 80].join(' ') + ' C' + [x + 10, y - 72, x, y - 73, x, y - 64].join(' '), { stroke: '#FFFFFF', w: 6 });
    ell(x, y - 54, 3.8, 3.8, { fill: '#FFFFFF' });
  });
}

// ---------- states ----------
var states = {
  Plot: function () {
    lawn();
    group('Plot', function () {
      onF(0, 10, 0, 8, { fill: '#C79A62' }, -10); onF(0.35, 9.65, 0.35, 7.65, { fill: '#D9B27C' }, -10);
      [[1, 2], [7, 1.4], [3, 6], [8, 6.2], [5.6, 2.2]].forEach(function (q) { var p = P(q[0], q[1], -10); ell(p[0], p[1], 9, 3.5, { fill: '#C79A62' }); });
      onF(0, 10, 0, 8, { stroke: '#FFFFFF', w: 3.5, dash: [11, 9] }, -10);
    });
    sign(); front();
  },
  Blueprint: function () {
    lawn(); mode = 'bp';
    group('Blueprint', function () {
      floor(true);
      onL(0, 8, 0, 74, { fill: '#4DB7E6', op: 55 }); onR(0, 10, 0, 74, { fill: '#6CC8EF', op: 55 });
      onL(0, 8, 0, 74, { stroke: '#FFFFFF', w: 2.6 }); onR(0, 10, 0, 74, { stroke: '#FFFFFF', w: 2.6 });
      onR(1.2, 3.4, 34, 62, { stroke: '#FFFFFF', w: 1.6 }); onR(6.8, 9.0, 34, 62, { stroke: '#FFFFFF', w: 1.6 });
      onL(5.5, 7.1, 0, 54, { stroke: '#FFFFFF', w: 1.6 });
      interior(function () { });
    });
    mode = 'solid'; front();
  },
  Building: function () {
    lawn(); floor();
    group('Walls', function () {
      wallL(0, 6.2, 40, true); wallR(6.4, 8.4, 34, true); wallR(0, 6.4, 74, false);
      poly([P(6.4, 0, 74), P(6.4, -0.5, 74), P(6.4, -0.5, 34), P(6.4, 0, 34)], { fill: '#C4B69B' });
      windowR(1.2, 3.4);
    });
    crate(4.4, 6.0, 1.0, 2.4, 0, 24, HOST); crate(6.6, 8.4, 1.4, 3.0, 0, 28, FRIEND); crate(4.6, 5.8, 1.2, 2.2, 24, 18, FRIEND);
    group('Ladder', function () {
      var a = P(2.0, 1.4), b = P(2.0, 0.1, 78), c = P(2.7, 1.4), d = P(2.7, 0.1, 78);
      path(dpoly([a, b], true), { stroke: '#E0A52A', w: 4 }); path(dpoly([c, d], true), { stroke: '#E0A52A', w: 4 });
      for (var i = 1; i < 7; i++) { var f = i / 7; path(dpoly([[a[0] + (b[0] - a[0]) * f, a[1] + (b[1] - a[1]) * f], [c[0] + (d[0] - c[0]) * f, c[1] + (d[1] - c[1]) * f]], true), { stroke: '#F3C552', w: 3 }); }
    });
    desk(1.1, 'Host', HOST);
    cone(P(7.2, 6)[0], P(7.2, 6)[1]); cone(P(8.8, 5)[0], P(8.8, 5)[1]); cone(P(3.2, 7.2)[0], P(3.2, 7.2)[1]);
    front();
  },
  Together: function () { lawn(); floor(); walls(); interior(function () { host(); friend(); }); front(); },
  Waiting: function () { lawn(); floor(); walls(); interior(function () { host(); ghost(7.1, 'Empty seat'); }); front(); },
  Closed: function () {
    lawn(); tint = [0.52, 0.62, 0.72];
    floor(); walls(); interior(null);
    group('Puddle', function () { var p = P(4.4, 6.7); ell(p[0], p[1], 40, 15, { fill: '#7FC4EA' }); ell(p[0] - 9, p[1] - 3, 17, 5, { fill: '#C9ECFF' }); });
    tint = null;
    cone(P(3.0, 6.9)[0], P(3.0, 6.9)[1]); cone(P(6.6, 7.0)[0], P(6.6, 7.0)[1]);
    bubble(744, 262, '#E9573F', function (x, y) { path('M' + x + ' ' + (y - 10) + ' L' + x + ' ' + (y + 2), { stroke: '#FFFFFF', w: 5.5 }); ell(x, y + 10, 3.2, 3.2, { fill: '#FFFFFF' }); });
    front();
  }
};
var name = vc.args.state;
if (name === 'HostPortrait' || name === 'FriendPortrait') {
  // the same two people on their own, for the cards on the Play screen
  vc.run('file.new', { name: name, width: 48, height: 80, units: 'Pixels' });
  OX = 24; OY = 80;
  if (name === 'HostPortrait') person(0, 0, 'Host', { main: HOST, skin: '#B97A50', hair: 'bun', hairColor: '#3B2419' });
  else person(0, 0, 'Friend', { main: FRIEND, skin: '#F3C6A0', hair: 'mop', hairColor: '#A8431F' });
} else {
  vc.run('file.new', { name: 'Scene ' + name, width: 960, height: 600, units: 'Pixels' });
  states[name]();
}
