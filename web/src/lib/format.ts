const LOCALE = 'tr-TR';

const numberFormat = new Intl.NumberFormat(LOCALE);
const decimalFormat = new Intl.NumberFormat(LOCALE, { maximumFractionDigits: 1 });
const dateTimeFormat = new Intl.DateTimeFormat(LOCALE, { dateStyle: 'medium', timeStyle: 'short' });
const relativeFormat = new Intl.RelativeTimeFormat(LOCALE, { numeric: 'auto', style: 'short' });

export const formatNumber = (value: number) => numberFormat.format(value);

export function formatPercent(value: number) {
  return `%${Math.floor(value)}`;
}

export function formatBytes(bytes: number) {
  const units = ['B', 'KB', 'MB', 'GB'];
  let value = bytes;
  let unit = 0;
  while (value >= 1024 && unit < units.length - 1) {
    value /= 1024;
    unit += 1;
  }
  let rounded = value >= 10 ? Math.round(value) : value;
  if (rounded >= 1024 && unit < units.length - 1) {
    // 1 048 570 B is 1023.99 KB, which rounds to "1.024 KB": show it as 1 MB instead.
    rounded = 1;
    unit += 1;
  }
  return `${decimalFormat.format(rounded)} ${units[unit]}`;
}

export function formatDuration(totalSeconds: number) {
  if (totalSeconds < 1) return '< 1 sn';
  const seconds = Math.round(totalSeconds);
  const h = Math.floor(seconds / 3600);
  const m = Math.floor((seconds % 3600) / 60);
  const s = seconds % 60;
  if (h > 0) return `${h} sa ${m} dk`;
  if (m > 0) return s > 0 ? `${m} dk ${s} sn` : `${m} dk`;
  return `${s} sn`;
}

export const formatDateTime = (iso: string) => dateTimeFormat.format(new Date(iso));

export function formatRelative(iso: string, now = new Date()) {
  const seconds = (new Date(iso).getTime() - now.getTime()) / 1000;
  const abs = Math.abs(seconds);
  if (abs < 45) return 'az önce';
  if (abs < 3600) return relativeFormat.format(Math.round(seconds / 60), 'minute');
  if (abs < 86400) return relativeFormat.format(Math.round(seconds / 3600), 'hour');
  if (abs < 7 * 86400) return relativeFormat.format(Math.round(seconds / 86400), 'day');
  return formatDateTime(iso);
}
