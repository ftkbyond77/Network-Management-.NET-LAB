import { Injectable, signal } from '@angular/core';
import { HubConnection, HubConnectionBuilder, LogLevel } from '@microsoft/signalr';
import { Observable, Subject, filter, map } from 'rxjs';

export type RealtimeMessage = 'traffic' | 'live' | 'collector' | 'devices' | 'anomaly' | 'securityTest';
const names: RealtimeMessage[] = ['traffic', 'live', 'collector', 'devices', 'anomaly', 'securityTest'];

@Injectable({ providedIn: 'root' })
export class Realtime {
  private readonly messages = new Subject<{ name: RealtimeMessage; content: unknown }>();
  private hub?: HubConnection;
  readonly connected = signal(false);

  on<T = unknown>(name: RealtimeMessage): Observable<T> {
    return this.messages.pipe(filter((message) => message.name === name), map((message) => message.content as T));
  }

  async start(): Promise<void> {
    if (this.hub) return;

    const hub = this.hub = new HubConnectionBuilder()
      .withUrl('/hubs/dashboard')
      .configureLogging(LogLevel.None)
      .withAutomaticReconnect({ nextRetryDelayInMilliseconds: () => 5000 })
      .build();

    for (const name of names) hub.on(name, (content) => this.messages.next({ name, content }));
    hub.onreconnecting(() => this.connected.set(false));
    hub.onreconnected(() => this.connected.set(true));
    hub.onclose(() => this.connected.set(false));

    // Automatic reconnect does not cover the very first connection.
    while (this.hub === hub) {
      try {
        await hub.start();
        this.connected.set(true);
        return;
      } catch {
        await new Promise((resolve) => setTimeout(resolve, 5000));
      }
    }
  }

  async stop(): Promise<void> {
    const hub = this.hub;
    this.hub = undefined;
    await hub?.stop();
  }
}
