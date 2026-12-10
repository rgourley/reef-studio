// Builds the Windows screensaver, dist/ReefStudio.scr, with index.html packed inside.
// Uses the C# compiler that ships with Windows (.NET Framework 4), so there is nothing to install.
// Run `npm run build` first so index.html is current.
import { execFileSync } from 'node:child_process';
import fs from 'node:fs';
import path from 'node:path';

const root = path.resolve(path.dirname(new URL(import.meta.url).pathname.replace(/^\/([A-Za-z]:)/, '$1')), '..');
const csc = [
  'C:/Windows/Microsoft.NET/Framework64/v4.0.30319/csc.exe',
  'C:/Windows/Microsoft.NET/Framework/v4.0.30319/csc.exe',
].find(p => fs.existsSync(p));
if (!csc) { console.error('csc.exe (.NET Framework 4) not found: this build only runs on Windows.'); process.exit(1); }
fs.mkdirSync(path.join(root, 'dist'), { recursive: true });
const out = path.join(root, 'dist', 'ReefStudio.scr');
execFileSync(csc, [
  '/nologo', '/target:winexe', '/optimize+', `/out:${out}`,
  `/resource:${path.join(root, 'index.html')},reef.html`,
  '/r:System.Windows.Forms.dll', '/r:System.Drawing.dll', '/r:System.Management.dll',
  path.join(root, 'screensaver', 'windows', 'ReefSaver.cs'),
], { stdio: 'inherit' });
console.log(`wrote ${path.relative(root, out)}  ${(fs.statSync(out).size / 1024).toFixed(1)} KB`);
