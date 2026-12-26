// 真的 NVDA 用 Tab 走過 macprobe 的 Avalonia 視窗（149 支探針），記下每一站焦點在哪一支、NVDA 念了什麼。
//
//   node prototype/AvaloniaWinBridge/nvda-avalonia.mjs <guidepup 的資料夾> <macprobe.exe> <winuia.exe> [輸出.json] [語言，如 en、zh_TW]
//
// guidepup 的資料夾：裝過 @guidepup/guidepup 的 node_modules（同 prototype/UiaOracle/nvda.mjs）。
// 焦點在哪一支由 winuia focus 問 UI Automation（最近的 P_ 祖先），不靠 NVDA 念的字猜。
// ⚠ 會出聲、會搶焦點；要互動桌面，不進 CI。每按一次 Tab 前後都確認焦點還在 macprobe 裡，跑出去就停手，不繼續按。
import fs from 'node:fs';
import os from 'node:os';
import path from 'node:path';
import { createRequire } from 'node:module';
import { spawn, execFileSync } from 'node:child_process';
import { watchReaderPopups } from '../reader-popups.mjs';

const [modules, probeExe, winuia, out = 'nvda-avalonia.json', lang] = process.argv.slice(2);
if (!modules || !probeExe || !winuia) { console.error('usage: nvda-avalonia.mjs <guidepup modules> <macprobe.exe> <winuia.exe> [out.json] [lang]'); process.exit(2); }
const cp = createRequire(import.meta.url)('node:child_process');
const spawned = cp.spawn;
if (lang) cp.spawn = (file, args, options) => spawned(file, /nvda.exe$/i.test(file) ? [...args, `--lang=${lang}`] : args, options);
const { nvda } = createRequire(path.join(path.resolve(modules), 'x.js'))('@guidepup/guidepup');
const sleep = ms => new Promise(r => setTimeout(r, ms));
const running = name => execFileSync('tasklist', ['/FI', `IMAGENAME eq ${name}`, '/NH'], { encoding: 'utf8' }).toLowerCase().includes(name.toLowerCase());
if (running('nvda.exe')) { console.error('NVDA is already running; close it first'); process.exit(2); }

const dir = fs.mkdtempSync(path.join(os.tmpdir(), 'nvda-avalonia-'));
const peers = path.join(dir, 'peers.txt');
const host = spawn(probeExe, [], { env: { ...process.env, MACPROBE_OUT: peers, AVALONIA_TELEMETRY_OPTOUT: '1' }, stdio: 'ignore' });
for (let i = 0; i < 120 && !fs.existsSync(peers + '.ready'); i++) await sleep(500);
if (!fs.existsSync(peers + '.ready')) { host.kill(); console.error('macprobe did not get ready'); process.exit(3); }
const pid = fs.readFileSync(peers + '.ready', 'utf8').trim();

const focus = () => {
  const [p, probe, own, type, name] = execFileSync(winuia, ['focus'], { encoding: 'utf8' }).trim().split('|');
  return { pid: p, probe, own, type, name };
};
const front = () => { try { execFileSync(winuia, ['front', pid], { stdio: 'ignore' }); } catch { /* 下一輪再試 */ } };
let nvdaUp = false;
let stopPopups = () => {};
const stop = async (code, why) => {
  if (why) console.error(why);
  if (nvdaUp) { try { await nvda.stop(); } catch { /* 沒起來就算了 */ } }
  // 關掉閱讀器時 Windows 會再開一次「設定」（約 3 秒後）：多盯 4 秒再停，不然它留在前景，下一次跑會被當成使用者自己開的
  await sleep(4000);
  stopPopups();
  fs.writeFileSync(peers + '.quit', '');
  await sleep(1500);
  try { host.kill(); } catch { /* 已經關了 */ }
  process.exit(code);
};

// NVDA 啟動時 Windows 會開「設定 > 協助工具」搶焦點：啟動前先叫 reader-popups 盯著（本來就開著的不動）
stopPopups = await watchReaderPopups();
await nvda.start();
nvdaUp = true;
await sleep(3000);
for (let i = 0; i < 6 && focus().pid !== pid; i++) { front(); await sleep(900); }
if (focus().pid !== pid) await stop(3, 'the probe window did not get the foreground (click it and run again)');

await nvda.clearSpokenPhraseLog();
const stops = [];
let first = null, repeat = 0, last = '';
for (let i = 0; i < 400; i++) {
  if (focus().pid !== pid) await stop(4, `focus left the probe window after ${stops.length} stop(s); stopped pressing keys`);
  const before = (await nvda.spokenPhraseLog()).length;
  // capture: true 才會等全部念完
  await nvda.press('Tab', { capture: true });
  const f = focus();
  if (f.pid !== pid) await stop(4, `focus left the probe window after ${stops.length} stop(s); stopped pressing keys`);
  const said = (await nvda.spokenPhraseLog()).slice(before).join(' | ');
  const key = `${f.probe}|${f.own}|${f.name}`;
  repeat = key === last ? repeat + 1 : 0;
  last = key;
  // 繞完一圈：回到第一站。不能用「這一站看過了」—— 月曆裡沒有 id 的日期鈕會撞名（上個月的 29 與這個月的 29）
  if (key === first && stops.length > 5) break;
  if (repeat >= 3) break; // Tab 卡在同一個地方
  first ??= key;
  stops.push({ probe: f.probe, own: f.own, type: f.type, name: f.name, said });
}
fs.writeFileSync(out, JSON.stringify({ lang: lang ?? 'default', pid: Number(pid), stops }, null, 1) + '\n');
console.log(`${stops.length} stop(s) -> ${out}`);
await stop(0);
