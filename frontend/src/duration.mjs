export function formatDuration(milliseconds) {
  const ms = Math.round(milliseconds);
  if (ms < 1) return '<1 ms';
  if (ms < 1000) return `${ms} ms`;

  const hours = Math.floor(ms / 3600000);
  const minutes = Math.floor(ms / 60000) % 60;
  const seconds = (ms % 60000) / 1000;
  if (hours) return `${hours} h ${minutes} min ${seconds} s`;
  if (minutes) return `${minutes} min ${seconds} s`;
  return `${seconds} s`;
}
