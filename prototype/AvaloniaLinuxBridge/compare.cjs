// 用法（在這個資料夾）：node compare.cjs ../AvaloniaOracle/facts/avalonia-names.txt facts/avalonia-linux-atspi.txt
// 左邊是 AutomationPeer 那一層，右邊是 atspi.py 從 AT-SPI 讀到的。印角色對照、名稱或鍵盤對不上的每一支、
// peer 沒有名稱、AT-SPI 卻有一個的（Avalonia 在 Linux 拿類別名稱補）、名稱是空的卻有描述／說明／文字／值的。
const fs = require('fs');
const peers = fs.readFileSync(process.argv[2], 'utf8').split(/\r?\n/), rows = fs.readFileSync(process.argv[3], 'utf8').split(/\r?\n/);
const P = {};
for (const l of peers) { const f = l.split('|'); if (f[0] === 'name') P[f[1]] = { type: f[2], name: f[3] }; if (f[0] === 'view' && P[f[1]]) P[f[1]].focus = f[3].split('=')[1]; }
const A = {};
for (const l of rows) { const f = l.split('|'); if (f[0] !== 'atspi') continue; const o = { role: f[3] }; for (const kv of f.slice(4)) { const i = kv.indexOf('='); o[kv.slice(0, i)] = kv.slice(i + 1); } (A[f[1]] ??= []).push(o); }
const roles = {}, diffs = [], extra = [], filled = {};
for (const id of Object.keys(P)) {
  const p = P[id], a = A[id];
  if (!a) { diffs.push(`MISSING ${id}`); continue; }
  if (a.length > 1) diffs.push(`DUP ${id} x${a.length}`);
  const x = a[0]; const k = `${p.type} -> ${x.role.replace(/U\+0020/g, " ")}`; roles[k] = (roles[k] || 0) + 1;
  if (p.name === '-' && x.name !== '-') (filled[x.name] ??= []).push(id);
  else if (x.name !== p.name) diffs.push(`NAME ${id}: peer "${p.name}" | atspi "${x.name}"`);
  if ((p.focus === 'True') !== (x.focusable === 'true'))
    diffs.push(`DIFF ${id}: peer ${p.type} "${p.name}" focus=${p.focus} | atspi ${x.role} name=${x.name} focusable=${x.focusable}`);
  if (p.name === '-' && ['desc', 'help', 'text', 'value', 'labelledby'].some(k => x[k] !== '-'))
    extra.push(`${id.padEnd(32)} ${x.role.padEnd(14)} desc=${x.desc} help=${x.help} text=${x.text} value=${x.value} labelledby=${x.labelledby}`);
}
console.log(Object.entries(roles).sort().map(([k, v]) => `${v}\t${k}`).join('\n'));
console.log('--- peer has no name, AT-SPI reports one'); console.log(Object.entries(filled).sort().map(([n, ids]) => `${String(ids.length).padStart(3)} ${n.padEnd(24)} ${ids.join(' ')}`).join('\n') || '(none)');
console.log('--- differences'); console.log(diffs.join('\n') || '(none)');
console.log('--- unnamed, but AT-SPI carries something else'); console.log(extra.join('\n'));
