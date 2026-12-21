// Serve a folder holding kcA.html, kcA_route.json and node_modules/three (0.171), and render its views.
// Usage: copy this folder next to node_modules/three, set ROOT, then: node kcA_run.js kcA_job.json
const http = require('http'), fs = require('fs'), path = require('path');
const { chromium } = require('playwright');
const ROOT = process.env.KCA_ROOT || '/tmp/viewer';
const types = { '.html': 'text/html', '.js': 'text/javascript', '.json': 'application/json' };
const server = http.createServer((req, res) => {
  const p = path.join(ROOT, decodeURIComponent(req.url.split('?')[0]));
  if (!p.startsWith(ROOT) || !fs.existsSync(p) || fs.statSync(p).isDirectory()) { res.writeHead(404); return res.end(); }
  res.writeHead(200, { 'Content-Type': types[path.extname(p)] || 'application/octet-stream' }); fs.createReadStream(p).pipe(res);
});
(async () => {
  await new Promise(r => server.listen(0, r)); const PORT = server.address().port;
  const job = JSON.parse(fs.readFileSync(process.argv[2], 'utf8'));
  const browser = await chromium.launch({ args: ['--use-angle=swiftshader', '--enable-unsafe-swiftshader', '--ignore-gpu-blocklist'] });
  const page = await browser.newPage({ viewport: { width: job.w, height: job.h }, deviceScaleFactor: job.dpr || 1 });
  page.on('console', m => console.log('page:', m.text())); page.on('pageerror', e => console.log('pageerror:', e.message));
  await page.goto('http://localhost:' + PORT + '/kcA.html'); await page.waitForFunction(() => window.ready === true);
  const t0 = Date.now(); console.log(JSON.stringify(await page.evaluate(o => window.init(o), { w: job.w, h: job.h, dpr: job.dpr || 1, exposure: job.exposure })), Date.now() - t0, 'ms');
  fs.mkdirSync(job.out, { recursive: true });
  for (const s of job.shots) {
    const t = Date.now();
    const r = await page.evaluate(([k, o]) => k === 'game' ? window.game(o) : { url: window.view(o) }, [s.kind || 'view', s]);
    fs.writeFileSync(path.join(job.out, s.name + '.jpg'), Buffer.from(r.url.split(',')[1], 'base64'));
    console.log(s.name, r.at ? r.at.map(v => v.toFixed(1)).join(',') : '', r.back ? 'back ' + r.back.toFixed(1) : '', (Date.now() - t) + 'ms');
  }
  await browser.close(); server.close();
})().catch(e => { console.error(e); process.exit(1); });
