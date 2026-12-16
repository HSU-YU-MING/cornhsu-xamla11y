// 兩次 corpus-run.sh 的輸出差在哪：消失的、多出來的 finding（每一類印幾筆），
// 以及可解析率的兩個分量、退出碼、跑掉的專案。
//
//   node scripts/corpus-diff.mjs <前> <後> [每類幾筆]
//
// ⚠ 比的是 resolutionJudged／resolutionUnknown 這兩個整數，不是 summary.resolution，
//   而且沒有容差。2026-12-16 量過才改的 —— 舊版是「|Δ resolution| > 0.4 才印」，兩個問題：
//   1. 那個百分比在 JSON 裡已經 Math.Round(x, 1)，容差套在捨入過的值上，要跨過的其實是
//      「捨入後差 >= 0.5」。wpfsamples（分母 2,964）實測搬 11、12、13 筆都印 no change，
//      第 14 筆才印 —— 按「0.4% 就會說」算只得到 11，少算兩筆。那個頻寬在 46 個有分母的
//      專案上合計 75 筆（卡住 → 判得出來）與 93 筆（判得出來 → 卡住）。
//   2. 兩個整數相等就是相等。容差要是為了浮點數，這裡沒有那個問題；要是為了「小移動不值得看」，
//      那正是會出事的那一類（XamlKeys #36 量到同一件事）。所以不是把 0.4 調小，是拿掉。
//   ⚠⚠ 這兩個整數看得到的是**淨**移動，等量對調還是看不到，不要以為補了這個就補完了：
//      GateJudged 與 GateBlocked 是把每一項 gate 檢查加總的，所以 205 筆「卡住 → 判得出來」
//      配 205 筆「判得出來 → 卡住」時兩個整數都不動；而 Verdict.Blocked 只加計數器跟一條理由、
//      一筆 finding 都不發（Finding.cs:81），新判出來的又是 pass，所以 finding 也不差。
//      2026-12-16 真的變異過：mahapps 每一項檢查的 pass 與 blocked 對調、blockedReasons 整個換掉、
//      summary.blocked 改成 99999，只要這兩個整數不動，印的就是 no change。
//      要接住那一種得比每一項檢查自己的 blocked／pass 與 blockedReasons —— 還沒做，見四件套工作清單。
// ⚠ 退出碼從 JSON 的 exitCode 讀，不另外存檔 —— 那個欄位本來就在報告裡（JsonReport.cs）。
//   退出碼 2 不在那裡（那時候根本寫不出 JSON），由下面的「少了／多了專案」接住。
import fs from 'node:fs';
import path from 'node:path';

const [before, after, limit = '12'] = process.argv.slice(2);
const load = dir => {
  const findings = new Map(), runs = new Map();
  for (const f of fs.readdirSync(dir).filter(f => f.endsWith('.json'))) {
    const name = f.replace('.json', ''), j = JSON.parse(fs.readFileSync(path.join(dir, f), 'utf8'));
    runs.set(name, { s: j.summary, exit: j.exitCode });
    for (const x of j.findings) findings.set(`${name} | ${x.file}:${x.line} | ${x.kind} | ${x.element}`, x);
  }
  return { findings, runs };
};
const A = load(before), B = load(after);
const group = (from, other) => {
  const out = new Map();
  for (const [k, x] of from) if (!other.has(k)) out.set(x.kind, [...(out.get(x.kind) ?? []), `${k}  ${x.message}`]);
  return out;
};
for (const [title, changes] of [['gone', group(A.findings, B.findings)], ['added', group(B.findings, A.findings)]])
  for (const [kind, list] of changes) {
    console.log(`${title} ${kind} ${list.length}`);
    for (const l of list.slice(0, Number(limit))) console.log('   ' + l.slice(0, 260));
  }

// 一邊有、另一邊沒有的專案。那一輪對它沒跑成功（退出碼 2、當掉、clone 失敗），
// 而兩邊都拿不到就沒得比 —— 不說的話它會從頭到尾不出現，看起來跟「沒有差異」一樣。
const moved = [];
for (const [title, from, other] of [['gone project', A.runs, B.runs], ['new project', B.runs, A.runs]])
  for (const n of from.keys()) if (!other.has(n)) moved.push(`${title} ${n}`);

const q = r => `${r.s.resolutionJudged}/${r.s.resolutionJudged + r.s.resolutionUnknown}`;
for (const [n, a] of A.runs) {
  const b = B.runs.get(n);
  if (!b) continue;
  if (a.exit !== b.exit) moved.push(`${n} exit ${a.exit} → ${b.exit}`);
  if (a.s.resolutionJudged !== b.s.resolutionJudged || a.s.resolutionUnknown !== b.s.resolutionUnknown)
    moved.push(`${n} ${q(a)} → ${q(b)} (${a.s.resolution} → ${b.s.resolution})`);
  // 百分比跟兩個分量對不上 = 報告自己矛盾（手改過，或 JsonReport 的捨入換了）。
  // 容差 0.0501 是為了不綁死捨入方向，不是為了放過移動。分母 0 的照 Finding.cs 另有規則（0 或 100），跳過。
  for (const [tag, r] of [['before', a], ['after', b]]) {
    const total = r.s.resolutionJudged + r.s.resolutionUnknown;
    if (total === 0) continue;
    const exact = 100 * r.s.resolutionJudged / total;
    if (Math.abs(exact - r.s.resolution) > 0.0501)
      moved.push(`${n} ${tag}: resolution ${r.s.resolution} does not match ${q(r)} (${exact.toFixed(1)})`);
  }
}
console.log(`resolution and exit: ${moved.join(', ') || 'no change'}`);
