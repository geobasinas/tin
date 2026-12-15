
const row2 = await figma.getNodeByIdAsync('8:28');
if (!row2 || row2.type !== 'FRAME') return { error: 'row2 missing' };
const titleBar = (title, full) => fw(box('h', {name:'Title bar', h:32, p:[0,0,0,12], gap:10, align:'CENTER'}, [icon('tin', 'TextFillColorPrimary'), txt(title, 'caption'), spacer(), full ? box('h', {w:46, h:32, align:'CENTER', justify:'CENTER'}, [icon('min')]) : null, full ? box('h', {w:46, h:32, align:'CENTER', justify:'CENTER'}, [icon('max')]) : null, box('h', {w:46, h:32, align:'CENTER', justify:'CENTER'}, [icon('close')])]));
const card = (title, desc, control, w) => fw(box('h', {name:'Setting / ' + title, p:[12,16], gap:16, r:4, align:'CENTER', fill:'CardBackgroundFillColorDefault', stroke:'CardStrokeColorDefault'}, [fw(box('v', {gap:2}, [txt(title), desc ? txt(desc, 'caption', 'TextFillColorSecondary', {w: w || 330}) : null])), control]));
const head = s => box('h', {p:[14,0,4,0]}, [txt(s, 'bodyStrong')]);
const appRow = n => fw(box('h', {p:[4,0], align:'CENTER'}, [txt(n), spacer(), iconBtn('del', {w:28, h:28})]));
const ignored = fw(box('v', {name:'Setting / Ignored apps', p:[12,16], gap:6, r:4, fill:'CardBackgroundFillColorDefault', stroke:'CardStrokeColorDefault'}, [
  fw(box('h', {gap:16, align:'CENTER'}, [fw(box('v', {gap:2}, [txt('Ignored apps'), txt('The trigger does nothing while one of these apps is in the foreground.', 'caption', 'TextFillColorSecondary', {w:380})])), button('Add app…')])),
  divider(), appRow('1Password.exe'), appRow('KeePassXC.exe'), appRow('Bitwarden.exe')]));
const info = fw(box('h', {name:'InfoBar', p:[12,16], gap:12, r:4, fill:'SystemFillColorAttentionBackground', stroke:'CardStrokeColorDefault'}, [icon('info', 'AccentFillColorDefault'), txt('The trigger cannot work while an administrator (elevated) window is focused, because Windows blocks it. Use the tray icon there instead. Tin never needs to run as administrator.', 'caption', 'TextFillColorPrimary', {w:480})]));
const settings = box('v', {name:'Settings window', w:600, fill:'MicaBase', stroke:'SurfaceStrokeColorDefault', r:8, shadow:32, clip:true}, [
  titleBar('Tin Settings', true),
  fw(box('v', {name:'Content (scrolls)', p:[4,24,24,24], gap:4}, [
    txt('Settings', 'subtitle'),
    head('Capture'),
    card('Trigger', 'How to open Tin from anywhere.', combo('Double Shift', 170)),
    card('Double-press interval', 'Both presses must land within this time.', combo('300 ms', 170)),
    card('Hotkey', 'Used when the trigger is Hotkey or Both.', box('h', {gap:4}, [kbd('Ctrl'), kbd('Alt'), kbd('Space')])),
    card('Capture source details', 'Save the app name, window title, time and page URL with each captured item.', toggle(true)),
    card('Pause capture', 'Temporarily ignore the trigger everywhere.', toggle(false)),
    info, ignored,
    head('Behaviour'),
    card('Restore focus when the panel closes', 'Return to the app you came from, with caret and selection intact.', toggle(true)),
    card('Start Tin when I sign in', null, toggle(false)),
    head('Storage'),
    card('Notes file', 'C:\\Users\\you\\AppData\\Roaming\\Tin\\tin.md', box('h', {gap:8}, [button('Change…'), button('Open folder')]), 250),
    head('Appearance'),
    card('Theme', 'Tin always uses your Windows accent colour.', combo('Use system setting', 170)),
    head('Updates'),
    card('Check for updates', 'Off by default. When on, Tin contacts one address and nothing else.', toggle(false)),
    head('About'),
    card('Tin 1.0.0', 'Licence: not activated', button('Enter licence key…')),
  ]))]);
