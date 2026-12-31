import { addUp } from './live';
import { LivePoint } from './models';

const point = (ms: number, bits: number): LivePoint => ({
  timeUtc: new Date(ms).toISOString(), bitsInPerSecond: bits, bitsOutPerSecond: 0, packetsPerSecond: 1, tcpBytes: 0, udpBytes: 0, icmpBytes: 0, otherBytes: 0,
});

describe('addUp', () => {
  it('adds collectors but averages the seconds of one collector', () => {
    const sum = addUp([[point(0, 100), point(1000, 300)], [point(500, 1000)]]);
    expect(sum).toHaveLength(1);
    expect(sum[0].bitsInPerSecond).toBe(1200);
  });

  it('keeps the order of time', () => {
    expect(addUp([[point(4000, 1)], [point(0, 2)]]).map((p) => p.bitsInPerSecond)).toEqual([2, 1]);
  });
});
