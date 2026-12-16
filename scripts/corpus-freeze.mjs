// docs/corpus.tsv 的數字欄：從 corpus-run.sh 的輸出比對或重貼。
//
//   node scripts/corpus-freeze.mjs <輸出目錄>            # 比對，有漂移 exit 1
//   node scripts/corpus-freeze.mjs <輸出目錄> --update   # 重貼
//
// 為什麼在這裡凍，而不是把 docs/verification.md 那張表灌成 55 列：
//   那張表是給人讀的（併過的 finding 欄、顯示名稱、「作者的 App」這種標籤），33 列已經夠長；
//   而 corpus.tsv 本來就一個專案一列、機器讀的，55 列全在裡面。
//   2026-12-16 之前這個檔只有 name／repository／commit —— 也就是 55 個專案裡有 25 個
//   **一個數字都沒凍**，包含同一天為了證明 .axaml 讀得到才加的那六個 Avalonia 專案。
//   形狀跟 XamlKeys 的 docs/corpus.tsv 一樣（四支要站在同一個位子）。
//
// ⚠ name／repository／commit 是語料的**定義**（corpus-fetch.sh 照它抓），不是量出來的：
//   這支腳本一個字都不會改它們，只重貼後面六欄。
// ⚠ --update 只在**每一列都有報告**的時候才寫。少一個就拒寫並點名 ——
//   半套的一輪寫進表裡，下次比對就會拿半套當基準，而那看起來跟「沒有差異」一樣。
// ⚠ 退出碼：0 = 對得上，1 = 有漂移，2 = 跑不起來（表的標頭不對、報告讀不了、用法錯）。
import fs from 'node:fs';
import path from 'node:path';

const TSV = 'docs/corpus.tsv';
const KEYS = ['name', 'repository', 'commit'];                                   // 定義，不碰
const NUMS = ['files', 'findings', 'fail', 'gateJudged', 'gateUnknown', 'exit']; // 量出來的
const COLUMNS = [...KEYS, ...NUMS];

const [dir, update] = process.argv.slice(2);
if (!dir) { console.error('用法：node scripts/corpus-freeze.mjs <輸出目錄> [--update]'); process.exit(2); }
if (!fs.existsSync(dir)) { console.error(`讀不到 ${dir}`); process.exit(2); }
if (update && update !== '--update') { console.error(`不認得的參數 ${update}`); process.exit(2); }

const lines = fs.readFileSync(TSV, 'utf8').replace(/\n$/, '').split('\n');
const header = lines[0].split('\t');
// 標頭只認兩種：還沒凍數字的三欄，或凍好的九欄。對不上就停 —— 悄悄照舊欄位比，等於什麼都沒比。
const old3 = header.length === KEYS.length && header.every((h, i) => h === KEYS[i]);
const now9 = header.length === COLUMNS.length && header.every((h, i) => h === COLUMNS[i]);
if (!old3 && !now9) {
  console.error(`${TSV} 的標頭對不上\n  預期: ${COLUMNS.join('  ')}\n  拿到: ${header.join('  ')}`);
  process.exit(2);
}

const measure = name => {
  const f = path.join(dir, name + '.json');
  if (!fs.existsSync(f)) return null;
  const j = JSON.parse(fs.readFileSync(f, 'utf8')), s = j.summary;
  return {
    files: s.files,
    findings: j.findings.length,
    fail: j.findings.filter(x => x.severity === 'fail').length,
    gateJudged: s.resolutionJudged,
    gateUnknown: s.resolutionUnknown,
    exit: j.exitCode,
  };
};

const rows = lines.slice(1).map(l => l.split('\t'));
const seen = new Set(rows.map(r => r[0]));
const out = [COLUMNS.join('\t')];
let missing = [], drift = 0;

for (const r of rows) {
  const [name] = r, m = measure(name);
  if (!m) { missing.push(name); out.push(r.join('\t')); continue; }
  if (!update && now9) {
    const was = Object.fromEntries(NUMS.map((k, i) => [k, Number(r[KEYS.length + i])]));
    const bad = NUMS.filter(k => was[k] !== m[k]);
    if (bad.length) { console.log(`${name}: ${bad.map(k => `${k} ${was[k]} → ${m[k]}`).join(', ')}`); drift++; }
  }
  out.push([...r.slice(0, KEYS.length), ...NUMS.map(k => m[k])].join('\t'));
}

// 輸出目錄裡多出來、表上沒有的：作者的 App（XAMLA11Y_APPS）本來就會這樣，不是錯 —— 但要說一聲。
const extra = fs.readdirSync(dir).filter(f => f.endsWith('.json')).map(f => f.replace('.json', '')).filter(n => !seen.has(n));
if (extra.length) console.log(`表上沒有、這一輪有報告的：${extra.join('、')}（作者的 App 本來就不在語料表裡）`);

if (update) {
  if (missing.length) {
    console.error(`這一輪少了 ${missing.length} 份報告，拒絕重貼：${missing.join('、')}`);
    console.error('  半套的一輪寫進表裡，下次比對就會拿半套當基準。先補跑那幾個專案。');
    process.exit(2);
  }
  fs.writeFileSync(TSV, out.join('\n') + '\n');
  const sum = k => rows.reduce((a, r) => a + measure(r[0])[k], 0);
  console.log(`寫好 ${rows.length} 列 / XAML 檔 ${sum('files')} finding ${sum('findings')} fail ${sum('fail')}`);
  console.log(`  gate 判得出來 ${sum('gateJudged')} 卡住 ${sum('gateUnknown')}`);
  const exits = {};
  for (const r of rows) { const e = measure(r[0]).exit; exits[e] = (exits[e] ?? 0) + 1; }
  console.log(`  退出碼分佈: ${Object.entries(exits).map(([e, n]) => `exit ${e} × ${n}`).join('、')}`);
  process.exit(0);
}

if (old3) { console.error(`${TSV} 還沒有數字欄，先跑一次 --update`); process.exit(2); }
if (missing.length) console.log(`這一輪少了 ${missing.length} 份報告，那幾列沒比到：${missing.join('、')}`);
console.log(`${rows.length} 列：${drift} 列漂移、${missing.length} 列沒比到`);
process.exit(drift + missing.length === 0 ? 0 : 1);
