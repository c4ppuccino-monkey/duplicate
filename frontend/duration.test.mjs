import test from 'node:test';
import assert from 'node:assert/strict';
import { formatDuration } from './src/duration.mjs';

test('short scans display milliseconds or fractional seconds', () => {
  assert.equal(formatDuration(0.2), '<1 ms');
  assert.equal(formatDuration(315.4), '315 ms');
  assert.equal(formatDuration(1250), '1.25 s');
});

test('rounding carries into minutes and hours', () => {
  assert.equal(formatDuration(59999.8), '1 min 0 s');
  assert.equal(formatDuration(75400), '1 min 15.4 s');
  assert.equal(formatDuration(3661000), '1 h 1 min 1 s');
});
