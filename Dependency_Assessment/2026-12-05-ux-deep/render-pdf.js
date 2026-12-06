// Renders report-source.html to a Letter-size PDF with a running footer and page numbers,
// using the Edge already installed on this machine (no packages are installed).
const fs = require('fs');
const path = require('path');

const outDir = __dirname;
const htmlPath = path.join(outDir, 'report-source.html');
const pdfPath = path.join(outDir, 'Dependency_Update_and_Modernization_Report.pdf');
const port = 9333;

async function waitForTarget() {
  for (let i = 0; i < 60; i++) {
    try {
      const res = await fetch(`http://127.0.0.1:${port}/json`);
      const targets = await res.json();
      const page = targets.find((t) => t.type === 'page' && t.webSocketDebuggerUrl);
      if (page) return page;
    } catch {
      /* server not up yet */
    }
    await new Promise((r) => setTimeout(r, 250));
  }
  throw new Error('Edge did not expose a page target');
}

function rpc(ws, id, method, params) {
  return new Promise((resolve, reject) => {
    const onMessage = (event) => {
      const msg = JSON.parse(event.data);
      if (msg.id !== id) return;
      ws.removeEventListener('message', onMessage);
      if (msg.error) reject(new Error(`${method}: ${msg.error.message}`));
      else resolve(msg.result);
    };
    ws.addEventListener('message', onMessage);
    ws.send(JSON.stringify({ id, method, params }));
  });
}

(async () => {
  const target = await waitForTarget();
  const ws = new WebSocket(target.webSocketDebuggerUrl);
  await new Promise((resolve, reject) => {
    ws.addEventListener('open', resolve, { once: true });
    ws.addEventListener('error', reject, { once: true });
  });

  const url = 'file:///' + htmlPath.replace(/\\/g, '/');
  await rpc(ws, 1, 'Page.enable', {});
  await rpc(ws, 2, 'Page.navigate', { url });
  await new Promise((r) => setTimeout(r, 1500));

  const font = 'font-family:Segoe UI,Selawik,Arial,sans-serif;color:#5c6b7d;font-size:8px;';
  const footer =
    `<div style="${font}width:100%;padding:0 0.8in;display:flex;justify-content:space-between;align-items:center;">` +
    `<span>MTM_Waitlist &mdash; Usability and Accessibility Review &middot; 5 December 2026</span>` +
    `<span>Page <span class="pageNumber"></span> of <span class="totalPages"></span></span>` +
    `</div>`;

  const { data } = await rpc(ws, 3, 'Page.printToPDF', {
    printBackground: true,
    paperWidth: 8.5,
    paperHeight: 11,
    marginTop: 0.7,
    marginBottom: 0.8,
    marginLeft: 0.8,
    marginRight: 0.8,
    displayHeaderFooter: true,
    headerTemplate: '<span></span>',
    footerTemplate: footer,
    preferCSSPageSize: false,
  });

  fs.writeFileSync(pdfPath, Buffer.from(data, 'base64'));
  console.log('written:', pdfPath, fs.statSync(pdfPath).size, 'bytes');

  // Close the browser this script drove, so no headless Edge is left behind.
  try {
    await rpc(ws, 4, 'Browser.close', {});
  } catch {
    /* the socket usually drops as the browser exits; that is the expected path */
  }
  ws.close();
})().catch(async (error) => {
  console.error('FAILED:', error.message);
  process.exit(1);
});
