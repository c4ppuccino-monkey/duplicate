export function bytes(value) {
  let n = Number(value);
  for (const unit of ['B', 'KiB', 'MiB', 'GiB', 'TiB', 'PiB', 'EiB']) {
    if (n < 1024 || unit === 'EiB') return n.toLocaleString('en-US', { maximumFractionDigits: 2 }) + ' ' + unit;
    n /= 1024;
  }
}

export function consoleUrl(bucket, key) {
  return 'https://s3.console.aws.amazon.com/s3/object/' + encodeURIComponent(bucket)
    + '?prefix=' + encodeURIComponent(key);
}

function extension(name) {
  const dot = name.lastIndexOf('.');
  return dot > 0 ? name.slice(dot + 1).toLowerCase() : '';
}

export function filterGroups(groups, filters) {
  const query = filters.query.trim().toLowerCase();
  const ext = filters.extension.trim().replace(/^\./, '').toLowerCase();
  const minimum = Math.max(0, filters.minMiB || 0) * 1048576;
  if (!Number.isFinite(minimum)) return [];
  const size = BigInt(Math.ceil(minimum));
  const selected = groups.filter(g => g.copyCount >= (filters.minCopies || 1)
    && BigInt(g.sizeBytes) >= size
    && (!filters.cross || (g.copies.some(c => c.source === 'local') && g.copies.some(c => c.source === 's3')))
    && g.copies.some(c => (!ext || extension(c.name) === ext)
      && (c.name.toLowerCase().includes(query) || c.fullLocation.toLowerCase().includes(query))));
  return selected.sort((a, b) => {
    const x = BigInt(a[filters.sort]), y = BigInt(b[filters.sort]);
    return x === y ? 0 : x > y ? -1 : 1;
  });
}

export function charts(report, allDuplicates) {
  const s = report.summary;
  const count = s.inventoryCount;
  const sources = new Map(), types = new Map();
  for (const row of report.locations)
    sources.set(row.source, (sources.get(row.source) || 0) + row.direct);
  for (const group of report.groups)
    for (const copy of group.copies) {
      const ext = extension(copy.name);
      const label = ext ? '.' + ext : 'No extension';
      types.set(label, (types.get(label) || 0) + 1);
    }
  function chart(title, items, max, storage = false) {
    return {title, rows: items.map(([label, value]) => ({
      label, text: storage ? bytes(value) : String(value),
      percent: Number(max) ? 100 * Number(value) / Number(max) : 0
    }))};
  }
  const failed = count - s.freshHashes - s.reusedHashes - s.skippedUniqueSize;
  const result = [
    chart('Files by source', [...sources], count),
    chart('Content checks', [['Hashed', s.freshHashes], ['Skipped', s.skippedUniqueSize],
      ['Reused', s.reusedHashes], ['Failed', failed]], count),
    chart('Locations', [['Matching', s.matchingLocations],
      [allDuplicates && report.status === 'complete' ? 'Unique' : 'Outside matches', count - s.matchingLocations]], count),
    chart('Logical storage', [['Inventory', report.inventoryBytes], ['Redundant in matches', s.redundantBytes]],
      report.inventoryBytes, true)
  ];
  if (allDuplicates && report.status === 'complete') {
    const unique = BigInt(report.inventoryBytes) - BigInt(s.redundantBytes);
    result[3].rows.push(...chart('', [['Distinct content', unique]], report.inventoryBytes, true).rows);
  }
  if (report.groups.length) {
    const largest = [...report.groups].sort((a,b) => Number(b.totalGroupBytes) - Number(a.totalGroupBytes)).slice(0,5);
    result.push(chart('Largest groups · share of matched bytes', largest.map(g => [g.copies[0].name, g.totalGroupBytes]),
      report.summary.totalGroupBytes, true));
    result.push(chart('Top extensions among matches', [...types].sort((a,b) => b[1]-a[1]).slice(0,5), s.matchingLocations));
  }
  return result;
}
