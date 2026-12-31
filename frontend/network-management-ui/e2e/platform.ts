import { APIRequestContext, expect } from '@playwright/test';
import { randomUUID } from 'node:crypto';
import { existsSync, readFileSync } from 'node:fs';

export const sendsTraffic = process.env['E2E_SEND_TRAFFIC'] === '1';

/** From the environment, or from the .env file in the repository. */
export function setting(name: string): string {
  const file = '../../.env';
  const line = existsSync(file) ? new RegExp(`^${name}=(.*)$`, 'm').exec(readFileSync(file, 'utf8')) : null;
  const value = process.env[name] ?? line?.[1].trim();
  if (!value) throw new Error(`${name} is not set.`);
  return value;
}

/** Does what a collector does: reports itself, one window for the database and one second for the live charts. */
export async function sendTraffic(request: APIRequestContext) {
  const now = Date.now();
  const at = (ms: number) => new Date(now + ms).toISOString();
  const collector = { collectorName: 'browser-test', interfaceName: 'test0' };
  const ends = { sourceIp: '192.0.2.10', sourcePort: 50000, destinationIp: '203.0.113.5', destinationPort: 443, protocol: 'Tcp' };
  const back = { sourceIp: '203.0.113.5', sourcePort: 443, destinationIp: '192.0.2.10', destinationPort: 50000, protocol: 'Tcp' };
  const more = { process: 'browser', remoteName: 'www.example.com' };
  const flow = { packets: 1000, bytes: 1_000_000, synCount: 1, finCount: 0, rstCount: 0, firstSeenUtc: at(-3000), lastSeenUtc: at(-2000), ...more };

  const post = async (path: string, data: unknown) =>
    expect((await request.post(`/api/v1/ingest/${path}`, { data, headers: { 'X-Collector-Key': setting('COLLECTOR_API_KEY') } })).ok(), path).toBe(true);

  await post('heartbeat', {
    name: collector.collectorName, machineName: 'test', isRunning: true, interfaceName: collector.interfaceName, lastError: null, packetsDropped: 0,
    interfaces: [{ name: 'test0', description: 'Test adapter', addresses: ['192.0.2.10'], isUp: true }],
    sockets: [{ localAddress: '0.0.0.0', localPort: 443, remoteAddress: '', remotePort: 0, state: 'Listen', process: 'server' }],
  });
  await post('traffic', {
    ...collector, batchId: randomUUID(), windowStartUtc: at(-5000), durationMs: 5000, bytesIn: 1_000_000, bytesOut: 1_000_000, packetsIn: 1000, packetsOut: 1000,
    flows: [{ ...ends, isOutbound: true, ...flow }, { ...back, isOutbound: false, ...flow }],
    protocols: [{ protocol: 'Tcp', packets: 2000, bytes: 2_000_000 }], dnsQueries: [{ name: 'www.example.com', count: 1 }],
  });
  await post('live', {
    ...collector, timeUtc: at(-1000), durationMs: 1000, bytesIn: 1_000_000, bytesOut: 1_000_000, packets: 2000, tcpBytes: 2_000_000, activeFlows: 2,
    topFlows: [{ ...ends, isOutbound: true, packets: 1000, bytes: 1_000_000, ...more }],
    lastPackets: [{ ...ends, timeUtc: at(-1000), length: 1000, info: 'ACK' }],
  });
}
