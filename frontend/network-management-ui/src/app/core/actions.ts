import { HttpClient } from '@angular/common/http';
import { Injectable, inject, signal } from '@angular/core';
import { MatSnackBar } from '@angular/material/snack-bar';
import { firstValueFrom } from 'rxjs';
import { errorText } from './live-query';

/** Sends changes to the server and tells the user how it went. */
@Injectable({ providedIn: 'root' })
export class Actions {
  private readonly http = inject(HttpClient);
  private readonly snackBar = inject(MatSnackBar);
  readonly busy = signal(false);

  async send<T>(method: 'POST' | 'PUT' | 'DELETE', url: string, body: unknown, done?: string): Promise<T | undefined> {
    this.busy.set(true);
    try {
      const result = await firstValueFrom(this.http.request<T>(method, url, { body }));
      if (done) this.show(done);
      return result ?? ({} as T);
    } catch (error) {
      this.show(errorText(error), 8000);
      return undefined;
    } finally {
      this.busy.set(false);
    }
  }

  show(message: string, duration = 4000) {
    this.snackBar.open(message, 'Close', { duration });
  }
}
