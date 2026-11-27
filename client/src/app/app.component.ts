import { Component } from '@angular/core';
import { RouterOutlet, RouterLink, Router } from '@angular/router';
import { I18nService, ThemeService } from './i18n.service';

@Component({
  selector: 'app-root',
  standalone: true,
  imports: [RouterOutlet, RouterLink],
  template: `
    <header class="topbar">
      <a routerLink="/" class="brand">{{ i18n.t('appName') }} <span class="badge">{{ i18n.t('demoNote') }}</span></a>
      <div class="top-actions">
        <button class="ghost" (click)="i18n.toggle()">{{ i18n.isAr ? 'EN' : 'ع' }}</button>
        <button class="ghost" (click)="theme.toggle()">{{ theme.dark ? '☀️' : '🌙' }}</button>
      </div>
    </header>
    <main><router-outlet /></main>
  `,
  styles: [`
    .topbar { display:flex; justify-content:space-between; align-items:center; padding:12px 20px; border-bottom:1px solid var(--border); position:sticky; top:0; background:var(--bg); z-index:10; }
    .brand { font-size:22px; font-weight:800; color:var(--primary); text-decoration:none; }
    .badge { font-size:11px; background:var(--primary-soft); color:var(--primary); border-radius:20px; padding:2px 8px; vertical-align:middle; }
    .top-actions { display:flex; gap:8px; }
    button.ghost { background:transparent; border:1px solid var(--border); color:var(--text); border-radius:8px; padding:6px 12px; cursor:pointer; font-size:14px; }
  `]
})
export class AppComponent {
  constructor(public i18n: I18nService, public theme: ThemeService, private router: Router) {}
}
