import { Component, DestroyRef, ElementRef, afterNextRender, computed, effect, inject, input, signal, viewChild } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { BarChart, LineChart } from 'echarts/charts';
import { AxisPointerComponent, GridComponent, LegendComponent, TooltipComponent } from 'echarts/components';
import { ECharts, init, use } from 'echarts/core';
import { CanvasRenderer } from 'echarts/renderers';
import { Theme } from '../core/theme';
import { formatTime } from './format';

use([BarChart, LineChart, GridComponent, LegendComponent, TooltipComponent, AxisPointerComponent, CanvasRenderer]);

export interface Series { name: string; color: string; values: (number | null)[]; }
export interface TimeData { times: string[]; series: Series[]; }

export const colors = { first: 'var(--series-1)', second: 'var(--series-2)', third: 'var(--series-3)', other: 'var(--series-other)' };
export const protocolColors = { Tcp: colors.first, Udp: colors.second, Icmp: colors.third, Other: colors.other };

/**
 * Turns rows into series. Where rows are missing nothing was measured, so the
 * line must break there instead of suggesting values in between.
 * @param longestStep Milliseconds without a row that are still normal. Without it, 1.5 usual steps.
 */
export function toTimeData<T extends { timeUtc: string }>(
  rows: T[], series: { name: string; color: string; value: (row: T) => number }[], longestStep?: number,
): TimeData {
  const steps = rows.slice(1).map((row, i) => Date.parse(row.timeUtc) - Date.parse(rows[i].timeUtc));
  const step = Math.min(...steps);
  const filled: { time: string; row: T | null }[] = [];

  rows.forEach((row, i) => {
    if (i > 0 && steps[i - 1] > (longestStep ?? step * 1.5))
      filled.push({ time: new Date(Date.parse(rows[i - 1].timeUtc) + step).toISOString(), row: null });
    filled.push({ time: row.timeUtc, row });
  });

  return {
    times: filled.map((f) => f.time),
    series: series.map(({ name, color, value }) => ({ name, color, values: filled.map((f) => f.row && value(f.row)) })),
  };
}

@Component({
  selector: 'app-time-chart',
  imports: [MatButtonModule],
  template: `
    <div class="bar">
      <ng-content />
      <button mat-button type="button" (click)="showTable.set(!showTable())">
        {{ showTable() ? 'Show chart' : 'Show table' }}
      </button>
    </div>
    @if (isEmpty()) {
      <p class="empty">No measurements in this period.</p>
    }
    <div #host class="host" role="img" [attr.aria-label]="label()" [hidden]="showTable() || isEmpty()"></div>
    @if (showTable() && !isEmpty()) {
      <div class="table-wrap rows">
        <table class="data">
          <thead><tr><th>Time</th>@for (s of data().series; track s.name) { <th class="num">{{ s.name }}</th> }</tr></thead>
          <tbody>
            @for (row of rows(); track row.time) {
              <tr><td>{{ row.time }}</td>@for (value of row.values; track $index) { <td class="num">{{ value }}</td> }</tr>
            }
          </tbody>
        </table>
      </div>
    }`,
  styles: `
    :host { display: block; position: relative; }
    .bar { position: absolute; right: 0; top: -48px; display: flex; align-items: center; }
    .host { height: 270px; }
    .rows { max-height: 270px; overflow-y: auto; }`,
})
export class TimeChart {
  readonly data = input.required<TimeData>();
  readonly label = input.required<string>();
  readonly format = input.required<(value: number) => string>();
  readonly kind = input<'line' | 'stack' | 'bar'>('line');

  protected readonly showTable = signal(false);
  protected readonly isEmpty = computed(() => this.data().times.length === 0);
  protected readonly rows = computed(() => this.data().times.map((time, i) => ({
    time: formatTime(time),
    values: this.data().series.map((s) => s.values[i]).map((value) => value === null ? '' : this.format()(value)),
  })).reverse());

  private readonly theme = inject(Theme);
  private readonly host = viewChild.required<ElementRef<HTMLElement>>('host');
  private readonly chart = signal<ECharts | null>(null);

  constructor() {
    const destroyed = inject(DestroyRef);

    afterNextRender(() => {
      const chart = init(this.host().nativeElement);
      const observer = new ResizeObserver(() => chart.resize());
      observer.observe(this.host().nativeElement);
      this.chart.set(chart);
      destroyed.onDestroy(() => {
        observer.disconnect();
        chart.dispose();
      });
    });

    effect(() => this.chart()?.setOption(this.createOption(), { notMerge: true }));
  }

