export type Protocol = 'Tcp' | 'Udp' | 'Icmp' | 'Other';
export type Role = 'Viewer' | 'Operator' | 'Admin';
export type Severity = 'Low' | 'Medium' | 'High';
export type Health = 'Healthy' | 'Degraded' | 'Unhealthy';
export type ConnectionState = 'Attempted' | 'Active' | 'Closed' | 'TimedOut';
export type TestStatus = 'Queued' | 'Running' | 'Passed' | 'Failed' | 'Cancelled';

export interface Paged<T> { items: T[]; page: number; pageSize: number; totalCount: number; }
export interface Session { userName: string; role: Role; }
export interface User { id: number; userName: string; role: Role; isEnabled: boolean; twoFactorEnabled: boolean; }
export interface TwoFactorStatus { isEnabled: boolean; recoveryCodesLeft: number; }
export interface TwoFactorSetup { secret: string; uri: string; }

export interface TrafficOverview {
  packets: number; bytes: number; bytesIn: number; bytesOut: number; packetsDropped: number;
  uniqueSources: number; uniqueDestinations: number; uniqueAddresses: number; averagePacketBytes: number;
}
export interface BandwidthNow {
  collectorId: number; collectorName: string; interfaceName: string; timeUtc: string;
  bitsInPerSecond: number; bitsOutPerSecond: number;
}
export interface DashboardSummary {
  traffic: TrafficOverview; bandwidth: BandwidthNow[]; openConnections: number; openAnomalies: number;
  collectorsRunning: number; collectorsTotal: number; devicesOnline: number; devicesTotal: number;
}
export interface BandwidthPoint { timeUtc: string; bitsInPerSecond: number; bitsOutPerSecond: number; }
export interface BandwidthHistory {
  points: BandwidthPoint[]; averageBitsPerSecond: number; peakBitsPerSecond: number; bucketSeconds: number;
}
export interface TrafficPoint { timeUtc: string; tcpBytes: number; udpBytes: number; icmpBytes: number; otherBytes: number; }
export interface ConnectionPoint { timeUtc: string; newConnections: number; }
export interface ProtocolUsage { protocol: Protocol; packets: number; bytes: number; }
export interface AddressUsage { ipAddress: string; deviceName: string | null; packets: number; bytes: number; }
export interface PortUsage { port: number; protocol: Protocol; likelyService: string | null; packets: number; bytes: number; }
export interface ProcessUsage { process: string; bytesIn: number; bytesOut: number; packets: number; }
export interface DnsUsage { name: string; queries: number; }
export interface PacketSizeUsage { range: string; packets: number; }
export interface InterfaceUsage {
  collectorId: number; collectorName: string; interfaceName: string; description: string | null; bytesIn: number; bytesOut: number; packets: number;
}
export interface Flow {
  timeUtc: string; sourceIp: string; sourcePort: number; destinationIp: string; destinationPort: number;
  protocol: Protocol; isOutbound: boolean; packets: number; bytes: number; process: string | null;
}
export interface LivePoint {
  timeUtc: string; bitsInPerSecond: number; bitsOutPerSecond: number; packetsPerSecond: number;
  tcpBytes: number; udpBytes: number; icmpBytes: number; otherBytes: number;
}
export interface LiveFlow extends Omit<Flow, 'timeUtc'> { remoteName: string | null; }
export interface LivePacket {
  timeUtc: string; sourceIp: string; sourcePort: number; destinationIp: string; destinationPort: number;
  protocol: Protocol; length: number; info: string | null;
}
export interface LiveNotice {
  collectorId: number; interfaceName: string; point: LivePoint; activeFlows: number; topFlows: LiveFlow[]; lastPackets: LivePacket[];
}
export interface LiveHistory { collectorId: number; points: LivePoint[]; }
export interface Connection {
  id: number; protocol: Protocol; clientIp: string; clientPort: number; serverIp: string; serverPort: number;
  state: ConnectionState; firstSeenUtc: string; lastSeenUtc: string; durationSeconds: number;
  bytesToServer: number; bytesToClient: number; process: string | null; serverName: string | null;
}
export interface OsSocket { localAddress: string; localPort: number; remoteAddress: string; remotePort: number; state: string; process: string | null; }

export interface NetworkInterface { name: string; description: string; addresses: string[]; isUp: boolean; }
export interface Collector {
  id: number; name: string; machineName: string;
  isOnline: boolean; isRunning: boolean; shouldRun: boolean;
  runningInterface: string | null; wantedInterface: string | null; filter: string | null; lastError: string | null;
  packetsDropped: number; lastSeenUtc: string; interfaces: NetworkInterface[];
}
export interface Device {
  id: number; ipAddress: string; name: string; deviceType: string;
  status: 'Unknown' | 'Online' | 'Offline' | 'Error'; lastCheckedUtc: string | null; lastRoundTripMs: number | null;
}
export interface DeviceCheck { timeUtc: string; status: Device['status']; roundTripMs: number | null; }

export interface Anomaly {
  id: number; collectorId: number; timeUtc: string; type: string; severity: Severity;
  sourceIp: string | null; targetIp: string | null; explanation: string; metric: string; value: number; threshold: number;
  confidence: number | null; acknowledgedBy: string | null; acknowledgedUtc: string | null;
}
export interface OwnershipProof { dnsName: string; dnsValue: string; fileUrl: string; fileContent: string; }
export interface TestTarget {
  id: number | null; name: string; description: string; host: string; ports: number[]; scope: 'BuiltIn' | 'Private' | 'Public';
  isVerified: boolean; verifiedUtc: string | null; availableTests: string[]; lockedTests: string[]; proof: OwnershipProof | null;
}
export interface TestResult { id: number; timeUtc: string; step: string; success: boolean; durationMs: number | null; detail: string; advice: string | null; }
export interface SecurityTest {
  id: number; type: string; targetName: string; targetAddress: string | null; status: TestStatus; requestedBy: string;
  createdUtc: string; startedUtc: string | null; finishedUtc: string | null; summary: string | null; results: TestResult[];
}
export interface SystemHealth {
  status: Health; checks: { name: string; status: Health; description: string | null; durationMs: number }[];
}
export interface SystemMetrics {
  memoryMb: number; cpuSeconds: number; threads: number; uptime: string; version: string; environment: string;
}
export interface AuditEntry { timeUtc: string; userName: string; action: string; detail: string; ipAddress: string | null; success: boolean; }
