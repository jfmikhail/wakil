import { Component } from '@angular/core';
import { Router, RouterLink } from '@angular/router';
import { FormsModule } from '@angular/forms';
import { CommonModule } from '@angular/common';
import { I18nService } from '../i18n.service';
import { ApiService } from '../api.service';

@Component({
  standalone: true,
  imports: [FormsModule, RouterLink, CommonModule],
  template: `
    <div class="auth-box">
      <h2>{{ i18n.t(mode === 'register' ? 'register' : 'login') }}</h2>
      <form (ngSubmit)="submit()">
        <ng-container *ngIf="mode === 'register'">
          <label>{{ i18n.t('businessName') }}</label>
          <input [(ngModel)]="businessName" name="bn" required />
          <label>{{ i18n.t('businessType') }}</label>
          <select [(ngModel)]="type" name="tp">
            <option value="clinic">{{ i18n.t('clinic') }}</option>
            <option value="restaurant">{{ i18n.t('restaurant') }}</option>
            <option value="store">{{ i18n.t('store') }}</option>
            <option value="other">{{ i18n.t('other') }}</option>
          </select>
        </ng-container>
        <label>{{ i18n.t('email') }}</label>
        <input [(ngModel)]="email" name="em" type="email" required />
        <label>{{ i18n.t('password') }}</label>
        <input [(ngModel)]="password" name="pw" type="password" required />
        <p class="error" *ngIf="error">{{ error }}</p>
        <button class="btn primary" type="submit" [disabled]="busy">
          {{ i18n.t(mode === 'register' ? 'createAccount' : 'login') }}
        </button>
      </form>
      <button class="link" (click)="mode = mode === 'register' ? 'login' : 'register'">
        {{ i18n.t(mode === 'register' ? 'haveAccount' : 'needAccount') }}
      </button>
    </div>
  `,
  styles: [`
    .auth-box { max-width:400px; margin:48px auto; background:var(--card); border:1px solid var(--border); border-radius:14px; padding:28px; }
    h2 { margin-top:0; text-align:center; }
    label { display:block; margin:12px 0 4px; font-size:14px; color:var(--muted); }
    input, select { width:100%; padding:10px; border:1px solid var(--border); border-radius:8px; background:var(--bg); color:var(--text); box-sizing:border-box; }
    .btn { width:100%; margin-top:18px; }
    .error { color:#e5484d; font-size:14px; }
    .link { background:none; border:none; color:var(--primary); cursor:pointer; margin-top:14px; width:100%; }
  `]
})
export class AuthComponent {
  mode: 'login' | 'register' = 'register';
  businessName = ''; type = 'clinic'; email = ''; password = '';
  error = ''; busy = false;

  constructor(public i18n: I18nService, private api: ApiService, private router: Router) {}

  async submit() {
    this.busy = true; this.error = '';
    try {
      if (this.mode === 'register') {
        await this.api.register(this.businessName, this.type, this.email, this.password);
      } else {
        await this.api.login(this.email, this.password);
      }
      this.router.navigate(['/dashboard']);
    } catch (e: any) {
      this.error = e?.error?.error || this.i18n.t('wrongLogin');
    } finally { this.busy = false; }
  }
}
