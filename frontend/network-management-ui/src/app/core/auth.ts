import { HttpClient, HttpErrorResponse, HttpInterceptorFn } from '@angular/common/http';
import { Injectable, computed, inject, signal } from '@angular/core';
import { CanActivateFn, Router } from '@angular/router';
import { firstValueFrom, tap } from 'rxjs';
import { Session } from './models';

/** The session itself is in a cookie that scripts cannot read. This holds only the name and role. */
@Injectable({ providedIn: 'root' })
export class Auth {
  private readonly http = inject(HttpClient);
  readonly session = signal<Session | null>(null);
  readonly isOperator = computed(() => this.session()?.role === 'Operator' || this.session()?.role === 'Admin');
  readonly isAdmin = computed(() => this.session()?.role === 'Admin');

  async restore(): Promise<boolean> {
    if (this.session()) return true;
    try {
      this.session.set(await firstValueFrom(this.http.get<Session>('/api/v1/auth/me')));
      return true;
    } catch {
      return false;
    }
  }

  login(userName: string, password: string, code?: string) {
    return this.http.post<Session>('/api/v1/auth/login', { userName, password, code: code || null })
      .pipe(tap((session) => this.session.set(session)));
  }

  logout() {
    return this.http.post('/api/v1/auth/logout', null).pipe(tap(() => this.session.set(null)));
  }
}

export const requireLogin: CanActivateFn = async (_, state) => {
  const router = inject(Router);
  return await inject(Auth).restore()
    || router.createUrlTree(['/login'], { queryParams: { returnUrl: state.url } });
};

/** When a session ends while a page is open, go to the sign-in page. */
export const sessionInterceptor: HttpInterceptorFn = (request, next) => {
  const auth = inject(Auth);
  const router = inject(Router);
  return next(request).pipe(tap({
    error: (error: HttpErrorResponse) => {
      if (error.status === 401 && auth.session()) {
        auth.session.set(null);
        void router.navigate(['/login'], { queryParams: { returnUrl: router.url } });
      }
    },
  }));
};
