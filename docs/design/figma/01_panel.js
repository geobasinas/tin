
const row1 = await figma.getNodeByIdAsync('8:27');
if (!row1 || row1.type !== 'FRAME') return { error: 'row1 missing' };
const caret = () => { const r = figma.createRectangle(); r.resize(1, 18); r.fills = [P('TextFillColorPrimary')]; r.name = 'Caret'; return r; };
function item(o) {
  const st = o.state || 'normal';
  const actions = st === 'hover' || st === 'selected';
  const checked = !!o.checked;
  let body;
  if (st === 'editing') {
    const inner = o.text ? txt(o.text, 'body', 'TextFillColorPrimary', {w: 364}) : box('h', {gap:2, align:'CENTER'}, [caret(), txt('New item', 'body', 'TextFillColorTertiary')]);
    body = fw(box('v', {name:'TextBox (focused)', p:[5,10,6,10], r:4, fill:'ControlFillColorInputActive', stroke:'AccentFillColorDefault'}, [inner]));
    body.strokeTopWeight = 0; body.strokeLeftWeight = 0; body.strokeRightWeight = 0; body.strokeBottomWeight = 2;
  } else {
    body = box('v', {name:'Text', gap:2}, [txt(o.text, 'body', checked ? 'TextFillColorSecondary' : 'TextFillColorPrimary', {w: actions ? 276 : 386, strike: checked, link: o.link}), o.src ? txt(o.src, 'caption', 'TextFillColorTertiary') : null]);
  }
  const acts = actions ? box('h', {name:'Hover actions'}, [iconBtn('copy', {w:28, h:28}), iconBtn('send', {w:28, h:28}), iconBtn('del', {w:28, h:28})]) : null;
  const row = fw(box('h', {name:'Item / ' + st + (checked ? ' checked' : ''), gap:10, p: st === 'editing' ? [3,8,3,8] : [6,8], r:4, fill: actions ? 'SubtleFillColorSecondary' : null}, [box('v', {p: st === 'editing' ? [5,0,0,0] : 0}, [checkbox(checked)]), body, actions ? spacer() : null, acts]));
  if (st === 'selected') { const pill = figma.createRectangle(); pill.resize(3, 16); pill.cornerRadius = 1.5; pill.fills = [P('AccentFillColorDefault')]; pill.name = 'Selection indicator'; row.appendChild(pill); pill.layoutPositioning = 'ABSOLUTE'; pill.x = 0; pill.y = 8; }
  return row;
}
const listBtn = name => box('h', {name:'List switcher', h:32, p:[0,8], gap:6, r:4, align:'CENTER'}, [txt(name, 'bodyStrong'), icon('chevDown', 'TextFillColorSecondary', 12)]);
const header = name => fw(box('h', {name:'Header', p:[6,8], align:'CENTER'}, [listBtn(name), spacer(), iconBtn('search'), iconBtn('settings')]));
const searchHeader = q => { const tb = fw(box('h', {name:'Search box (focused)', h:32, p:[0,10], gap:8, r:4, align:'CENTER', fill:'ControlFillColorInputActive', stroke:'AccentFillColorDefault'}, [icon('search', 'TextFillColorSecondary'), txt(q), caret()])); tb.strokeTopWeight = 0; tb.strokeLeftWeight = 0; tb.strokeRightWeight = 0; tb.strokeBottomWeight = 2; return fw(box('h', {name:'Header (search)', p:[6,8], gap:4, align:'CENTER'}, [tb, iconBtn('close')])); };
const doneRow = (n, open) => fw(box('h', {name:'Done section header', p:[8,8,6,8], gap:8, align:'CENTER'}, [icon(open ? 'chevDown' : 'chevRight', 'TextFillColorSecondary', 12), txt('Done', 'captionStrong', 'TextFillColorSecondary'), txt(String(n), 'caption', 'TextFillColorTertiary'), spacer(), txt('Clear', 'caption', 'AccentTextFillColorPrimary')]));
const group = s => fw(box('h', {name:'Group header', p:[8,8,4,8]}, [txt(s, 'captionStrong', 'TextFillColorSecondary')]));
const footer = s => fw(box('h', {name:'Key hints', p:[8,12]}, [txt(s, 'caption', 'TextFillColorTertiary')]));
const HINT = 'Enter new  ·  Space done  ·  Ctrl+C copy  ·  Ctrl+L lists  ·  Esc close';
const panel = (name, head, kids, hint, h) => box('v', {name, w:440, h, fill:'MicaBase', stroke:'SurfaceStrokeColorDefault', r:8, shadow:32, clip:true}, [head, (h ? fh : x => x)(fw(box('v', {name:'Items', p:[0,4,4,4], gap:2}, kids))), divider(), footer(hint || HINT)]);
const A = panel('Capture panel', header('Inbox'), [
  item({state:'editing'}),
  item({text:'Ask Claude to compare the two retry strategies before picking one'}),
  item({text:'Try: "rewrite this as a single SQL query with a window function"'}),
  item({text:'WinUI 3 Mica docs https://learn.microsoft.com/windows/apps/design/style/mica', link:'https://learn.microsoft.com/windows/apps/design/style/mica', src:'Chrome · Mica material · 14:02'}),
  doneRow(3, false)]);
