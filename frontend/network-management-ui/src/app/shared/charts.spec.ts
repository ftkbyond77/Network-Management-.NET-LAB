import { toTimeData } from './charts';

const at = (second: number) => new Date(Date.UTC(2026, 0, 1, 0, 0, second)).toISOString();
const row = (second: number, value: number) => ({ timeUtc: at(second), value });
const series = [{ name: 'A', color: '#000', value: (r: { value: number }) => r.value }];

describe('toTimeData', () => {
  it('breaks the line where nothing was measured', () => {
    const data = toTimeData([row(0, 1), row(10, 2), row(50, 3)], series);

    expect(data.times).toEqual([at(0), at(10), at(20), at(50)]);
    expect(data.series[0].values).toEqual([1, 2, null, 3]);
  });

  it('keeps zero, which is a measurement', () => {
    expect(toTimeData([row(0, 0), row(10, 0)], series).series[0].values).toEqual([0, 0]);
  });

  it('accepts no rows and a single row', () => {
    expect(toTimeData([], series).times).toEqual([]);
    expect(toTimeData([row(0, 5)], series).series[0].values).toEqual([5]);
  });

  it('keeps the line together during the longest normal step', () => {
    expect(toTimeData([row(0, 1), row(1, 2), row(3, 3)], series, 4000).times).toHaveLength(3);
  });
});
