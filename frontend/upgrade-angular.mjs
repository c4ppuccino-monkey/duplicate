// One-time dependency upgrade. Resolve a fresh lockfile before touching the app.
import { execFileSync } from 'node:child_process';
import { copyFileSync, mkdirSync, mkdtempSync, readFileSync, writeFileSync } from 'node:fs';
import { fileURLToPath } from 'node:url';
import { join } from 'node:path';

const [major, minor] = process.versions.node.split('.').map(Number);
if (!(major === 22 && minor >= 12) && major !== 24) {
  console.error('Use Node 22.12+ within the 22.x line or Node 24 for this upgrade.');
  process.exit(1);
}

const app = fileURLToPath(new URL('.', import.meta.url));
const manifest = JSON.parse(readFileSync(join(app, 'package.json'), 'utf8'));
for (const deps of [manifest.dependencies, manifest.devDependencies]) {
  for (const name of Object.keys(deps)) {
    if (name.startsWith('@angular/')) deps[name] = '^21.0.0';
  }
}
manifest.dependencies['zone.js'] = '~0.15.1';
manifest.devDependencies.typescript = '~5.9.3';

const temp = join(app, '..', '.build');
mkdirSync(temp, {recursive: true});
const stage = mkdtempSync(join(temp, 'angular-'));
writeFileSync(join(stage, 'package.json'), JSON.stringify(manifest, null, 2) + '\n');
execFileSync('npm', ['install', '--package-lock-only', '--ignore-scripts', '--no-audit'],
  {cwd: stage, stdio: 'inherit'});
for (const file of ['package.json', 'package-lock.json']) {
  copyFileSync(join(stage, file), join(app, file));
}
execFileSync('npm', ['ci', '--ignore-scripts'], {cwd: app, stdio: 'inherit'});
