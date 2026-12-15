import { networkInterfaces } from 'node:os';
import createQrCode from 'qrcode-generator';

export const boothPath = '/__booth';

const escapeHtml = (value) => value.replace(/[&<>"']/g, (character) => ({
  '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;',
})[character]);

export function serveBoothPage(req, res) {
  if (!['127.0.0.1', '::1', '::ffff:127.0.0.1'].includes(req.socket.remoteAddress)) {
    res.writeHead(404).end();
    return;
  }

  const cards = Object.entries(networkInterfaces()).flatMap(([name, interfaces]) =>
    interfaces.filter(({ family, internal, address }) =>
      family === 'IPv4' && !internal && !address.startsWith('169.254.')
    ).map(({ address }) => {
      const url = `http://${address}:${req.socket.localPort}/`;
      const qr = createQrCode(0, 'M');
      qr.addData(url);
      qr.make();
      return `<section><h2>${escapeHtml(name)}</h2>
        <img src="${qr.createDataURL(8, 32)}" alt="${escapeHtml(name)} 게임 접속 QR">
        <a href="${url}">${url}</a></section>`;
    })
  );

  res.writeHead(200, {
    'Content-Type': 'text/html; charset=utf-8',
    'Cache-Control': 'no-store',
    'Content-Security-Policy': "default-src 'none'; img-src data:; style-src 'unsafe-inline'; frame-ancestors 'none'",
  });
  if (req.method === 'HEAD') {
    res.end();
    return;
  }

  res.end(`<!doctype html>
<html lang="ko">
<meta charset="utf-8">
<meta name="viewport" content="width=device-width, initial-scale=1">
<title>SEEK.exe 참가 안내</title>
<style>
  :root { color-scheme: dark; }
  body { margin: 0; background: #101513; color: #f4f8f3; font: 1.05rem/1.55 system-ui, sans-serif; }
  main { max-width: 66rem; margin: auto; padding: clamp(1.25rem, 4vw, 3rem); }
  h1 { margin: 0 0 1rem; font-size: clamp(2rem, 6vw, 4rem); line-height: 1.05; }
  .cards { display: grid; grid-template-columns: repeat(auto-fit, minmax(min(100%, 17rem), 1fr)); gap: 1rem; }
  section { border: 1px solid #425149; padding: 1rem; border-radius: 1rem; text-align: center; }
  h2 { margin-top: 0; font-size: 1.1rem; overflow-wrap: anywhere; }
  img { display: block; width: min(100%, 21rem); height: auto; margin: 0 auto 1rem; image-rendering: pixelated; }
  a { color: #d3f98d; overflow-wrap: anywhere; }
</style>
<main>
  <h1>SEEK.exe 참가</h1>
  <p>부스 PC와 같은 Wi-Fi에 연결하고 해당 네트워크의 QR을 스캔하세요.<br>게임이 열리면 방장 화면에 표시된 참가 코드를 입력하세요.</p>
  <div class="cards">${cards.join('') || '<p>연결된 IPv4 네트워크가 없어요. Wi-Fi 연결 후 이 페이지를 새로고침하세요.</p>'}</div>
</main>
</html>`);
}
