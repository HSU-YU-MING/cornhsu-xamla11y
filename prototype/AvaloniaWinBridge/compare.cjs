// 用法（在這個資料夾）：node compare.cjs ../AvaloniaOracle/facts/avalonia-names.txt facts/avalonia-win-uia.txt
// 左邊是 AutomationPeer 那一層，右邊是 winuia 從 UI Automation 讀到的。印類型對照、名稱或鍵盤對不上的每一支、名稱是空的卻有 HelpText／Value 的。
const fs = require('fs');
const peers = fs.readFileSync(process.argv[2], 'utf8').split(/\r?\n/), uia = fs.readFileSync(process.argv[3], 'utf8').split(/\r?\n/);
const P = {};
for (const l of peers) { const f = l.split('|'); if (f[0] === 'name') P[f[1]] = { type: f[2], name: f[3] }; if (f[0] === 'view' && P[f[1]]) { P[f[1]].ctrl = f[2].split('=')[1]; P[f[1]].focus = f[3].split('=')[1]; } }
const A = {};
for (const l of uia) { const f = l.split('|'); if (f[0] !== 'uia') continue; const o = { ct: f[3] }; for (const kv of f.slice(4)) { const i = kv.indexOf('='); o[kv.slice(0, i)] = kv.slice(i + 1); } (A[f[1]] ??= []).push(o); }
const types = {}, rows = [], extra = [];
for (const id of Object.keys(P)) {
  const p = P[id], a = A[id];
  if (!a) { rows.push(`MISSING ${id}`); continue; }
  if (a.length > 1) rows.push(`DUP ${id} x${a.length}`);
  const x = a[0]; const k = `${p.type} -> ${x.ct}`; types[k] = (types[k] || 0) + 1;
  if (x.name !== p.name || (p.focus === 'True') !== (x.focusable === 'true') || (p.ctrl === 'True') !== (x.ctrl === 'true'))
    rows.push(`DIFF ${id}: peer ${p.type} "${p.name}" focus=${p.focus} ctrl=${p.ctrl} | uia ${x.ct} name=${x.name} focusable=${x.focusable} ctrl=${x.ctrl}`);
  if (x.name === '-' && (x.help !== '-' || x.value !== '-' || x.labeledby !== '-')) extra.push(`${id.padEnd(32)} ${x.ct.padEnd(12)} help=${x.help} value=${x.value} labeledby=${x.labeledby}`);
}
console.log(Object.entries(types).sort().map(([k, v]) => `${v}\t${k}`).join('\n'));
console.log('--- differences'); console.log(rows.join('\n') || '(none)');
console.log('--- unnamed, but UIA carries something else'); console.log(extra.join('\n'));
