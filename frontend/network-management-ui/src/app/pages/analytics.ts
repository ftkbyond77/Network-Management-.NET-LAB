import { Component, computed, inject } from '@angular/core';
import { Filters } from '../core/filters';
import { liveQuery } from '../core/live-query';
import { AddressUsage, DnsUsage, PacketSizeUsage, PortUsage, ProcessUsage, ProtocolUsage, TrafficOverview } from '../core/models';
import { BarItem, BarList } from '../shared/charts';
import { FormatPipe, formatBytes, formatCount, words } from '../shared/format';
import { Kpi, PageHeader, QueryState } from '../shared/ui';
import { protocolBars } from './overview';

@Component({
  imports: [PageHeader, QueryState, BarList, Kpi, FormatPipe],
  template: `
    <app-page-header title="Traffic analytics" text="Who and what uses the network most" [range]="true" />
    <app-query-state [query]="overview" />
    @if (overview.data(); as o) {
      <div class="grid">
        <app-kpi class="w3" label="Received" [value]="o.bytesIn | as: 'bytes'" />
        <app-kpi class="w3" label="Sent" [value]="o.bytesOut | as: 'bytes'" />
        <app-kpi class="w3" label="Average packet" [value]="o.averagePacketBytes | as: 'bytes'" />
        <app-kpi class="w3" label="Unique destinations" [value]="o.uniqueDestinations | as: 'count'" />
      </div>
    }
    <div class="grid">
      <section class="card"><header><h2>Top programs</h2><span class="muted">On the computer of the collector. Very short connections can end before their program is known.</span></header>
        <app-query-state [query]="programs" /><app-bar-list [items]="programItems()" /></section>
      <section class="card w6"><header><h2>Top talkers</h2><span class="muted">by data sent</span></header>
        <app-query-state [query]="talkers" /><app-bar-list [items]="talkerItems()" [mono]="true" /></section>
      <section class="card w6"><header><h2>Top destinations</h2><span class="muted">by data received</span></header>
        <app-query-state [query]="destinations" /><app-bar-list [items]="destinationItems()" [mono]="true" /></section>
      <section class="card w6"><header><h2>Top ports</h2><span class="muted">Names are the usual service of the port, not proof of it</span></header>
        <app-query-state [query]="ports" /><app-bar-list [items]="portItems()" /></section>
      <section class="card w6"><header><h2>Top DNS names</h2><span class="muted">Encrypted DNS is not visible</span></header>
        <app-query-state [query]="dns" /><app-bar-list [items]="dnsItems()" /></section>
      <section class="card w6"><header><h2>Protocols</h2></header>
        <app-query-state [query]="protocols" /><app-bar-list [items]="protocolItems()" /></section>
      <section class="card w6"><header><h2>Packet sizes</h2><span class="muted">in bytes</span></header>
        <app-query-state [query]="sizes" /><app-bar-list [items]="sizeItems()" /></section>
    </div>`,
})
export class AnalyticsPage {
  private readonly filters = inject(Filters);
  private readonly from = (name: string) => () => ({ url: `/api/v1/traffic/${name}`, params: this.filters.params() });
  protected readonly overview = liveQuery<TrafficOverview>(this.from('overview'));
  protected readonly programs = liveQuery<ProcessUsage[]>(this.from('top-programs'));
  protected readonly talkers = liveQuery<AddressUsage[]>(this.from('top-talkers'));
  protected readonly destinations = liveQuery<AddressUsage[]>(this.from('top-destinations'));
  protected readonly ports = liveQuery<PortUsage[]>(this.from('top-ports'));
  protected readonly dns = liveQuery<DnsUsage[]>(this.from('dns'));
  protected readonly protocols = liveQuery<ProtocolUsage[]>(this.from('protocols'));
  protected readonly sizes = liveQuery<PacketSizeUsage[]>(this.from('packet-sizes'));

  protected readonly programItems = computed(() => (this.programs.data() ?? []).map((p): BarItem => ({
    label: p.process, note: `${formatBytes(p.bytesIn)} received, ${formatBytes(p.bytesOut)} sent`,
    value: p.bytesIn + p.bytesOut, text: formatBytes(p.bytesIn + p.bytesOut),
  })));
  protected readonly talkerItems = computed(() => (this.talkers.data() ?? []).map(addressBar));
  protected readonly destinationItems = computed(() => (this.destinations.data() ?? []).map(addressBar));
  protected readonly protocolItems = computed(() => protocolBars(this.protocols.data() ?? []));
  protected readonly portItems = computed(() => (this.ports.data() ?? []).map((p): BarItem => ({
    label: `${words(p.protocol)} ${p.port}`, note: p.likelyService ?? undefined, value: p.bytes, text: formatBytes(p.bytes),
  })));
  protected readonly dnsItems = computed(() => (this.dns.data() ?? []).map((d): BarItem =>
    ({ label: d.name, value: d.queries, text: `${formatCount(d.queries)} lookups` })));
  protected readonly sizeItems = computed(() => (this.sizes.data() ?? []).map((s): BarItem =>
    ({ label: s.range, value: s.packets, text: `${formatCount(s.packets)} packets` })));
}

const addressBar = (row: AddressUsage): BarItem =>
  ({ label: row.ipAddress, note: row.deviceName ?? undefined, value: row.bytes, text: formatBytes(row.bytes) });