  private createOption() {
    const { times, series } = this.data();
    const kind = this.kind();
    const format = this.format();
    this.theme.isDark(); // Read, so the colours change with the theme.
    const css = (value: string) => toRgb(this.host().nativeElement, value);
    const text = { color: css('var(--ink-2)'), fontFamily: 'IBM Plex Sans Variable', fontSize: 12 };

    return {
      animation: false,
      textStyle: text,
      grid: { left: 4, right: 12, top: series.length > 1 ? 34 : 10, bottom: 4, outerBoundsMode: 'same', outerBoundsContain: 'axisLabel' },
      legend: { show: series.length > 1, left: 0, top: 0, icon: 'roundRect', itemWidth: 12, itemHeight: 4, textStyle: text },
      tooltip: {
        trigger: 'axis',
        axisPointer: { type: kind === 'bar' ? 'shadow' : 'line' },
        valueFormatter: (value: unknown) => typeof value === 'number' ? format(value) : 'not measured',
        backgroundColor: css('var(--surface)'),
        borderColor: css('var(--line)'),
        textStyle: { color: css('var(--ink)'), fontFamily: 'IBM Plex Sans Variable', fontSize: 13 },
      },
      xAxis: {
        type: 'time',
        // Around a single point the axis would otherwise show whole days.
        ...(times.length === 1 ? { min: Date.parse(times[0]) - 30_000, max: Date.parse(times[0]) + 30_000 } : {}),
        axisLine: { lineStyle: { color: css('var(--line)') } }, axisTick: { show: false }, splitLine: { show: false },
        axisLabel: { ...text, hideOverlap: true },
      },
      yAxis: {
        type: 'value', min: 0, splitNumber: 4,
        splitLine: { lineStyle: { color: css('var(--track)') } },
        axisLabel: { ...text, formatter: format },
      },
      series: series.map((s) => ({
        name: s.name,
        type: kind === 'bar' ? 'bar' : 'line',
        stack: kind === 'stack' ? 'all' : undefined,
        data: times.map((time, i) => [time, s.values[i]]),
        color: css(s.color),
        showSymbol: times.length < 3,
        symbolSize: 8,
        barMaxWidth: 14,
        itemStyle: kind === 'bar' ? { borderRadius: [3, 3, 0, 0] } : undefined,
        // Areas carry the stack. Lines would hide thin layers below them.
        lineStyle: { width: kind === 'stack' ? 0 : 2 },
        areaStyle: kind === 'stack' ? { opacity: 0.85 } : kind === 'line' ? { opacity: 0.1 } : undefined,
      })),
    };
  }
}

/** A canvas cannot use CSS variables, so the browser works out the colour. */
function toRgb(element: HTMLElement, value: string): string {
  element.style.color = value;
  const result = getComputedStyle(element).color;
  element.style.color = '';
  return result;
}

export interface BarItem { label: string; note?: string; value: number; text: string; color?: string; link?: string; }

/** A ranking. The numbers are always visible, so it needs no tooltip or legend. */
@Component({
  selector: 'app-bar-list',
  template: `
    @for (item of items(); track item.label + item.note) {
      <div class="item">
        <span class="label" [class.mono]="mono()" [title]="item.label">{{ item.label }}</span>
        @if (item.note) { <span class="note">{{ item.note }}</span> }
        <span class="value">{{ item.text }}</span>
        <div class="track"><div [style.width.%]="100 * item.value / max()" [style.background]="item.color ?? null"></div></div>
      </div>
    } @empty {
      <p class="empty">Nothing in this period.</p>
    }`,
  styles: `
    :host { display: grid; gap: 12px; }
    .item { display: grid; grid-template-columns: minmax(0, auto) minmax(0, 1fr) auto; gap: 4px 10px; }
    .label, .note { overflow: hidden; text-overflow: ellipsis; white-space: nowrap; }
    .note { color: var(--ink-2); }
    .value { grid-column: 3; font-variant-numeric: tabular-nums; }
    .track { grid-column: 1 / -1; height: 6px; background: var(--track); }
    .track div { height: 100%; min-width: 3px; background: var(--series-1); transition: width .4s; }`,
})
export class BarList {
  readonly items = input.required<BarItem[]>();
  readonly mono = input(false);
  protected readonly max = computed(() => Math.max(1, ...this.items().map((item) => item.value)));
}
