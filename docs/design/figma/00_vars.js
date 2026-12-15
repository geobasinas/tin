const V = {
 'MicaBase (SolidBackgroundFillColorBase)':['FFF3F3F3','FF202020'],
 'TextFillColorPrimary':['E4000000','FFFFFFFF'],
 'TextFillColorSecondary':['9E000000','C5FFFFFF'],
 'TextFillColorTertiary':['72000000','87FFFFFF'],
 'TextFillColorDisabled':['5C000000','5DFFFFFF'],
 'TextOnAccentFillColorPrimary':['FFFFFFFF','FF000000'],
 'AccentFillColorDefault':['FF005FB8','FF60CDFF'],
 'AccentTextFillColorPrimary':['FF003E92','FF99EBFF'],
 'ControlFillColorDefault':['B3FFFFFF','0FFFFFFF'],
 'ControlFillColorInputActive':['FFFFFFFF','B31E1E1E'],
 'ControlAltFillColorSecondary':['06000000','19000000'],
 'SubtleFillColorSecondary':['09000000','0FFFFFFF'],
 'SubtleFillColorTertiary':['06000000','0AFFFFFF'],
 'ControlStrokeColorDefault':['0F000000','12FFFFFF'],
 'ControlStrongStrokeColorDefault':['72000000','8BFFFFFF'],
 'CardBackgroundFillColorDefault':['B3FFFFFF','0DFFFFFF'],
 'CardStrokeColorDefault':['0F000000','19000000'],
 'DividerStrokeColorDefault':['0F000000','15FFFFFF'],
 'SurfaceStrokeColorDefault':['66757575','66757575'],
 'AcrylicBackgroundFillColorDefault':['FFF9F9F9','FF2C2C2C'],
 'SystemFillColorSuccess':['FF0F7B0F','FF6CCB5F'],
 'SystemFillColorAttentionBackground':['80F6F6F6','08FFFFFF'],
 'Canvas-DesktopBackdrop (not part of app)':['FFD5DEE8','FF12161B'],
};
const col = figma.variables.createVariableCollection('WinUI theme resources');
col.renameMode(col.modes[0].modeId, 'Light');
const light = col.modes[0].modeId;
const dark = col.addMode('Dark');
const rgba = h => ({ a: parseInt(h.slice(0,2),16)/255, r: parseInt(h.slice(2,4),16)/255, g: parseInt(h.slice(4,6),16)/255, b: parseInt(h.slice(6,8),16)/255 });
const made = [];
for (const [name, [l, d]] of Object.entries(V)) {
  const v = figma.variables.createVariable(name, col, 'COLOR');
  v.scopes = ['ALL_FILLS', 'STROKE_COLOR'];
  v.setValueForMode(light, rgba(l)); v.setValueForMode(dark, rgba(d));
  made.push(v.id);
}
const page = figma.root.children[0]; page.name = 'Tin design';
await figma.loadFontAsync({family:'Inter',style:'Semi Bold'});
const mk = (name) => {
  const b = figma.createAutoLayout('VERTICAL'); b.name = name; b.itemSpacing = 56;
  b.paddingTop = b.paddingBottom = b.paddingLeft = b.paddingRight = 64;
  b.fills = [figma.variables.setBoundVariableForPaint({type:'SOLID',color:{r:0,g:0,b:0}}, 'color', figma.variables.getVariableById ? null : null) ].filter(()=>false);
  return b;
};
const bg = (await figma.variables.getLocalVariablesAsync('COLOR')).find(v => v.name.startsWith('Canvas-'));
const board = mk('Tin / Light');
board.fills = [figma.variables.setBoundVariableForPaint({type:'SOLID',color:{r:0,g:0,b:0}}, 'color', bg)];
board.x = 200; board.y = 200;
const rows = [];
for (const n of ['Row 1 - Panel', 'Row 2 - Windows and menus']) {
  const r = figma.createAutoLayout('HORIZONTAL'); r.name = n; r.itemSpacing = 56; r.fills = [];
  board.appendChild(r); rows.push(r.id);
}
return { collection: col.id, light, dark, vars: made.length, board: board.id, rows };
