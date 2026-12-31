import { Injectable, effect, signal } from '@angular/core';

const storageKey = 'theme';

/** White unless the user chose dark. The colours of both live in styles.scss. */
@Injectable({ providedIn: 'root' })
export class Theme {
  readonly isDark = signal(localStorage.getItem(storageKey) === 'dark');

  constructor() {
    effect(() => {
      document.documentElement.style.colorScheme = this.isDark() ? 'dark' : 'light';
    });
  }

  toggle() {
    this.isDark.update((dark) => !dark);
    localStorage.setItem(storageKey, this.isDark() ? 'dark' : 'light');
  }
}
