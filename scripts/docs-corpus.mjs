// docs/verification.md 與 docs/驗證.md 的語料表：從 corpus-run.sh 的輸出重貼。
//
//   node scripts/docs-corpus.mjs <輸出目錄>            # 比對，不一致 exit 1
//   node scripts/docs-corpus.mjs <輸出目錄> --update   # 重貼
//   報告少一份（或讀不懂）就 exit 2，點名是哪幾份；作者的三個 App 要跑 corpus-run.sh 時設 XAMLA11Y_APPS。
import fs from 'node:fs';
import path from 'node:path';

const [dir, update] = process.argv.slice(2);
if (!dir || (update && update !== '--update')) {
  console.error('usage: node scripts/docs-corpus.mjs <output dir> [--update]');
  process.exit(2);
}
// [JSON 檔名, 顯示名稱, 種類]
const ROWS = [
  ['Cornea', 'Cornea', 'own'], ['Kindling', 'Kindling', 'own'], ['QuillNest', 'QuillNest', 'own'],
  ['a11yinsights', 'Accessibility Insights', ''], ['bettergi', 'BetterGI', ''], ['bloxstrap', 'Bloxstrap', ''], ['dngrep', 'dnGrep', ''], ['dnspy', 'dnSpy', ''],
  ['dopamine', 'Dopamine', ''], ['eartrumpet', 'EarTrumpet', ''], ['flowlauncher', 'Flow.Launcher', ''], ['geekdesk', 'GeekDesk', ''], ['handbrake', 'HandBrake', ''],
  ['maa', 'MAA', ''], ['networkmanager', 'NETworkManager', ''], ['nugetpe', 'NuGet Package Explorer', ''], ['playnite', 'Playnite', ''], ['quicklook', 'QuickLook', ''],
  ['screentogif', 'ScreenToGif', ''], ['snoop', 'Snoop', ''], ['synctrayzor', 'SyncTrayzor', ''], ['textgrab', 'Text-Grab', ''], ['twitchdownloader', 'TwitchDownloader', ''],
  ['v2rayn', 'v2rayN', ''], ['visualhft', 'VisualHFT', ''], ['wpfsamples', 'WPF-Samples (Microsoft)', ''],
  ['avalondock', 'AvalonDock', 'lib'], ['fluentribbon', 'Fluent.Ribbon', 'lib'], ['handycontrol', 'HandyControl', 'lib'], ['mahapps', 'MahApps.Metro', 'lib'],
  ['materialdesign', 'MaterialDesignInXaml', 'lib'], ['modernwpf', 'ModernWpf', 'lib'], ['wpfui', 'WPF-UI', 'lib'],
];
const LABEL = { en: { own: ' (maintainer app)', lib: ' (library)', '': '' }, zh: { own: ' (作者的 App)', lib: ' (控制項庫)', '': '' } };

// 先把每一份報告讀進來。少一份就停在這裡、點名是哪幾份（exit 2 = 跑不起來），
// 不要讓 readFileSync 丟一串堆疊 —— 那看起來像判定結果，其實是語料沒跑完。
const summaries = new Map(), missing = [];
for (const [file, , kind] of ROWS) {
  const at = path.join(dir, file + '.json');
  try {
    const s = JSON.parse(fs.readFileSync(at, 'utf8')).summary;
    if (!s?.counts || typeof s.resolution !== 'number') throw new Error('no summary.counts / summary.resolution');
    summaries.set(file, s);
  } catch (e) {
    missing.push(`  ${file}.json${kind === 'own' ? ' (maintainer app: set XAMLA11Y_APPS when running corpus-run.sh)' : ''}: ${e.code === 'ENOENT' ? 'not found' : e.message}`);
  }
}
if (missing.length) {
  console.error(`cannot compare: ${missing.length} of ${ROWS.length} report(s) in ${dir} are missing or unreadable`);
  for (const m of missing) console.error(m);
  process.exit(2);
}

const rows = lang => ROWS.map(([file, name, kind]) => {
  const s = summaries.get(file), c = s.counts;
  const cells = [s.files, `**${s.resolution.toFixed(1)}%**`, c['missing-name'] + c['text-not-in-name'] + c['meaningless-name'], c['input-no-name'], c['focus-not-visible'], c['mouse-only'], c['not-in-tab-order'] + c['small-target'], c['list-no-name'] + c['widget-no-name'], c['item-type-name'] + c['silent-tab-stop']];
  return `| ${name}${LABEL[lang][kind]} | ${cells.join(' | ')} |`;
});

let stale = 0;
for (const [file, lang, header] of [['docs/verification.md', 'en', '| project | XAML files |'], ['docs/驗證.md', 'zh', '| 專案 | XAML 檔 |']]) {
  const text = fs.readFileSync(file, 'utf8');
  const eol = text.includes('\r\n') ? '\r\n' : '\n';
  const lines = text.split(/\r?\n/);
  const at = lines.findIndex(l => l.startsWith(header));
  if (at < 0) throw new Error(`${file}: table not found`);
  let end = at + 2;
  while (lines[end]?.startsWith('|')) end++;
  const next = [...lines.slice(0, at + 2), ...rows(lang), ...lines.slice(end)].join(eol);
  if (next === text) continue;
  stale++;
  if (update) fs.writeFileSync(file, next); else console.log(`${file}: the corpus table is out of date`);
}
process.exit(stale && !update ? 1 : 0);
