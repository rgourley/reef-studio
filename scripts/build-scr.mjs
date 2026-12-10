// Builds the Windows screensaver, dist/ReefStudio.scr: one file with the reef page and WebView2 packed inside.
// Uses the C# compiler that ships with Windows (.NET Framework 4). The first build downloads Microsoft's
// WebView2 package (about 10 MB) from nuget.org into .cache/. Run `npm run build` first so index.html is current.
import { execFileSync } from 'node:child_process';
import fs from 'node:fs';
import path from 'node:path';

const WV2 = '1.0.4370.26';
const root = path.resolve(path.dirname(new URL(import.meta.url).pathname.replace(/^\/([A-Za-z]:)/, '$1')), '..');
const csc = [
  'C:/Windows/Microsoft.NET/Framework64/v4.0.30319/csc.exe',
  'C:/Windows/Microsoft.NET/Framework/v4.0.30319/csc.exe',
].find(p => fs.existsSync(p));
if (!csc) { console.error('csc.exe (.NET Framework 4) not found: this build only runs on Windows.'); process.exit(1); }

// WebView2 SDK: the two .NET libraries and the native loader
const pkg = path.join(root, '.cache', `webview2-${WV2}`);
if (!fs.existsSync(path.join(pkg, 'lib'))) {
  fs.mkdirSync(pkg, { recursive: true });
  const url = `https://api.nuget.org/v3-flatcontainer/microsoft.web.webview2/${WV2}/microsoft.web.webview2.${WV2}.nupkg`;
  console.log(`downloading WebView2 ${WV2} from nuget.org`);
  const res = await fetch(url);
  if (!res.ok) { console.error(`download failed: ${res.status}`); process.exit(1); }
  const zip = `${pkg}.zip`;
  fs.writeFileSync(zip, Buffer.from(await res.arrayBuffer()));
  execFileSync('powershell', ['-NoProfile', '-Command', `Expand-Archive -LiteralPath '${zip}' -DestinationPath '${pkg}' -Force`], { stdio: 'inherit' });
  fs.rmSync(zip);
}
const core = path.join(pkg, 'lib', 'net462', 'Microsoft.Web.WebView2.Core.dll');
const winforms = path.join(pkg, 'lib', 'net462', 'Microsoft.Web.WebView2.WinForms.dll');
const loader = path.join(pkg, 'runtimes', 'win-x64', 'native', 'WebView2Loader.dll');
for (const f of [core, winforms, loader]) if (!fs.existsSync(f)) { console.error(`missing ${f}`); process.exit(1); }

fs.mkdirSync(path.join(root, 'dist'), { recursive: true });
const out = path.join(root, 'dist', 'ReefStudio.scr');
execFileSync(csc, [
  '/nologo', '/target:winexe', '/platform:x64', '/optimize+', `/out:${out}`,
  `/resource:${path.join(root, 'index.html')},reef.html`,
  ...[core, winforms, loader].map(f => `/resource:${f},${path.basename(f)}`),
  '/r:System.Windows.Forms.dll', '/r:System.Drawing.dll', `/r:${core}`, `/r:${winforms}`,
  path.join(root, 'screensaver', 'windows', 'ReefSaver.cs'),
], { stdio: 'inherit' });
console.log(`wrote ${path.relative(root, out)}  ${(fs.statSync(out).size / 1024).toFixed(1)} KB`);
