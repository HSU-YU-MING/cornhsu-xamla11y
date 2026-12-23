// 用法：node compare.cjs ../AvaloniaOracle/facts/avalonia-names.txt facts/avalonia-mac-ax.txt
// 左邊是 AutomationPeer 那一層（macprobe 在 Mac 真視窗上印的跟凍結表逐列相同，所以直接拿凍結表），右邊是 MacAX 讀到的 AX。
// 印：Avalonia 類型 → AX 角色的對照、名稱落在哪一格（AXTitle／都沒有），以及名稱或「能不能用鍵盤到」對不上的每一支。
// ⚠ 靜態文字（AXStaticText）的字在 AXValue，不在 AXTitle —— 那是 macOS 的慣例，這支會把那 4 支列成 DIFF，不是橋接改了名稱。
const fs=require('fs');
const peers=fs.readFileSync(process.argv[2],'utf8').split(/\r?\n/), ax=fs.readFileSync(process.argv[3],'utf8').split(/\r?\n/);
const P={}; for(const l of peers){const f=l.split('|'); if(f[0]==='name'){P[f[1]]={type:f[2],name:f[3]};} if(f[0]==='view'&&P[f[1]]){P[f[1]].focus=f[3].split('=')[1];P[f[1]].ctrl=f[2].split('=')[1];}}
const A={}; for(const l of ax){const f=l.split('|'); if(f[0]!=='ax')continue; const o={role:f[3],sub:f[4]}; for(const kv of f.slice(5)){const i=kv.indexOf('=');o[kv.slice(0,i)]=kv.slice(i+1);} (A[f[1]]??=[]).push(o);}
const roles={}, rows=[];
for(const id of Object.keys(P)){
  const p=P[id], a=A[id];
  if(!a){rows.push(`MISSING ${id} peer=${p.type}|${p.name}|ctrl=${p.ctrl}`);continue;}
  if(a.length>1) rows.push(`DUP ${id} x${a.length}`);
  const x=a[0]; const k=`${p.type} -> ${x.role}/${x.sub}`; roles[k]=(roles[k]||0)+1;
  const axName = x.title!=='-'?x.title:(x.desc!=='-'?x.desc:'-');
  const where = x.title!=='-'&&x.desc!=='-'?'both':(x.title!=='-'?'title':(x.desc!=='-'?'desc':'none'));
  const focusMatch = (p.focus==='True')===(x.focusable==='true');
  if(axName!==p.name || !focusMatch) rows.push(`DIFF ${id}: peer ${p.type} "${p.name}" focus=${p.focus} | ax ${x.role}/${x.sub} title=${x.title} desc=${x.desc} value=${x.value} ph=${x.ph} titleui=${x.titleui} focusable=${x.focusable}`);
  (roles['@'+where] = (roles['@'+where]||0)+1);
}
console.log(Object.entries(roles).sort().map(([k,v])=>`${v}\t${k}`).join('\n')); console.log('---'); console.log(rows.join('\n'));
