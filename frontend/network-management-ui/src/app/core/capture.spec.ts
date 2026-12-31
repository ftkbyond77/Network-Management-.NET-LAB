import { usualAdapter } from './capture';
import { Collector } from './models';

const adapter = (name: string, description: string, isUp = true) => ({ name, description, addresses: ['192.0.2.1'], isUp });
const collector = (wantedInterface: string | null, ...interfaces: ReturnType<typeof adapter>[]) => ({ wantedInterface, interfaces }) as Collector;

describe('usualAdapter', () => {
  const loopback = adapter('a', 'Adapter for loopback traffic capture');
  const wsl = adapter('b', 'vEthernet (WSL) (Hyper-V Virtual Ethernet Adapter)');
  const wifi = adapter('c', 'Wi-Fi (Wireless LAN Card)');

  it('prefers a real network card', () => expect(usualAdapter(collector(null, loopback, wsl, wifi))).toBe('c'));
  it('keeps the choice of the operator', () => expect(usualAdapter(collector('b', loopback, wsl, wifi))).toBe('b'));
  it('takes what there is', () => {
    expect(usualAdapter(collector(null, loopback))).toBe('a');
    expect(usualAdapter(collector(null, adapter('c', 'Wi-Fi', false)))).toBeUndefined();
  });
});
