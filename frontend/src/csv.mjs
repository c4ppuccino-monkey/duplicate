const header = 'Status,WarningCount,Group,Sha256,Source,Name,FullLocation,SizeBytes,CopyCount,GroupTotalBytes,GroupRedundantBytes';

function quote(value) {
  const text = String(value);
  const risky = /^[\t\r\n]|^\s*[=+\-@＝＋－＠]/u.test(text);
  return '"' + (risky ? "'" : '') + text.replaceAll('"', '""') + '"';
}

/** @param {import('./models').Snapshot} report */
export function toCsv(report) {
  const rows = [header];
  report.groups.forEach((group, index) => {
    group.copies.forEach((copy, i) => {
      const totals = i === 0
        ? [group.copyCount, BigInt(group.totalGroupBytes), BigInt(group.redundantBytes)]
        : ['', '', ''];
      rows.push([report.status, report.warnings.length, index + 1, group.sha256,
        copy.source, copy.name, copy.fullLocation, BigInt(group.sizeBytes), ...totals]
        .map(quote).join(','));
    });
  });
  return rows.join('\r\n') + '\r\n';
}
