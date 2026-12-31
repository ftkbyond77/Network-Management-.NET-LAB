import { parseCommand } from './commands';

describe('console commands', () => {
  it('reads an adapter number and a filter', () => {
    expect(parseCommand('start')).toEqual({ name: 'start', adapter: null, filter: null });
    expect(parseCommand(' START 2 ')).toEqual({ name: 'start', adapter: 2, filter: null });
    expect(parseCommand('start 2 tcp  port 443')).toEqual({ name: 'start', adapter: 2, filter: 'tcp port 443' });
    expect(parseCommand('start udp port 53')).toEqual({ name: 'start', adapter: null, filter: 'udp port 53' });
  });

  it('turns the filter off', () => {
    expect(parseCommand('filter off')).toEqual({ name: 'filter', filter: null });
    expect(parseCommand('filter host 192.0.2.1')).toEqual({ name: 'filter', filter: 'host 192.0.2.1' });
  });

  it('refuses everything else', () => {
    for (const line of ['ipconfig', 'stop; calc', 'stop now', 'filter', 'packets 0', 'packets 999', 'use', 'use x'])
      expect(parseCommand(line).name, line).toBe('error');
  });
});