const B = panel('Capture panel', header('Inbox'), [
  item({state:'selected', text:'Exponential backoff with jitter avoids synchronized retries; cap the delay at 30 s and stop after 5 attempts.', src:'ChatGPT · Retry strategies · just now'}),
  item({text:'Ask Claude to compare the two retry strategies before picking one'}),
  item({text:'Try: "rewrite this as a single SQL query with a window function"'}),
  doneRow(3, false)], 'Captured from ChatGPT  ·  Ctrl+Z undo  ·  Enter new  ·  Esc close');
const Cc = panel('Main list', header('Tin project'), [
  item({text:'Normal item'}),
  item({state:'hover', text:'Hovered item: copy, paste into previous app, delete'}),
  item({state:'selected', text:'Selected item (keyboard focus)'}),
  item({state:'editing', text:'Item being edited\nShift+Enter adds a line break'}),
  item({text:'Multi-line items keep their line breaks:\n1. first prompt\n2. second prompt', src:'Cursor · main.rs · 13:40'}),
  doneRow(2, true),
  item({checked:true, text:'Checked item moves to Done'}),
  item({checked:true, text:'Read https://learn.microsoft.com/windows/apps', link:'https://learn.microsoft.com/windows/apps'})]);
const t1 = txt('Nothing here yet', 'bodyStrong'); const t2 = txt('Press Enter to add an item, or select text in any app and press Shift twice.', 'caption', 'TextFillColorSecondary', {w:280}); t2.textAlignHorizontal = 'CENTER';
const D = panel('Empty state', header('Reading'), [fh(fw(box('v', {name:'Empty state', gap:8, align:'CENTER', justify:'CENTER'}, [icon('tin', 'TextFillColorTertiary', 32), t1, t2])))], null, 300);
const E = panel('Search', searchHeader('retry'), [
  group('Inbox'),
  item({state:'selected', text:'Ask Claude to compare the two retry strategies before picking one'}),
  item({text:'Exponential backoff with jitter avoids synchronized retries; cap the delay at 30 s and stop after 5 attempts.'}),
  group('Tin project'),
  item({text:'Add retry to the update check'})], '3 results in 2 lists  ·  Enter go to item  ·  Esc clear search');
const out = [];
for (const [label, node, note] of [
  ['1. Capture panel: opened with nothing selected', A, 'The panel is the whole app. It opens on the active monitor with the caret in an empty new item at the top.'],
  ['2. Capture panel: text was selected', B, 'The selection is saved as a new item at the top, with its source app, window title and time. The item is selected so Ctrl+Z or Delete removes it.'],
  ['3. Main list: item states and Done section', Cc, 'Normal, hovered, selected, being edited, multi-line, and checked. Checked items move to the collapsible Done section; Clear removes them all.'],
  ['4. Empty state', D, null],
  ['5. Search across all lists', E, 'Ctrl+F replaces the header with a search box. Results are grouped by list.']]) {
  const s = surface(label, node, note); row1.appendChild(s); out.push(s.id);
}
return { createdNodeIds: out, rowWidth: row1.width };
