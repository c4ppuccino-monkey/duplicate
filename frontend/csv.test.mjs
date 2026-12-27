import { test } from 'node:test';
import assert from 'node:assert/strict';
import { toCsv } from './src/csv.mjs';

function group(names, size = 3n) {
  return {
    sha256: 'a'.repeat(64), copyCount: names.length, sizeBytes: String(size),
    totalGroupBytes: String(size * BigInt(names.length)),
    redundantBytes: String(size * BigInt(names.length - 1)),
    copies: names.map(name => ({source: 'local', name, fullLocation: '/demo/' + name}))
  };
}

test('one row per copy, exact integers, partial coverage and group totals only once', () => {
  const report = { status: 'partial', warnings: [{}],
    groups: [group(['a','b','c']), group(['d','e'], 9007199254740993n)] };
  const rows = toCsv(report).split('\r\n');
  assert.equal(rows.length, 7);
  assert.equal(rows.pop(), '');
  for (const row of rows.slice(1)) assert.ok(row.startsWith('"partial","1",'));
  assert.ok(rows[1].endsWith('"3","3","9","6"'));
  assert.ok(rows[4].endsWith('"9007199254740993","2","18014398509481986","9007199254740993"'));
  for (const i of [2, 3, 5]) assert.ok(rows[i].endsWith(',"","",""'));
});

test('escape quotes, Unicode, embedded line breaks and spreadsheet triggers without changing the report', () => {
  const names = ['ملف,"\n', '  =A1', '+1', '-2', '@a', '\ttext', '\rtext', '\ntext', '＝1', '＋1', '－1', '＠x'];
  const report = {status:'complete', warnings:[], groups:[group(names)]};
  const before = JSON.stringify(report);
  const csv = toCsv(report);
  assert.ok(csv.includes('"ملف,""\n"'));
  for (const name of names.slice(1)) assert.ok(csv.includes('"\'' + name + '"'));
  assert.equal(JSON.stringify(report), before);
});
