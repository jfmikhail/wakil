import { Component } from '@angular/core';
import { RouterLink } from '@angular/router';
import { CommonModule } from '@angular/common';
import { I18nService } from '../i18n.service';

@Component({
  standalone: true,
  imports: [RouterLink, CommonModule],
  template: `
    <section class="hero">
      <h1>{{ i18n.t('tagline') }}</h1>
      <p>{{ i18n.t('heroSub') }}</p>
      <div class="cta">
        <a routerLink="/auth" class="btn primary">{{ i18n.t('getStarted') }}</a>
        <a routerLink="/auth" class="btn">{{ i18n.t('login') }}</a>
      </div>
    </section>
    <section class="features">
      <div class="card" *ngFor="let f of ['1','2','3']">
        <h3>{{ i18n.t('feature' + f + 't') }}</h3>
        <p>{{ i18n.t('feature' + f + 'd') }}</p>
      </div>
    </section>
  `,
  styles: [`
    .hero { text-align:center; padding:64px 20px 40px; max-width:720px; margin:auto; }
    .hero h1 { font-size:32px; line-height:1.4; margin-bottom:16px; }
    .hero p { color:var(--muted); font-size:17px; line-height:1.8; }
    .cta { display:flex; gap:12px; justify-content:center; margin-top:28px; }
    .features { display:grid; grid-template-columns:repeat(auto-fit,minmax(240px,1fr)); gap:16px; max-width:960px; margin:40px auto; padding:0 20px; }
    .card { background:var(--card); border:1px solid var(--border); border-radius:14px; padding:22px; }
    .card h3 { margin-top:0; color:var(--primary); }
    .card p { color:var(--muted); line-height:1.7; margin-bottom:0; }
  `]
})
export class LandingComponent {
  constructor(public i18n: I18nService) {}
}
