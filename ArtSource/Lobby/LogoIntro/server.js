// Serves the repository to the logo page and saves the frames it posts.
//   node ArtSource/Lobby/LogoIntro/server.js [frames folder] [port] [reference frames folder]
// Open http://localhost:<port>/ArtSource/Lobby/LogoIntro/logo.html (?capture=1 posts every frame).
// Frames go to <system temp>/ChessFightLogoFrames unless a folder is given: 372 PNGs, about 100 MB,
// kept out of the repository. The reference folder (the old video's frames, f0001.png ...) is only
// for logo.html?cal=N.
const http = require('http'), fs = require('fs'), os = require('os'), path = require('path');
const root = path.resolve(__dirname, '../../..');
const out = path.resolve(process.argv[2] || path.join(os.tmpdir(), 'ChessFightLogoFrames'));
const port = +(process.argv[3] || 8123);
const ref = process.argv[4] ? path.resolve(process.argv[4]) : null;
fs.mkdirSync(out, { recursive: true });
const types = { '.html': 'text/html', '.js': 'text/javascript', '.ttf': 'font/ttf', '.png': 'image/png',
                '.jpg': 'image/jpeg', '.json': 'application/json', '.wav': 'audio/wav', '.mp4': 'video/mp4' };
http.createServer((req, res) => {
  const url = new URL(req.url, 'http://x');
  if (req.method === 'POST' && url.pathname === '/frame') {
    const n = String(+url.searchParams.get('n')).padStart(4, '0'), chunks = [];
    req.on('data', c => chunks.push(c));
    req.on('end', () => { fs.writeFileSync(path.join(out, 'f' + n + '.png'), Buffer.concat(chunks)); res.end('ok'); });
    return;
  }
  const file = url.pathname.startsWith('/out/') ? path.join(out, url.pathname.slice(5))
             : ref && url.pathname.startsWith('/ref/') ? path.join(ref, url.pathname.slice(5))
             : path.join(root, decodeURIComponent(url.pathname));
  if (!file.startsWith(root) && !file.startsWith(out) && !(ref && file.startsWith(ref))) { res.statusCode = 403; return res.end(); }
  fs.readFile(file, (err, data) => {
    if (err) { res.statusCode = 404; return res.end('missing'); }
    res.setHeader('Content-Type', types[path.extname(file)] || 'application/octet-stream');
    res.setHeader('Cache-Control', 'no-store');
    res.end(data);
  });
}).listen(port, () => console.log('logo server on ' + port + ', frames -> ' + out));
