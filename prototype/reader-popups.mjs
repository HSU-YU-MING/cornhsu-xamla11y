// 螢幕閱讀器一啟動，Windows 就會開「設定 > 協助工具」（NVDA）或「朗讀程式」首頁（Narrator）搶走前景，
// 驅動程式看到焦點跑掉就停手（exit 4、0 案）。這支在啟動閱讀器之前叫起 reader-popups.ps1 盯著，那兩種視窗一出現就關。
// 怎麼認、為什麼不看標題，寫在 reader-popups.ps1 的開頭。
import path from 'node:path';
import { spawn } from 'node:child_process';
import { fileURLToPath } from 'node:url';

const script = path.join(path.dirname(fileURLToPath(import.meta.url)), 'reader-popups.ps1');

// 等它看完已經開著的視窗（印 ready）才回來；之後才可以啟動閱讀器。回傳的函式停掉它（這個程序結束時它也會自己停）。
export async function watchReaderPopups() {
  const child = spawn('powershell', ['-NoProfile', '-ExecutionPolicy', 'Bypass', '-File', script, '-ParentPid', String(process.pid)],
    { stdio: ['ignore', 'pipe', 'inherit'] });
  child.stdout.setEncoding('utf8');
  await new Promise((resolve, reject) => {
    let buffer = '';
    const onData = d => {
      buffer += d;
      if (/^ready\r?$/m.test(buffer)) { child.stdout.off('data', onData); resolve(); }
    };
    child.stdout.on('data', onData);
    child.once('exit', code => reject(new Error(`reader-popups.ps1 exited with ${code} before it was ready`)));
  });
  child.stdout.on('data', d => process.stderr.write(d));
  return () => { try { child.kill(); } catch { /* 已經停了 */ } };
}
