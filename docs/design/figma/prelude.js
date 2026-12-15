const collections = await figma.variables.getLocalVariableCollectionsAsync();
const col = collections.find(c => c.name === 'WinUI theme resources');
const C = {};
for (const v of await figma.variables.getLocalVariablesAsync('COLOR')) C[v.name.split(' ')[0]] = v;
await figma.loadFontAsync({family:'Inter',style:'Regular'});
await figma.loadFontAsync({family:'Inter',style:'Semi Bold'});
const P = n => { if (!C[n]) throw new Error('no var ' + n); return figma.variables.setBoundVariableForPaint({type:'SOLID',color:{r:0,g:0,b:0}}, 'color', C[n]); };
const FW = new Set(), FH = new Set();
const fw = n => (FW.add(n.id), n);
const fh = n => (FH.add(n.id), n);
const TS = { caption:[12,16,'Regular'], captionStrong:[12,16,'Semi Bold'], body:[14,20,'Regular'], bodyStrong:[14,20,'Semi Bold'], subtitle:[20,28,'Semi Bold'], title:[28,36,'Semi Bold'] };
function txt(s, style, color, o) {
  o = o || {}; const t = figma.createText(); const [fs, lh, st] = TS[style || 'body'];
  t.fontName = {family:'Inter', style: st}; t.fontSize = fs; t.lineHeight = {unit:'PIXELS', value: lh};
  t.characters = s; t.fills = [P(color || 'TextFillColorPrimary')]; t.name = o.name || s.slice(0, 32);
  if (o.w) { t.textAutoResize = 'HEIGHT'; t.resize(o.w, t.height); }
  if (o.strike) t.textDecoration = 'STRIKETHROUGH';
  if (o.link) { const i = s.indexOf(o.link); if (i >= 0) { t.setRangeFills(i, i + o.link.length, [P('AccentTextFillColorPrimary')]); t.setRangeTextDecoration(i, i + o.link.length, 'UNDERLINE'); } }
  return t;
}
function box(dir, o, kids) {
  o = o || {}; kids = (kids || []).filter(Boolean);
  const f = figma.createAutoLayout(dir === 'h' ? 'HORIZONTAL' : 'VERTICAL');
  f.name = o.name || (dir === 'h' ? 'Row' : 'Column');
  f.itemSpacing = o.gap || 0;
  let p = o.p == null ? [0,0,0,0] : o.p; if (typeof p === 'number') p = [p,p,p,p]; if (p.length === 2) p = [p[0],p[1],p[0],p[1]];
  f.paddingTop = p[0]; f.paddingRight = p[1]; f.paddingBottom = p[2]; f.paddingLeft = p[3];
  f.fills = o.fill ? [P(o.fill)] : [];
  if (o.stroke) { f.strokes = [P(o.stroke)]; f.strokeWeight = o.sw || 1; f.strokeAlign = 'INSIDE'; }
  if (o.r != null) f.cornerRadius = o.r;
  if (o.align) f.counterAxisAlignItems = o.align;
  if (o.justify) f.primaryAxisAlignItems = o.justify;
  for (const k of kids) { f.appendChild(k); if (FW.has(k.id)) k.layoutSizingHorizontal = 'FILL'; if (FH.has(k.id)) k.layoutSizingVertical = 'FILL'; }
  const hasFW = kids.some(k => FW.has(k.id)), hasFH = kids.some(k => FH.has(k.id));
  if (o.w || o.h) {
    f.resize(o.w || Math.max(f.width, 1), o.h || Math.max(f.height, 1));
    if (!o.w && !hasFW) f.layoutSizingHorizontal = 'HUG';
    if (!o.h && !hasFH) f.layoutSizingVertical = 'HUG';
  }
  if (o.shadow) f.effects = [{type:'DROP_SHADOW', color:{r:0,g:0,b:0,a:0.26}, offset:{x:0,y:o.shadow/2}, radius:o.shadow, spread:0, visible:true, blendMode:'NORMAL'}];
  if (o.clip != null) f.clipsContent = o.clip;
  return f;
}
const spacer = () => { const f = figma.createFrame(); f.resize(1, 1); f.fills = []; f.name = 'Spacer'; return fw(f); };
const S = d => `<path d="${d}" stroke="#000" stroke-linecap="round" stroke-linejoin="round"/>`;
const ICONS = {
  chevDown: S('M4 6l4 4 4-4'), chevRight: S('M6 4l4 4-4 4'),
  search: '<circle cx="7" cy="7" r="4.5" stroke="#000"/>' + S('M10.5 10.5L14 14'),
  more: '<circle cx="3" cy="8" r="1" fill="#000"/><circle cx="8" cy="8" r="1" fill="#000"/><circle cx="13" cy="8" r="1" fill="#000"/>',
  copy: '<rect x="5.5" y="5.5" width="8" height="8" rx="1.5" stroke="#000"/>' + S('M3.5 10.5v-6a2 2 0 0 1 2-2h5'),
  send: S('M2.5 8h8.5M7.5 4.5L11 8l-3.5 3.5') + S('M13.5 3v10'),
  del: S('M3 4.5h10M6.5 4.5v-2h3v2M4.5 4.5l.5 9h6l.5-9'),
  check: S('M3.5 8.5l3 3 6-7'), close: S('M4 4l8 8M12 4l-8 8'), add: S('M8 3v10M3 8h10'),
  min: S('M4 8h8'), max: '<rect x="4.5" y="4.5" width="7" height="7" stroke="#000"/>',
  info: '<circle cx="8" cy="8" r="6" stroke="#000"/>' + S('M8 7.5v3.5') + '<circle cx="8" cy="5.2" r="0.7" fill="#000"/>',
  settings: '<circle cx="8" cy="8" r="2" stroke="#000"/>' + S('M8 1.8v2M8 12.2v2M1.8 8h2M12.2 8h2M3.6 3.6l1.4 1.4M11 11l1.4 1.4M3.6 12.4L5 11M11 5l1.4-1.4'),
  tin: '<rect x="2.5" y="6" width="11" height="7.5" rx="1.5" stroke="#000"/><rect x="1.5" y="3" width="13" height="3" rx="1" stroke="#000"/>',
  grip: [5.5,10.5].map(x => [4,8,12].map(y => `<circle cx="${x}" cy="${y}" r="0.9" fill="#000"/>`).join('')).join(''),
};
function icon(name, color, size) {
  const n = figma.createNodeFromSvg(`<svg width="16" height="16" viewBox="0 0 16 16" fill="none" xmlns="http://www.w3.org/2000/svg">${ICONS[name]}</svg>`);
  n.name = 'Icon / ' + name;
  for (const v of n.findAll(x => x.type !== 'FRAME' && x.type !== 'GROUP' && 'strokes' in x)) {
    if (v.strokes.length) v.strokes = [P(color || 'TextFillColorPrimary')];
    if (Array.isArray(v.fills) && v.fills.length) v.fills = [P(color || 'TextFillColorPrimary')];
  }
  if (size && size !== 16) n.rescale(size / 16);
  return n;
}
const iconBtn = (name, o) => box('h', Object.assign({name:'Button / ' + name, w:32, h:32, r:4, align:'CENTER', justify:'CENTER'}, o || {}), [icon(name, (o && o.color) || 'TextFillColorSecondary')]);
function checkbox(on) {
  return on ? box('h', {name:'CheckBox (checked)', w:20, h:20, r:4, fill:'AccentFillColorDefault', align:'CENTER', justify:'CENTER'}, [icon('check', 'TextOnAccentFillColorPrimary', 14)])
            : box('h', {name:'CheckBox', w:20, h:20, r:4, fill:'ControlAltFillColorSecondary', stroke:'ControlStrongStrokeColorDefault'});
}
function toggle(on, label) {
  const knob = figma.createEllipse(); knob.resize(12, 12); knob.fills = [P(on ? 'TextOnAccentFillColorPrimary' : 'TextFillColorSecondary')]; knob.name = 'Knob';
  const sw = box('h', {name:'ToggleSwitch', w:40, h:20, r:10, p:[0,4], align:'CENTER', justify: on ? 'MAX' : 'MIN', fill: on ? 'AccentFillColorDefault' : 'ControlAltFillColorSecondary', stroke: on ? null : 'ControlStrongStrokeColorDefault'}, [knob]);
  return box('h', {name:'ToggleSwitch ' + (on ? 'On' : 'Off'), gap:12, align:'CENTER'}, [label === false ? null : txt(on ? 'On' : 'Off'), sw]);
}
const button = (label, accent, ic) => box('h', {name:'Button / ' + label, h:32, p:[0,12], gap:8, r:4, align:'CENTER', justify:'CENTER', fill: accent ? 'AccentFillColorDefault' : 'ControlFillColorDefault', stroke: accent ? null : 'ControlStrokeColorDefault'}, [ic ? icon(ic, accent ? 'TextOnAccentFillColorPrimary' : 'TextFillColorPrimary') : null, txt(label, 'body', accent ? 'TextOnAccentFillColorPrimary' : 'TextFillColorPrimary')]);
const combo = (label, w) => box('h', {name:'ComboBox', w: w || 160, h:32, p:[0,10,0,12], r:4, align:'CENTER', fill:'ControlFillColorDefault', stroke:'ControlStrokeColorDefault'}, [txt(label), spacer(), icon('chevDown', 'TextFillColorSecondary', 12)]);
const divider = () => { const r = figma.createRectangle(); r.resize(10, 1); r.fills = [P('DividerStrokeColorDefault')]; r.name = 'Divider'; return fw(r); };
const kbd = s => box('h', {name:'Key ' + s, h:24, p:[0,8], r:4, align:'CENTER', fill:'ControlFillColorDefault', stroke:'ControlStrokeColorDefault'}, [txt(s, 'caption', 'TextFillColorSecondary')]);
const surface = (label, node, note) => box('v', {name: label, gap:14}, [txt(label, 'bodyStrong', 'TextFillColorPrimary'), node, note ? txt(note, 'caption', 'TextFillColorSecondary', {w: Math.max(node.width, 200)}) : null]);
