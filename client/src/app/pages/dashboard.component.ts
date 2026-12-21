import { Component, OnInit } from '@angular/core';
import { Router } from '@angular/router';
import { FormsModule } from '@angular/forms';
import { CommonModule } from '@angular/common';
import { DatePipe } from '@angular/common';
import { I18nService } from '../i18n.service';
import { ApiService } from '../api.service';

@Component({
  standalone: true,
  imports: [FormsModule, DatePipe, CommonModule],
  template: `
    <div class="dash" *ngIf="me">
      <div class="dash-head">
        <h2>{{ me.name }}</h2>
        <button class="ghost" (click)="doLogout()">{{ i18n.t('logout') }}</button>
      </div>

      <div class="link-box">
        <span>{{ i18n.t('publicLink') }}:</span>
        <code>{{ origin }}/b/{{ me.slug }}</code>
        <p class="hint">{{ i18n.t('publicLinkHint') }}</p>
      </div>

      <nav class="tabs">
        <button *ngFor="let tb of tabs" [class.active]="tab === tb" (click)="tab = tb">{{ i18n.t(tb) }}</button>
      </nav>

      <!-- FILES -->
      <section *ngIf="tab === 'files'">
        <label class="upload-btn">
          {{ uploading ? i18n.t('uploading') : i18n.t('uploadPdf') }}
          <input type="file" accept="application/pdf" hidden (change)="onFile($event)" />
        </label>
        <p class="error" *ngIf="fileError">{{ fileError }}</p>
        <p *ngIf="!files.length" class="empty">{{ i18n.t('noFiles') }}</p>
        <div class="row" *ngFor="let f of files">
          <span>📄 {{ f.fileName }} ({{ f.chunkCount }})</span>
          <button class="ghost" (click)="delFile(f)">{{ i18n.t('delete') }}</button>
        </div>
      </section>

      <!-- SLOTS -->
      <section *ngIf="tab === 'slots'">
        <div class="add-slot">
          <input [(ngModel)]="slotLabelAr" [placeholder]="i18n.t('slotLabel')" />
          <input [(ngModel)]="slotLabelEn" [placeholder]="i18n.t('slotLabelEn')" />
          <input [(ngModel)]="slotTime" type="datetime-local" />
          <button class="btn primary" (click)="addSlot()">{{ i18n.t('addSlot') }}</button>
        </div>
        <p *ngIf="!slots.length" class="empty">{{ i18n.t('noSlots') }}</p>
        <div class="row" *ngFor="let s of slots">
          <span>{{ i18n.lang === 'ar' ? (s.labelAr || s.label) : (s.labelEn || s.label) }} <em class="tag" [class.booked]="s.isBooked">{{ s.isBooked ? i18n.t('booked') : i18n.t('free') }}</em></span>
          <button class="ghost" (click)="delSlot(s)">{{ i18n.t('delete') }}</button>
        </div>
      </section>

      <!-- SERVICES -->
      <section *ngIf="tab === 'services'">
        <div class="add-slot">
          <input [(ngModel)]="svcEn" [placeholder]="i18n.t('serviceNameEn')" />
          <input [(ngModel)]="svcAr" [placeholder]="i18n.t('serviceNameAr')" />
          <input [(ngModel)]="svcPrice" type="number" [placeholder]="i18n.t('servicePrice')" />
          <button class="btn primary" (click)="addService()">{{ i18n.t('addService') }}</button>
        </div>
        <p class="hint">{{ i18n.t('servicesHint') }}</p>
        <p *ngIf="!services.length" class="empty">{{ i18n.t('noServices') }}</p>
        <div class="row" *ngFor="let s of services">
          <span>{{ s.nameAr }} / {{ s.nameEn }}</span>
          <span><strong>{{ s.priceEgp }}</strong> {{ i18n.lang === 'ar' ? 'جنيه' : 'EGP' }}</span>
          <button class="ghost" (click)="delService(s)">{{ i18n.t('delete') }}</button>
        </div>
      </section>

      <!-- CONVERSATIONS -->
      <section *ngIf="tab === 'conversations'">
        <p *ngIf="!conversations.length" class="empty">{{ i18n.t('noConversations') }}</p>
        <div class="row" *ngFor="let c of conversations" (click)="openConv(c)" style="cursor:pointer">
          <span>💬 {{ c.customerName || i18n.t('customer') }} — {{ c.lastMessage | slice:0:60 }}</span>
          <span class="hint">{{ c.createdAt | date:'short' }}</span>
        </div>
        <div class="thread" *ngIf="messages.length">
          <div class="msg" *ngFor="let m of messages" [class.from-customer]="m.fromCustomer">{{ m.text }}</div>
        </div>
      </section>

      <!-- BOOKINGS -->
      <section *ngIf="tab === 'bookings'">
        <p *ngIf="!bookings.length" class="empty">{{ i18n.t('noBookings') }}</p>
        <div class="row" *ngFor="let b of bookings">
          <span>✅ {{ b.customerName }}</span>
          <span>{{ b.slotLabel }}</span>
        </div>
      </section>

      <!-- SETTINGS -->
      <section *ngIf="tab === 'settings'">
        <label class="fld">{{ i18n.t('geminiKey') }}</label>
        <input [(ngModel)]="geminiKey" placeholder="AIza..." />
        <p class="hint">{{ i18n.t('geminiHint') }}</p>
        <label class="fld">{{ i18n.t('welcomeMsg') }}</label>
        <input [(ngModel)]="welcomeMessage" />
        <button class="btn primary" (click)="saveSettings()">{{ i18n.t('save') }}</button>
        <span class="hint" *ngIf="saved"> ✔ {{ i18n.t('saved') }}</span>
      </section>
    </div>
    <p *ngIf="!me" class="empty">{{ i18n.t('loading') }}</p>
  `,
  styles: [`
    .dash { max-width:820px; margin:24px auto; padding:0 16px; }
    .dash-head { display:flex; justify-content:space-between; align-items:center; }
    .link-box { background:var(--primary-soft); border-radius:10px; padding:12px 16px; margin:12px 0; }
    .link-box code { direction:ltr; display:inline-block; background:var(--card); padding:4px 10px; border-radius:6px; margin-inline-start:8px; }
    .hint { color:var(--muted); font-size:13px; margin:6px 0 0; }
    .tabs { display:flex; gap:6px; margin:18px 0; flex-wrap:wrap; }
    .tabs button { background:var(--card); border:1px solid var(--border); color:var(--text); padding:8px 16px; border-radius:20px; cursor:pointer; }
    .tabs button.active { background:var(--primary); color:#fff; border-color:var(--primary); }
    .upload-btn { display:inline-block; background:var(--primary); color:#fff; padding:10px 20px; border-radius:10px; cursor:pointer; }
    .row { display:flex; justify-content:space-between; align-items:center; background:var(--card); border:1px solid var(--border); border-radius:10px; padding:12px 16px; margin-top:10px; }
    .empty { color:var(--muted); text-align:center; padding:32px 0; }
    .error { color:#e5484d; }
    .tag { font-style:normal; font-size:12px; background:var(--primary-soft); color:var(--primary); border-radius:10px; padding:2px 8px; }
    .tag.booked { background:#e5484d22; color:#e5484d; }
    .add-slot { display:flex; gap:8px; flex-wrap:wrap; }
    .add-slot input { flex:1; min-width:160px; padding:10px; border:1px solid var(--border); border-radius:8px; background:var(--bg); color:var(--text); }
    .add-slot .btn { margin-top:0; width:auto; }
    .fld { display:block; margin:14px 0 4px; color:var(--muted); font-size:14px; }
    section input { width:100%; padding:10px; border:1px solid var(--border); border-radius:8px; background:var(--bg); color:var(--text); box-sizing:border-box; }
    .btn { margin-top:16px; }
    .thread { margin-top:16px; background:var(--card); border-radius:10px; padding:14px; }
    .msg { background:var(--primary); color:#fff; border-radius:12px; padding:8px 12px; margin:6px 0; max-width:75%; white-space:pre-wrap; }
    .msg.from-customer { background:var(--border); color:var(--text); margin-inline-start:auto; }
  `]
})
export class DashboardComponent implements OnInit {
  me: any = null;
  tab = 'files';
  tabs = ['files', 'services', 'slots', 'conversations', 'bookings', 'settings'];
  files: any[] = []; slots: any[] = []; conversations: any[] = []; bookings: any[] = []; messages: any[] = [];
  services: any[] = []; svcEn = ''; svcAr = ''; svcPrice: number | null = null;
  slotLabel = ''; slotLabelEn = ''; slotLabelAr = ''; slotTime = '';
  geminiKey = ''; welcomeMessage = ''; saved = false;
  uploading = false; fileError = '';
  origin = window.location.origin;

