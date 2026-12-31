import { formatBits, formatBytes, formatDuration, parseTimeSpan, words } from './format';

describe('formats', () => {
  it('scales by 1000, as network speeds do', () => {
    expect(formatBits(0)).toBe('0 bit/s');
    expect(formatBits(999)).toBe('999 bit/s');
    expect(formatBits(1_250_000)).toBe('1.3 Mbit/s');
    expect(formatBytes(123_456_789)).toBe('123 MB');
    expect(formatBytes(5e15)).toBe('5000 TB');
  });

  it('shows at most two units of a duration', () => {
    expect(formatDuration(0.4)).toBe('under 1 s');
    expect(formatDuration(59)).toBe('59 s');
    expect(formatDuration(3600)).toBe('1 h');
    expect(formatDuration(90_061)).toBe('1 d 1 h');
  });

  it('reads .NET time spans with and without days', () => {
    expect(parseTimeSpan('00:02:48.1234567')).toBe(168);
    expect(parseTimeSpan('3.01:00:00')).toBe(3 * 86400 + 3600);
    expect(parseTimeSpan('')).toBe(0);
  });

  it('writes names as words', () => {
    expect(words('PortReachability')).toBe('Port reachability');
    expect(words('TcpConnection')).toBe('TCP connection');
    expect(words('Udp')).toBe('UDP');
  });
});