const key = s => box('h', {name:'Key ' + s, w:72, h:40, r:4, align:'CENTER', justify:'CENTER', fill:'ControlFillColorDefault', stroke:'ControlStrokeColorDefault'}, [txt(s, 'bodyStrong')]);
const firstRun = box('v', {name:'First-run window', w:480, fill:'MicaBase', stroke:'SurfaceStrokeColorDefault', r:8, shadow:32, clip:true}, [
  titleBar('Tin', false),
  fw(box('v', {p:[8,24,24,24], gap:16}, [
    txt('Welcome to Tin', 'subtitle'),
    txt('Tin keeps the things you find while you work: answers, links, ideas, the next prompt. Everything stays in one Markdown file on this PC. No account, no sync, no telemetry.', 'body', 'TextFillColorSecondary', {w:432}),
    fw(box('v', {name:'Try it card', p:16, gap:12, r:4, align:'CENTER', fill:'CardBackgroundFillColorDefault', stroke:'CardStrokeColorDefault'}, [
      box('h', {gap:8, align:'CENTER'}, [key('Shift'), key('Shift')]),
      txt('Press Shift twice quickly, anywhere in Windows.', 'bodyStrong'),
      (() => { const t = txt('If text is selected, Tin saves it. If not, Tin opens ready to type.', 'caption', 'TextFillColorSecondary', {w:380}); t.textAlignHorizontal = 'CENTER'; return t; })(),
      box('h', {gap:6, align:'CENTER'}, [icon('check', 'SystemFillColorSuccess'), txt('That worked. Tin is listening.', 'caption', 'SystemFillColorSuccess')]),
    ])),
    card('Start Tin when I sign in', null, toggle(false)),
    fw(box('h', {align:'CENTER'}, [spacer(), button('Get started', true)])),
  ]))]);
const mi = (label, o) => { o = o || {}; return fw(box('h', {name:'Menu item / ' + label, h:32, p:[0,12], gap:12, r:4, align:'CENTER', fill: o.hover ? 'SubtleFillColorSecondary' : null}, [o.icon === undefined ? null : (o.icon ? icon(o.icon, o.accent ? 'AccentFillColorDefault' : 'TextFillColorPrimary') : box('h', {w:16, h:16})), txt(label, o.strong ? 'bodyStrong' : 'body'), spacer(), o.key ? txt(o.key, 'caption', 'TextFillColorSecondary') : null])); };
const sep = () => fw(box('v', {p:[3,0]}, [divider()]));
const flyout = (name, w, kids) => box('v', {name, w, p:4, gap:2, r:8, fill:'AcrylicBackgroundFillColorDefault', stroke:'SurfaceStrokeColorDefault', shadow:16}, kids);
const tray = flyout('Tray menu', 220, [mi('Open Tin', {icon:null, strong:true}), mi('Settings', {icon:null}), mi('Pause capture', {icon:'check'}), sep(), mi('Quit Tin', {icon:null})]);
const lists = flyout('List switcher flyout', 260, [mi('Inbox', {icon:'check', accent:true, key:'Ctrl+1', hover:true}), mi('Tin project', {icon:null, key:'Ctrl+2'}), mi('Reading', {icon:null, key:'Ctrl+3'}), sep(), mi('New list…', {icon:'add', key:'Ctrl+Shift+N'}), mi('Rename list…', {icon:null}), mi('Delete list', {icon:'del'})]);
const out = [];
for (const [label, node, note] of [
  ['6. Settings', settings, 'A normal resizable window; the content scrolls. Changes apply immediately, there is no Save button.'],
  ['7. First run', firstRun, 'Shown once. The line under the keys reads "Waiting for double Shift…" until the trigger is detected.'],
  ['8. Tray menu', tray, 'Right-click the tray icon. Left-click opens the panel. Pause capture shows a check mark while paused.'],
  ['9. List switcher', lists, 'Opens from the list name in the panel header or with Ctrl+L.']]) {
  const s = surface(label, node, note); row2.appendChild(s); out.push(s.id);
}
return { createdNodeIds: out };
