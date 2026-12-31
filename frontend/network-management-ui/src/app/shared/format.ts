import { Pipe, PipeTransform } from '@angular/core';

function scale(value: number, units: string[]): string {
  let unit = 0;
  while (Math.abs(value) >= 1000 && unit < units.length - 1) {
    value /= 1000;
    unit++;
  }
  const digits = unit === 0 || Math.abs(value) >= 100 ? 0 : 1;
  return `${value.toFixed(digits)} ${units[unit]}`;
}

export const formatBytes = (value: number) => scale(value, ['B', 'kB', 'MB', 'GB', 'TB']);
export const formatBits = (value: number) => scale(value, ['bit/s', 'kbit/s', 'Mbit/s', 'Gbit/s']);
export const formatCount = (value: number) => Math.round(value).toLocaleString('en-US');

/** "PortReachability" becomes "Port reachability". Short forms keep their capitals. */
export function words(value: string): string {
  const text = value.replace(/([a-z])([A-Z])/g, '$1 $2').toLowerCase()
    .replace(/\b(tcp|udp|icmp|dns|http|tls)\b/g, (name) => name.toUpperCase());
  return text.charAt(0).toUpperCase() + text.slice(1);
}

/** IPv6 addresses need brackets before a port. */
export const formatEnd = (ip: string, port: number) => port === 0 ? ip : ip.includes(':') ? `[${ip}]:${port}` : `${ip}:${port}`;

export function formatDuration(seconds: number): string {
  if (seconds < 1) return 'under 1 s';
  const parts: [number, string][] = [
    [Math.floor(seconds / 86400), 'd'], [Math.floor(seconds / 3600) % 24, 'h'],
    [Math.floor(seconds / 60) % 60, 'min'], [Math.floor(seconds) % 60, 's'],
  ];
  const first = parts.findIndex(([value]) => value > 0);
  return parts.slice(first, first + 2).filter(([value]) => value > 0).map((part) => part.join(' ')).join(' ');
}

/** .NET writes a TimeSpan as [d.]hh:mm:ss[.fff]. */
export function parseTimeSpan(value: string): number {
  const match = /^(?:(\d+)\.)?(\d+):(\d+):(\d+)/.exec(value);
  if (!match) return 0;
  const [, days, hours, minutes, seconds] = match.map((part) => Number(part ?? 0));
  return days * 86400 + hours * 3600 + minutes * 60 + seconds;
}

export function formatTime(value: string | number | null): string {
  if (value === null) return 'never';
  const time = new Date(value);
  const today = time.toDateString() === new Date().toDateString();
  return time.toLocaleString('en-GB', today
    ? { hour: '2-digit', minute: '2-digit', second: '2-digit' }
    : { day: 'numeric', month: 'short', hour: '2-digit', minute: '2-digit' });
}

const formats = {
  bytes: (value: unknown) => formatBytes(value as number),
  bits: (value: unknown) => formatBits(value as number),
  count: (value: unknown) => formatCount(value as number),
  duration: (value: unknown) => formatDuration(value as number),
  time: (value: unknown) => formatTime(value as string | null),
  words: (value: unknown) => words(value as string),
};

@Pipe({ name: 'as' })
export class FormatPipe implements PipeTransform {
  transform(value: unknown, format: keyof typeof formats): string {
    return value === undefined ? '' : formats[format](value);
  }
}
