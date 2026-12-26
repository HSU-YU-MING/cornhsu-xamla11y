// 真的 NVDA 走過 uiaoracle 的 nvda-window，記下每一案念了什麼。
//
//   node prototype/UiaOracle/nvda.mjs <guidepup 的資料夾> <uiaoracle.exe> [輸出.json] [語言，如 en、zh_TW] [案例檔=nvda.txt]
//
// 案例檔 nvda-walk.txt 是走訪：一案好幾站，記每一站是哪個元素、念了什麼，走到同一站第二次就換下一案。
//
// guidepup 的資料夾：裝過 @guidepup/guidepup 的 node_modules（先 npx @guidepup/setup install nvda）。
// ⚠ 會出聲、會搶焦點；要互動桌面，不進 CI。按鍵是真的送到前景視窗：視窗一失去前景就停手，不繼續按。
import fs from 'node:fs';
import path from 'node:path';
import { createRequire } from 'node:module';
import { spawn, execFileSync } from 'node:child_process';
import { watchReaderPopups } from '../reader-popups.mjs';

const [modules, exe, out = 'nvda-facts.json', lang, facts = 'nvda.txt'] = process.argv.slice(2);
const walk = facts === 'nvda-walk.txt';
// NVDA 的 --lang 只管這一次，不改設定；guidepup 沒有這個參數，替它啟動的 nvda.exe 加上去
const cp = createRequire(import.meta.url)('node:child_process');
const spawned = cp.spawn;
if (lang) cp.spawn = (file, args, options) => spawned(file, /nvda.exe$/i.test(file) ? [...args, `--lang=${lang}`] : args, options);
const { nvda } = createRequire(path.join(path.resolve(modules), 'x.js'))('@guidepup/guidepup');
const sleep = ms => new Promise(r => setTimeout(r, ms));
const running = name => execFileSync('tasklist', ['/FI', `IMAGENAME eq ${name}`, '/NH'], { encoding: 'utf8' }).toLowerCase().includes(name.toLowerCase());
if (running('nvda.exe')) { console.error('NVDA is already running; close it first'); process.exit(2); }

const host = spawn(exe, ['nvda-window', facts], { stdio: ['pipe', 'pipe', 'inherit'] });
const cases = [];
let active = false, focus = null, ready = false, lost = 0;
let buffer = '';
host.stdout.setEncoding('utf8');
host.stdout.on('data', d => {
  buffer += d;
  const lines = buffer.split(/\r?\n/);
  buffer = lines.pop();
  for (const l of lines) {
    const [kind, a, b, c, d, r] = l.split('\t');
    if (kind === 'case') cases.push({ title: b, tool: c, xaml: d, resources: r });
    else if (kind === 'ready') ready = true;
    else if (kind === 'active') active = true;
    else if (kind === 'lost') { active = false; lost++; }
    else if (kind === 'focus') focus = { at: a, type: b, name: c };
  }
});
let stopPopups = () => {};
const stop = async (code, why) => {
  if (why) console.error(why);
  try { await nvda.stop(); } catch { /* 沒起來就算了 */ }
  // 關掉閱讀器時 Windows 會再開一次「設定」（約 3 秒後）：多盯 4 秒再停，不然它留在前景，下一次跑會被當成使用者自己開的
  await sleep(4000);
  stopPopups();
  try { host.stdin.write('quit\n'); } catch { /* 已經關了 */ }
  await sleep(500);
  host.kill();
  process.exit(code);
};

while (!ready) await sleep(100);
// NVDA 啟動時 Windows 會開「設定 > 協助工具」搶焦點：啟動前先叫 reader-popups 盯著（本來就開著的不動）
stopPopups = await watchReaderPopups();
await nvda.start();
await sleep(3000);
for (let i = 0; i < 6 && !active; i++) { host.stdin.write('start\n'); await sleep(900); }
host.stdin.write('start\n');
await sleep(1500);
if (!active) await stop(3, 'the window did not get the foreground (click it and run again)');

const heard = new Map();
await nvda.clearSpokenPhraseLog();
for (let i = 0; i < cases.length * (walk ? 12 : 3); i++) {
  if (!active) await stop(4, `the window lost the foreground after ${heard.size} case(s); stopped pressing keys`);
  const before = (await nvda.spokenPhraseLog()).length;
  // capture: true 才會等全部念完；預設只拿第一句，清單項目的名字在第二句
  await nvda.press('Tab', { capture: true });
  if (!active) await stop(4, `the window lost the foreground after ${heard.size} case(s); stopped pressing keys`);
  const said = (await nvda.spokenPhraseLog()).slice(before).join(' | ');
  if (focus?.at === 'end') break;
  if (focus && focus.at !== '-1') {
    const list = heard.get(focus.at) ?? [];
    const again = list.some(h => h.name === focus.name);
    list.push({ type: focus.type, name: focus.name, said });
    heard.set(focus.at, list);
    // ToolBar、DataGrid 的 Tab 會在裡面繞圈：跳到下一案
    const done = walk ? again || list.length >= 20 : list.length >= 3;
    if (done && Number(focus.at) + 1 >= cases.length) break;
    if (done) { host.stdin.write(`goto ${Number(focus.at) + 1}` + String.fromCharCode(10)); await sleep(1500); await nvda.clearSpokenPhraseLog(); }
  }
}
const result = cases.map((c, i) => ({ ...c, heard: heard.get(String(i)) ?? [] }));
fs.writeFileSync(out, JSON.stringify({ nvda: String(await nvda.version), language: lang ?? 'system', cases: result }, null, 1) + '\n');
for (const r of result) console.log(`${r.title.padEnd(34)} ${r.tool.padEnd(18)} ${r.heard.map(h => `${walk ? h.name : h.type}: ${h.said}`).join('  ||  ') || '(no tab stop)'}`);
await stop(0);
