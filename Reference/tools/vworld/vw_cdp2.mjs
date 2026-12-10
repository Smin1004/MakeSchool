// Drive VWorld 3D (map.vworld.kr) in headless Edge via CDP and run a measurement payload. Output kept in scratch only.
// usage: node vw_cdp2.mjs <out.json> <payload.js>
import { spawn } from 'node:child_process';
import { writeFileSync, readFileSync, mkdtempSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { join } from 'node:path';

const out = process.argv[2];
const payload = readFileSync(process.argv[3], 'utf-8');
const PORT = 9333;
const prof = mkdtempSync(join(tmpdir(), 'vwprof-'));
const edge = spawn('C:/Program Files (x86)/Microsoft/Edge/Application/msedge.exe', [
  '--headless=new', `--remote-debugging-port=${PORT}`, `--user-data-dir=${prof}`, '--window-size=1280,900',
  '--use-angle=swiftshader', '--enable-unsafe-swiftshader', '--ignore-gpu-blocklist', 'about:blank'], { stdio: 'ignore' });
const sleep = ms => new Promise(r => setTimeout(r, ms));
let pages;
for (let i = 0; i < 40; i++) { try { pages = await (await fetch(`http://127.0.0.1:${PORT}/json`)).json(); if (pages.length) break; } catch { } await sleep(500); }
const page = pages.find(p => p.type === 'page');
const ws = new WebSocket(page.webSocketDebuggerUrl);
await new Promise(r => ws.addEventListener('open', r));
let id = 0; const pend = new Map();
ws.addEventListener('message', ev => { const m = JSON.parse(ev.data); if (m.id && pend.has(m.id)) { pend.get(m.id)(m); pend.delete(m.id); } });
const send = (method, params = {}) => new Promise(r => { const i = ++id; pend.set(i, r); ws.send(JSON.stringify({ id: i, method, params })); });
const evalp = async (expr, timeout = 3600000) => {
  const r = await send('Runtime.evaluate', { expression: expr, awaitPromise: true, returnByValue: true, timeout });
  if (r.result?.exceptionDetails) throw new Error(JSON.stringify(r.result.exceptionDetails).slice(0, 500));
  return r.result?.result?.value;
};
const code = `(async()=>{
 const sleep=ms=>new Promise(r=>setTimeout(r,ms));
 for(let i=0;i<180 && !(window.ws3d&&ws3d.viewer&&ws3d.viewer.scene&&window.Cesium);i++) await sleep(1000);
 if(!(window.ws3d&&ws3d.viewer)) return {err:'no viewer'};
 await sleep(8000);
 const C=Cesium, v=ws3d.viewer;
 v.camera.setView({destination:C.Cartesian3.fromDegrees(127.09762,37.5866,900),orientation:{heading:0,pitch:C.Math.toRadians(-90),roll:0}});
 await sleep(10000);
 const ts=[];
 for(let i=0;i<v.scene.primitives.length;i++){const p=v.scene.primitives.get(i); const u=String((p&&p.resource&&p.resource.url)||''); if(u){ if(u.includes('TG9ENA')) p.show=true; else p.show=false; ts.push(u.slice(-40)+' show='+p.show);} }
 await sleep(15000);
 const chk=(await v.scene.sampleHeightMostDetailed([C.Cartographic.fromDegrees(127.0976238+1.645/88323.1143,37.5866911+80.485/110988.6703)]))[0].height;
 if(!(chk<45)) return {retry:true, chk};
 ${payload}
})()`;
await send('Page.enable');
for (let attempt = 1; attempt <= 4; attempt++) {
  await send('Page.navigate', { url: 'https://map.vworld.kr/map/dtkmap.do' });
  await sleep(3000);
  try {
    const res = await evalp(code);
    const bad = !res || res.retry || res.err || (res.val1 && !(res.val1[0] < 45));
    console.log('attempt', attempt, bad ? 'bad' : 'ok', JSON.stringify(res).slice(0, 200));
    if (!bad) { writeFileSync(out, JSON.stringify(res)); break; }
  } catch (e) { console.log('fail', attempt, e.message); }
}
ws.close(); edge.kill();
process.exit(0);
