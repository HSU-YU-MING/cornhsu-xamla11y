// 語料裡「資源標記寫成子元素」的五種意思各有幾筆。
//
//   node scripts/corpus-markup-shape.mjs [語料資料夾]      預設 ~/.xamla11y-corpus
//
// 為什麼要這支：產出端（prototype/UiaOracle/LookupCapture.cs）只讀 attribute 的值，所以
// `<Button.Background><StaticResource ResourceKey="Foo"/></Button.Background>` 的鍵整個漏掉。
// 要決定「要不要去解析那種寫法」，得先知道真的有人怎麼寫 —— 憲法第 3 條：規則來自實查，
// 樣本要含非作者的專案。
//
// ⚠ 這支回答的是「有沒有人這樣寫、寫成什麼意思」，不是「解析得對不對」。
//   五種意思裡只有前兩種是「這個控制項的一次屬性查找」；`.Resources` 裡的是資源**定義**，
//   把定義算成查找是算錯種類。所以分類本身就是結論的一部分，不要把五類加起來當一個數字用。
//
// ⚠ 用正則掃原始碼，不用 XML parser：語料裡有設計時命名空間、x:Bind、半成品檔案，
//   一支 parser 遇到一個壞檔就整個專案掛掉。誤算的方向是**多算**（所以註解先挖掉，
//   而且每一類都印得出每一筆，可以逐筆回頭看原始碼）。
import { readdirSync, readFileSync, statSync } from 'node:fs';
import { join } from 'node:path';
import { homedir } from 'node:os';

const corpus = process.argv[2] ?? process.env.XAMLA11Y_CORPUS ?? join(homedir(), '.xamla11y-corpus');

// 前綴已經被 LocalName 去掉，所以 ui:StaticResource 也算。
const RES = /^<(?:[A-Za-z_][\w.]*:)?(?:Static|Dynamic|Theme)Resource(?:Extension)?\b([^>]*)>/;
const PROP_OPEN = /<([A-Za-z_][\w]*)\.([A-Za-z_][\w]*(?:\.[A-Za-z_][\w]*)*)(\s[^>]*?)?>/g;
const COLLECTION = /^(Children|Items|Inlines|Blocks|Triggers|ColumnDefinitions|RowDefinitions|GradientStops|Columns|Effects|Transforms)$/;

const KINDS = {
  property: '控制項自己的屬性        ← 一次真的查找',
  setter: '樣式 Setter 的值        ← 一次真的查找',
  definition: '資源定義（別名）        ← 不是查找',
  collection: '往集合裡塞元素',
  keyframe: '動畫關鍵影格的值',
};

function xamlFiles(dir, out = []) {
  let entries;
  try { entries = readdirSync(dir, { withFileTypes: true }); } catch { return out; }
  for (const e of entries) {
    if (e.name === '.git' || e.name === 'obj' || e.name === 'bin') continue;
    const p = join(dir, e.name);
    if (e.isDirectory()) xamlFiles(p, out);
    else if (/\.x?aml$/i.test(e.name)) out.push(p);
  }
  return out;
}

const hits = Object.fromEntries(Object.keys(KINDS).map(k => [k, []]));
let files = 0, setterValueBlocks = 0;
let projects;
try {
  projects = readdirSync(corpus).filter(n => { try { return statSync(join(corpus, n)).isDirectory(); } catch { return false; } });
} catch {
  console.error(`no corpus at ${corpus} — run scripts/corpus-fetch.sh first`);
  process.exit(2);
}
if (projects.length === 0) { console.error(`${corpus} is empty — run scripts/corpus-fetch.sh first`); process.exit(2); }

for (const project of projects) {
  for (const file of xamlFiles(join(corpus, project))) {
    let text;
    try { text = readFileSync(file, 'utf8'); } catch { continue; }
    files++;
    // 註解挖成空白（不是刪掉）：行號要留得住，才能逐筆回頭看原始碼。
    const clean = text.replace(/<!--[\s\S]*?-->/g, m => m.replace(/[^\n]/g, ' '));
    setterValueBlocks += (clean.match(/<Setter\.Value>/g) ?? []).length;
    PROP_OPEN.lastIndex = 0;
    let m;
    while ((m = PROP_OPEN.exec(clean)) !== null) {
      const [whole, owner, prop] = m;
      if (whole.endsWith('/>')) continue;
      const rest = clean.slice(m.index + whole.length);
      const next = /<[A-Za-z_]/.exec(rest);
      // 「直接子元素」才算：往下遞迴會把別人控制項的鍵算到這個屬性頭上。
      if (!next || !/^\s*$/.test(rest.slice(0, next.index))) continue;
      const tag = RES.exec(rest.slice(next.index));
      if (!tag) continue;
      const kind = owner === 'Setter' && prop === 'Value' ? 'setter'
        : prop === 'Resources' ? 'definition'
          : /KeyFrame$/.test(owner) || owner.endsWith('Animation') ? 'keyframe'
            : COLLECTION.test(prop) ? 'collection'
              : 'property';
      hits[kind].push({
        project,
        where: file.slice(corpus.length + project.length + 2) + ':' + (clean.slice(0, m.index).split('\n').length),
        shape: `<${owner}.${prop}>`,
        attrs: (tag[1] ?? '').trim(),
      });
    }
  }
}

console.log(`${projects.length} project(s), ${files} XAML file(s), ${setterValueBlocks} <Setter.Value> block(s)\n`);
for (const [kind, label] of Object.entries(KINDS)) {
  const h = hits[kind];
  console.log(`${label.padEnd(26)} ${String(h.length).padStart(4)} hit(s) / ${new Set(h.map(x => x.project)).size} project(s)`);
}
console.log('');
for (const [kind, label] of Object.entries(KINDS)) {
  if (hits[kind].length === 0) continue;
  console.log(`--- ${label} ---`);
  for (const h of hits[kind]) console.log(`  ${h.project}/${h.where}  ${h.shape}  ${h.attrs}`);
}
