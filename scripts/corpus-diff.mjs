// 兩次 corpus-run.sh 的輸出差在哪：消失的、多出來的 finding（每一類印幾筆），
// 以及可解析率的兩個分量、退出碼、跑掉的專案。
//
//   node scripts/corpus-diff.mjs <前> <後> [每類幾筆]
//
// 退出碼照 diff 的規矩：0 = 兩輪一樣，1 = 有差異，2 = 跑不起來（目錄給錯、報告讀不了）。
// ⚠ 開發中前後各跑一次本來就會有差異，所以 1 不是「壞掉」—— 它是「有東西變了，去看」。
//   以前不管印了什麼都回 0，於是這支腳本沒辦法被任何東西接住（XamlKeys 的 corpus-compare.mjs 是 1）。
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
//      接住那一種的是下面那一段「每一項檢查」，2026-12-16 補的。
// ⚠ 退出碼從 JSON 的 exitCode 讀，不另外存檔 —— 那個欄位本來就在報告裡（JsonReport.cs）。
//   退出碼 2 不在那裡（那時候根本寫不出 JSON），由下面的「少了／多了專案」接住。
import fs from 'node:fs';
import path from 'node:path';

const [before, after, limit = '12'] = process.argv.slice(2);
if (!before || !after) { console.error('用法：node scripts/corpus-diff.mjs <前> <後> [每類幾筆]'); process.exit(2); }
for (const d of [before, after]) if (!fs.existsSync(d)) { console.error(`讀不到 ${d}`); process.exit(2); }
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
let findingKinds = 0;
for (const [title, changes] of [['gone', group(A.findings, B.findings)], ['added', group(B.findings, A.findings)]])
  for (const [kind, list] of changes) {
    findingKinds++;
    console.log(`${title} ${kind} ${list.length}`);
    for (const l of list.slice(0, Number(limit))) console.log('   ' + l.slice(0, 260));
  }

// 一邊有、另一邊沒有的專案。那一輪對它沒跑成功（退出碼 2、當掉、clone 失敗），
// 而兩邊都拿不到就沒得比 —— 不說的話它會從頭到尾不出現，看起來跟「沒有差異」一樣。
const moved = [];
for (const [title, from, other] of [['gone project', A.runs, B.runs], ['new project', B.runs, A.runs]])
  for (const n of from.keys()) if (!other.has(n)) moved.push(`${title} ${n}`);

const q = r => `${r.s.resolutionJudged}/${r.s.resolutionJudged + r.s.resolutionUnknown}`;
const perCheck = [];
// off 是布林，一起比：檢查被關掉的時候候選會歸零，那也要看得到。
const COUNTERS = ['off', 'candidates', 'pass', 'findings', 'suppressed', 'blocked', 'notJudged'];
const reasons = list => new Map((list ?? []).map(r => [r.reason, r.sites]));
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

  // 每一項檢查自己的計數器與理由。⚠ **這一段才是接住等量對調的那一道**：
  // GateJudged／GateBlocked 是把每一項 gate 檢查加總的，所以一項檢查少判 100 筆、另一項多判 100 筆的時候
  // 上面那兩個整數都不動；而 Verdict.Blocked 一筆 finding 都不發，新判出來的又多半是 pass，所以 finding 也不差。
  // ⚠ 比的是整數，不是每一項檢查自己的 resolution —— 那個值由 pass／findings／suppressed／blocked 算出來，
  //   整數不動它就不會動，所以比整數嚴格涵蓋它，不用另外比一次。
  // ⚠ notJudged 與 notJudgedReasons 也比：它們不在可解析率的分母裡（「靜態不可能知道」），
  //   所以那一整類移動在上面每一條都看不到 —— 這裡不比就沒有別的地方比了。
  // ⚠ 理由字串裡有掃描來的東西（型別名），所以同一條理由在不同專案長得不一樣 —— 那是對的，
  //   「這支工具看不到什麼」就住在那張表裡。
  const ac = new Map(a.s.checks.map(c => [c.check, c])), bc = new Map(b.s.checks.map(c => [c.check, c]));
  for (const k of new Set([...ac.keys(), ...bc.keys()])) {
    const x = ac.get(k), y = bc.get(k);
    if (!x || !y) { perCheck.push(`check ${x ? 'gone' : 'added'} ${n}/${k}`); continue; }
    const c = COUNTERS.filter(f => x[f] !== y[f]).map(f => `${f} ${x[f]} → ${y[f]}`);
    if (c.length) perCheck.push(`counters ${n}/${k}: ${c.join(', ')}`);
    for (const [tag, la, lb] of [['blocked', x.blockedReasons, y.blockedReasons], ['not-judged', x.notJudgedReasons, y.notJudgedReasons]]) {
      const ra = reasons(la), rb = reasons(lb), out = [];
      for (const [r, s] of ra) if (!rb.has(r)) out.push(`-"${r}" ${s}`); else if (rb.get(r) !== s) out.push(`"${r}" ${s} → ${rb.get(r)}`);
      for (const [r, s] of rb) if (!ra.has(r)) out.push(`+"${r}" ${s}`);
      if (out.length) perCheck.push(`${tag} reasons ${n}/${k}: ${out.slice(0, Number(limit)).join(', ')}${out.length > Number(limit) ? ` (+${out.length - Number(limit)} more)` : ''}`);
    }
  }
}
for (const l of perCheck) console.log(l);
// ⚠ 兩行分開印，而且各自說自己涵蓋什麼：只印一行 no change 的話，上面印了一堆 counters
//   的時候那句話會被讀成「什麼都沒變」。
console.log(`resolution and exit: ${moved.join(', ') || 'no change'}`);
console.log(`per-check counters and reasons: ${perCheck.length ? `${perCheck.length} line(s) above` : 'no change'}`);

// 三種差異任何一種有，就是 1 —— 跟 diff 一樣。三行各自說自己涵蓋什麼，退出碼管全部。
process.exit(findingKinds + moved.length + perCheck.length === 0 ? 0 : 1);
