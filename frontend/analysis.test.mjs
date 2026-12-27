import test from 'node:test';
import assert from 'node:assert/strict';
import { bytes, charts, consoleUrl, filterGroups } from './src/analysis.mjs';

const local = {source: 'local', name: 'Annual.PDF', fullLocation: '/docs/Annual.PDF'};
const cloud = {source: 's3', name: 'copy.bin', fullLocation: 's3://test/backups/copy.bin'};
const mixed = {copies: [local, cloud], copyCount: 2, sizeBytes: '1048576', redundantBytes: '1048576', totalGroupBytes: '2097152'};
const other = {copies: [local, local, local], copyCount: 3, sizeBytes: '4', redundantBytes: '8', totalGroupBytes: '12'};
const filters = {query:'', extension:'', sort:'sizeBytes'};

test('filters keep whole groups, require both sources and preserve the report order', () => {
  const groups = [other, mixed];
  const selected = options => filterGroups(groups, {...filters, ...options});
  assert.deepEqual(selected({cross:true, extension:'.PDF', query:'DOCS'}), [mixed]);
  assert.deepEqual(selected({minCopies:3}), [other]);
  assert.deepEqual(selected({minMiB:1}), [mixed]);
  assert.deepEqual(selected({query:'missing'}), []);
  assert.deepEqual(selected({}), [mixed, other]);
  assert.deepEqual(selected({sort:'copyCount'}), [other, mixed]);
  assert.deepEqual(groups,[other,mixed]);
});

test('byte sorting keeps precision and console links preserve the exact S3 key', () => {
  const low = {...mixed, sizeBytes:'9007199254740992'};
  const high = {...mixed, sizeBytes:'9007199254740993'};
  assert.equal(filterGroups([low,high], filters)[0], high);
  const key = 'a//b +%?#/東京';
  const url = new URL(consoleUrl('demo',key));
  assert.equal(url.hostname, 's3.console.aws.amazon.com');
  assert.equal(url.searchParams.get('prefix'),key);
  assert.equal(bytes('2147483648'), '2 GiB');
});

test('charts avoid double-counting parents and avoid uniqueness claims on partial scans', () => {
  const report = {status:'partial', groups:[], inventoryBytes:'0',
    locations:[{source:'local',direct:0,total:1},{source:'local',direct:1,total:1}],
    summary:{inventoryCount:1, matchingLocations:0, freshHashes:0, reusedHashes:0,
      skippedUniqueSize:0, redundantBytes:'0'}};
  const rows = charts(report,true).flatMap(c=>c.rows);
  assert.equal(rows.find(r=>r.label==='local').text,'1');
  assert.equal(rows.find(r=>r.label==='Failed').text,'1');
  assert.ok(!rows.some(r=>r.label==='Unique'));
  assert.ok(rows.every(r=>Number.isFinite(r.percent)));
});
