// Runs inside VectorCraft. One 24 px artboard per icon, plus the 64 px mark in its own document.
var INK = vc.args.color || '#0E3F4C', W = 2.6;
function add(d, o) {
  var id = vc.run('path.create', { anchors: [], d: d }).id;
  vc.run('paint.setFill', o.fill ? { ids: [id], color: o.fill, objectOnly: true } : { ids: [id], none: true, objectOnly: true });
  if (o.stroke) { vc.run('paint.setStroke', { ids: [id], color: o.stroke, objectOnly: true }); vc.run('stroke.set', { ids: [id], weight: o.w || W, join: 'round', cap: 'round', objectOnly: true }); }
  else vc.run('paint.setStroke', { ids: [id], none: true, objectOnly: true });
  if (o.dx) vc.run('object.setBounds', o.bounds(id));
  return id;
}
// shift every absolute coordinate pair by dx: icon data uses only absolute M L H V C Q A Z
function shift(d, dx) {
  return d.replace(/([MLHVCQAZ])([^MLHVCQAZ]*)/g, function (m, c, r) {
    var v = (r.match(/-?\d*\.?\d+/g) || []).map(Number);
    if (c === 'H') v = v.map(function (x) { return x + dx; });
    else if (c === 'A') v = v.map(function (x, i) { return i % 7 === 5 ? x + dx : x; });
    else if (c !== 'V') v = v.map(function (x, i) { return i % 2 ? x : x + dx; });
    return c + v.join(' ');
  });
}
function circle(x, y, r) { return 'M' + (x - r) + ' ' + y + ' A' + [r, r, 0, 1, 1, x + r, y].join(' ') + ' A' + [r, r, 0, 1, 1, x - r, y].join(' ') + ' Z'; }
// [path, 'f' filled | 's' stroked, weight?]
var icons = {
  play: [['M8 5.5 L18.5 12 L8 18.5 Z', 'fs', 2.4]],
  settings: [['M3.5 8 H5.5', 's'], ['M12.5 8 H20.5', 's'], [circle(9, 8, 3), 's'], ['M3.5 16 H11.5', 's'], ['M18.5 16 H20.5', 's'], [circle(15, 16, 3), 's']],
  help: [['M7.5 8.5 C7.5 2.8 16.5 2.8 16.5 8.5 C16.5 12 12 12 12 15.2', 's', 3], [circle(12, 20, 1.9), 'f']],
  check: [['M4.5 12.5 L10 18 L19.5 6.5', 's', 3.2]],
  warning: [['M12 4 L21 19.5 H3 Z', 's'], ['M12 10 V13.5', 's', 2.4], [circle(12, 16.7, 1.4), 'f']],
  close: [['M6 6 L18 18', 's', 2.8], ['M18 6 L6 18', 's', 2.8]],
  minimise: [['M5.5 12 H18.5', 's', 2.8]],
  folder: [['M3.5 18.5 V6 H9.5 L12 8.8 H20.5 V18.5 Z', 's']],
  copy: [['M9 9 H20 V20 H9 Z', 's'], ['M5 15 H4 V4 H15 V5', 's']],
  eye: [['M2.5 12 C6.5 4.8 17.5 4.8 21.5 12 C17.5 19.2 6.5 19.2 2.5 12 Z', 's', 2.4], [circle(12, 12, 2.9), 'f']],
  repair: [['M19.5 12 C19.5 16.2 16.2 19.5 12 19.5 C7.8 19.5 4.5 16.2 4.5 12 C4.5 7.8 7.8 4.5 12 4.5 C14.8 4.5 17.2 6 18.5 8.2', 's'], ['M19.5 3.8 V8.8 H14.5', 's']],
  remove: [['M4 6.5 H20', 's'], ['M9 6 V3.5 H15 V6', 's'], ['M6 7 L7 20.5 H17 L18 7', 's']],
  download: [['M12 3.5 V14.5', 's'], ['M7 10 L12 15 L17 10', 's'], ['M4 20 H20', 's']],
  report: [['M8 5 H5 V20.5 H19 V5 H16', 's'], ['M9 3.5 H15 V7 H9 Z', 's', 2.2], ['M9 12 H15', 's', 2.2], ['M9 16 H13', 's', 2.2]],
  back: [['M20 12 H4.5', 's', 2.8], ['M10.5 5.5 L4 12 L10.5 18.5', 's', 2.8]],
  chevron: [['M9 5.5 L15.5 12 L9 18.5', 's', 3]],
  host: [['M4 20.5 V8 L12 3.5 L20 8 V20.5 Z', 's'], ['M12 9 V15', 's'], ['M9 12 H15', 's']],
  join: [['M11 3.5 H19.5 V20.5 H11', 's'], ['M3 12 H14', 's'], ['M10 7.8 L14.2 12 L10 16.2', 's']],
  address: [[circle(12, 12, 8.6), 's', 2.4], ['M3.8 12 H20.2', 's', 2.2], ['M12 3.6 C7 8 7 16 12 20.4 C17 16 17 8 12 3.6 Z', 's', 2.2]],
  info: [[circle(12, 12, 8.8), 's', 2.4], ['M12 11.5 V16', 's', 2.6], [circle(12, 8, 1.5), 'f']]
};
var names = Object.keys(icons);
if (vc.args.what === 'mark') {
  vc.run('file.new', { name: 'Mark', width: 64, height: 64, units: 'Pixels' });
  var cross = 'M24 8 Q24 5 27 5 H37 Q40 5 40 8 V24 H56 Q59 24 59 27 V37 Q59 40 56 40 H40 V56 Q40 59 37 59 H27 Q24 59 24 56 V40 H8 Q5 40 5 37 V27 Q5 24 8 24 H24 Z';
  add(cross, { fill: '#FFFFFF', stroke: '#FFFFFF', w: 9 });
  add('M24 8 Q24 5 27 5 H37 Q40 5 40 8 V22 L22 40 H8 Q5 40 5 37 V27 Q5 24 8 24 H24 Z', { fill: '#12A9C6' });
  add('M42 24 H56 Q59 24 59 27 V37 Q59 40 56 40 H40 V56 Q40 59 37 59 H27 Q24 59 24 56 V42 Z', { fill: '#F28A2E' });
} else {
  vc.run('file.new', { name: 'Icons', width: 24, height: 24, units: 'Pixels', artboards: names.length, artboardLayout: { layout: 'row', spacing: 16 } });
  names.forEach(function (k, i) {
    var ids = icons[k].map(function (p) {
      return add(shift(p[0], i * 40), { fill: p[1].indexOf('f') >= 0 ? INK : null, stroke: p[1].indexOf('s') >= 0 ? INK : null, w: p[2] });
    });
    var g = ids.length > 1 ? vc.run('object.group', { ids: ids }).id : ids[0];
    vc.run('object.setProps', { ids: [g], name: k });
    vc.run('artboard.setProps', { index: i, name: k });
  });
}
vc.log(names.join(','));
