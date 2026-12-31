/** Understands "443" as a port and "10.0.0.5" or "fe80::1" as an address. */
export function parseSearch(text: string): { ip?: string; port?: number } | null {
  const value = text.trim();

  if (/^\d{1,5}$/.test(value)) return Number(value) <= 65535 ? { port: Number(value) } : null;
  if (/^(\d{1,3}\.){3}\d{1,3}$/.test(value)) return value.split('.').every((part) => Number(part) <= 255) ? { ip: value } : null;
  return /^[0-9a-f:]*:[0-9a-f:.]*$/i.test(value) && value.length >= 2 ? { ip: value } : null;
}
