// node Tools/serve-unity-web.mjs <build-folder> [port] [--qr]
// To enable --qr, first run npm ci --prefix Tools.
// Local development server; Unity's Temp cleanup does not remove this script.
import http from 'node:http';
import path from 'node:path';
import fs from 'node:fs';
import { pipeline } from 'node:stream';
import { createBrotliDecompress, createGzip } from 'node:zlib';

const args = process.argv.slice(2);
const [buildFolder, requestedPort] = args.filter((arg) => arg !== '--qr');
const root = path.resolve(buildFolder || 'Bulids/NetworkHuntTest');
const port = Number(requestedPort || 8080);
if (!fs.existsSync(path.join(root, 'index.html'))) throw new Error('Build index.html not found: ' + root);
const booth = args.includes('--qr') ? await import('./booth-qr.mjs').catch((error) => {
  if (error.code === 'ERR_MODULE_NOT_FOUND' && error.message.includes('qrcode-generator')) {
    throw new Error('Install the QR dependency first: npm ci --prefix Tools', { cause: error });
  }
  throw error;
}) : null;
const types = { '.html': 'text/html; charset=utf-8', '.js': 'application/javascript', '.wasm': 'application/wasm', '.css': 'text/css', '.png': 'image/png', '.json': 'application/json', '.ico': 'image/x-icon' };
http.createServer((req, res) => {
  if (!['GET', 'HEAD'].includes(req.method)) { res.writeHead(405).end(); return; }
  let file;
  try {
    let pathname = decodeURIComponent(new URL(req.url, 'http://local').pathname);
    if (booth && pathname === booth.boothPath) {
      booth.serveBoothPage(req, res);
      return;
    }
    if (pathname.endsWith('/')) pathname += 'index.html';
    file = path.resolve(root, '.' + pathname);
    if (!file.startsWith(root + path.sep) || !fs.statSync(file).isFile()) throw new Error();
    if (!fs.realpathSync(file).startsWith(fs.realpathSync(root) + path.sep)) throw new Error();
  } catch { res.writeHead(404).end('Not found'); return; }
  const brotli = file.endsWith('.br');
  const logical = file.replace(/\.(br|gz)$/, '');
  res.setHeader('Content-Type', types[path.extname(logical)] || 'application/octet-stream');
  res.setHeader('Cache-Control', 'no-store');
  const gzip = brotli && /\bgzip\b/.test(req.headers['accept-encoding'] || '');
  if (gzip || file.endsWith('.gz')) res.setHeader('Content-Encoding', 'gzip');
  if (req.method === 'HEAD') { res.end(); return; }
  const streams = [fs.createReadStream(file)];
  // Safari local HTTP: decompress Brotli, optionally re-encode as gzip.
  if (brotli) streams.push(createBrotliDecompress());
  if (gzip) streams.push(createGzip());
  streams.push(res);
  pipeline(...streams, error => { if (error) console.error(error.message); });
}).listen(port, '0.0.0.0', function () {
  const actualPort = this.address().port;
  console.log(`Serving ${root} on port ${actualPort}`);
  if (booth) console.log(`Booth QR on this PC: http://127.0.0.1:${actualPort}${booth.boothPath}`);
});