  constructor(public i18n: I18nService, private api: ApiService, private router: Router) {}

  async ngOnInit() {
    try {
      this.me = await this.api.me();
      await Promise.all([this.loadFiles(), this.loadServices(), this.loadSlots(), this.loadConversations(), this.loadBookings()]);
      const s = await this.api.getSettings();
      this.welcomeMessage = s.welcomeMessage || '';
    } catch {
      this.router.navigate(['/auth']);
    }
  }

  async loadFiles() { this.files = await this.api.listFiles(); }
  async loadServices() { this.services = await this.api.listServices(); }
  async addService() {
    if (!this.svcEn && !this.svcAr) return;
    await this.api.addService(this.svcEn, this.svcAr, this.svcPrice || 0);
    this.svcEn = ''; this.svcAr = ''; this.svcPrice = null;
    await this.loadServices();
  }
  async delService(s: any) { await this.api.deleteService(s.id); await this.loadServices(); }
  async loadSlots() { this.slots = await this.api.listSlots(); }
  async loadConversations() { this.conversations = await this.api.listConversations(); }
  async loadBookings() { this.bookings = await this.api.listBookings(); }

  async onFile(e: any) {
    const file = e.target.files[0];
    if (!file) return;
    this.uploading = true; this.fileError = '';
    try { await this.api.uploadFile(file); await this.loadFiles(); }
    catch (err: any) { this.fileError = err?.error?.error || 'Upload failed'; }
    finally { this.uploading = false; e.target.value = ''; }
  }

  async delFile(f: any) { await this.api.deleteFile(f.id); await this.loadFiles(); }

  async addSlot() {
    if (!this.slotTime || (!this.slotLabelAr && !this.slotLabelEn)) return;
    const label = this.slotLabelAr || this.slotLabelEn;
    await this.api.addSlot(new Date(this.slotTime).toISOString(), label, this.slotLabelEn, this.slotLabelAr);
    this.slotLabelAr = ''; this.slotLabelEn = ''; this.slotTime = '';
    await this.loadSlots();
  }

  async delSlot(s: any) { await this.api.deleteSlot(s.id); await this.loadSlots(); }

  async openConv(c: any) { this.messages = await this.api.getMessages(c.id); }

  async saveSettings() {
    await this.api.saveSettings(this.geminiKey, this.welcomeMessage);
    this.geminiKey = ''; this.saved = true;
    setTimeout(() => this.saved = false, 2000);
  }

  async doLogout() { await this.api.logout(); this.router.navigate(['/']); }
}
