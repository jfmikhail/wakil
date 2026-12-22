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
          {{ uploading ? i18n.t('uploading') + ' ' + uploadPct + '%' : i18n.t('uploadPdf') }}
          <input type="file" accept="application/pdf" hidden (change)="onFile($event)" />
        </label>
        <div class="bar" *ngIf="uploading"><div class="bar-fill" [style.width.%]="uploadPct"></div></div>
        <p class="error" *ngIf="fileError">{{ fileError }}</p>
        <p *ngIf="!files.length" class="empty">{{ i18n.t('noFiles') }}</p>
        <div class="row" *ngFor="let f of files">
          <span>📄 {{ f.fileName }} ({{ f.chunkCount }})</span>
          <span>
            <button class="ghost" (click)="togglePreview(f)">{{ openId === f.id ? i18n.t('hideText') : i18n.t('viewText') }}</button>
            <button class="ghost" (click)="delFile(f)">{{ i18n.t('delete') }}</button>
          </span>
        </div>
        <div class="stored" *ngIf="openId && openChunks.length">
          <p class="hint">{{ i18n.t('storedText') }}</p>
          <div *ngFor="let c of openChunks">
            <p class="hint">#{{ c.ordinal + 1 }} — {{ c.text.length }} chars</p>
            <pre>{{ c.text }}</pre>
          </div>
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
          <span>{{ i18n.lang === 'ar' ? (s.labelAr || s.label) : (s.labelEn || s.label) }}
            <span class="hint ts">{{ s.startsAt | date:'EEE d MMM, h:mm a' }}</span>
            <em class="tag" [class.booked]="s.isBooked">{{ s.isBooked ? i18n.t('booked') : i18n.t('free') }}</em></span>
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
        <p class="error" *ngIf="svcError">{{ svcError }}</p>
        <p *ngIf="!services.length" class="empty">{{ i18n.t('noServices') }}</p>
        <div class="row" *ngFor="let s of services">
          <span>{{ s.nameAr }} / {{ s.nameEn }}</span>
          <span><strong>{{ s.priceEgp }}</strong> {{ i18n.lang === 'ar' ? 'جنيه' : 'EGP' }}</span>
          <span>
            <button class="ghost" (click)="editService(s)">{{ i18n.t('edit') }}</button>
            <button class="ghost" (click)="delService(s)">{{ i18n.t('delete') }}</button>
          </span>
        </div>
      </section>

      <!-- CONVERSATIONS -->
      <section *ngIf="tab === 'conversations'">
        <label class="hint"><input type="checkbox" [(ngModel)]="onlyNeedsAnswer" /> {{ i18n.t('onlyNeedsAnswer') }}</label>
        <p *ngIf="!visibleConversations().length" class="empty">{{ i18n.t('noConversations') }}</p>
        <div *ngFor="let c of visibleConversations()">
          <div class="row" (click)="openConv(c)" style="cursor:pointer">
            <span dir="auto">💬 {{ c.customerName || ('#' + c.id.slice(0, 6)) }}
              <em class="tag booked" *ngIf="c.needsAnswer">{{ i18n.t('needsAnswer') }}</em>
              <span class="hint" *ngIf="c.customerPhone">📞 {{ c.customerPhone }}</span>
              — {{ c.lastMessage | slice:0:60 }}</span>
            <span>
              <span class="hint ts">{{ c.createdAt | date:'short' }}</span>
              <button class="ghost" (click)="$event.stopPropagation(); delConv(c)">{{ i18n.t('delete') }}</button>
            </span>
          </div>
          <div class="thread" *ngIf="openConvId === c.id && messages.length">
            <p class="hint" *ngIf="openConvQuestion">❓ {{ openConvQuestion }}</p>
            <div class="msg" dir="auto" *ngFor="let m of messages" [class.from-customer]="m.fromCustomer">{{ m.text }}</div>
          </div>
        </div>
      </section>

      <!-- BOOKINGS -->
      <section *ngIf="tab === 'bookings'">
        <p *ngIf="!bookings.length" class="empty">{{ i18n.t('noBookings') }}</p>
        <div class="row" *ngFor="let b of bookings">
          <span>✅ {{ b.customerName }}<span class="hint" *ngIf="b.phone"> · 📞 {{ b.phone }}</span></span>
          <span>{{ b.slotLabel }} <span class="hint ts">{{ b.startsAt | date:'EEE d MMM, h:mm a' }}</span></span>
          <button class="ghost" (click)="delBooking(b)">{{ i18n.t('cancelBooking') }}</button>
        </div>
      </section>

      <!-- SETTINGS -->
      <section *ngIf="tab === 'settings'">
        <p class="error" *ngIf="keyState === 'none'">⚠ {{ i18n.t('noKey') }}</p>
        <p class="ok" *ngIf="keyState === 'ok'">✓ {{ i18n.t('keyOk') }}</p>
        <p class="error" *ngIf="keyState === 'bad'">
          ⚠ {{ i18n.t('keyBad') }}<span *ngIf="keyError">: {{ keyError }}</span>
        </p>
        <label class="fld">{{ i18n.t('geminiKey') }}</label>
        <input type="password" autocomplete="off" [(ngModel)]="geminiKey" placeholder="AIza..." />
        <p class="hint">{{ i18n.t('geminiHint') }}</p>
        <button class="btn danger" *ngIf="keyState !== 'none'" (click)="removeKey()">{{ i18n.t('removeKey') }}</button>
        <label class="fld">{{ i18n.t('notifWhatsApp') }}</label>
        <input [(ngModel)]="notifNumber" placeholder="+20 100 000 0000" />
        <p class="hint">{{ i18n.t('notifHint') }}</p>
        <p class="hint">📵 {{ i18n.t('whatsappSoon') }}</p>
        <button class="btn" (click)="enablePush()">{{ i18n.t('enablePush') }}</button>
        <span class="hint" *ngIf="pushState">{{ pushState }}</span>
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
    .ts { direction:ltr; unicode-bidi:isolate; display:inline-block; }
    .tabs { display:flex; gap:6px; margin:18px 0; flex-wrap:wrap; }
    .tabs button { background:var(--card); border:1px solid var(--border); color:var(--text); padding:8px 16px; border-radius:20px; cursor:pointer; }
    .tabs button.active { background:var(--primary); color:#fff; border-color:var(--primary); }
    .bar { height:8px; background:var(--border); border-radius:6px; margin-top:10px; overflow:hidden; }
    .bar-fill { height:100%; background:var(--primary); transition:width .2s ease; }
    .upload-btn { display:inline-block; background:var(--primary); color:#fff; padding:10px 20px; border-radius:10px; cursor:pointer; }
    .row { display:flex; justify-content:space-between; align-items:center; background:var(--card); border:1px solid var(--border); border-radius:10px; padding:12px 16px; margin-top:10px; }
    .empty { color:var(--muted); text-align:center; padding:32px 0; }
    .error { color:#e5484d; }
    .ok { color:#2f9e44; }
    .tag { font-style:normal; font-size:12px; background:var(--primary-soft); color:var(--primary); border-radius:10px; padding:2px 8px; }
    .tag.booked { background:#e5484d22; color:#e5484d; }
    .add-slot { display:flex; gap:8px; flex-wrap:wrap; }
    .add-slot input { flex:1; min-width:160px; padding:10px; border:1px solid var(--border); border-radius:8px; background:var(--bg); color:var(--text); }
    .add-slot .btn { margin-top:0; width:auto; }
    .fld { display:block; margin:14px 0 4px; color:var(--muted); font-size:14px; }
    section input { width:100%; padding:10px; border:1px solid var(--border); border-radius:8px; background:var(--bg); color:var(--text); box-sizing:border-box; }
    .btn { margin-top:16px; }
    .btn.danger { background:#e5484d; color:#fff; border:1px solid #e5484d; margin-inline-start:8px; }
    .thread { margin-top:16px; background:var(--card); border-radius:10px; padding:14px; }
    .stored { margin-top:12px; background:var(--card); border:1px solid var(--border); border-radius:10px; padding:12px 16px; }
    .stored pre { direction:ltr; text-align:left; white-space:pre-wrap; word-break:break-word; font-size:12px; margin:6px 0 12px; color:var(--text); max-height:280px; overflow:auto; }
    .msg { background:var(--primary); color:#fff; border-radius:12px; padding:8px 12px; margin:6px 0; max-width:75%; white-space:pre-wrap; }
    .msg.from-customer { background:var(--border); color:var(--text); margin-inline-start:auto; }
  `]
})
export class DashboardComponent implements OnInit {
  me: any = null;
  tab = 'files';
  tabs = ['files', 'services', 'slots', 'conversations', 'bookings', 'settings'];
  files: any[] = []; slots: any[] = []; conversations: any[] = []; bookings: any[] = []; messages: any[] = [];
  services: any[] = []; svcEn = ''; svcAr = ''; svcPrice: number | null = null; svcError = '';
  slotLabel = ''; slotLabelEn = ''; slotLabelAr = ''; slotTime = '';
  geminiKey = ''; welcomeMessage = ''; saved = false;
  settings: any = null;
  keyState: 'none' | 'ok' | 'bad' = 'none'; keyError = '';
  openId = ''; openChunks: any[] = [];
  onlyNeedsAnswer = false; openConvQuestion = ''; notifNumber = ''; pushState = ''; openConvId = '';
  uploading = false; uploadPct = 0; fileError = '';
  origin = window.location.origin;

  constructor(public i18n: I18nService, private api: ApiService, private router: Router) {}

  async ngOnInit() {
    try {
      this.me = await this.api.me();
      await Promise.all([this.loadFiles(), this.loadServices(), this.loadSlots(), this.loadConversations(), this.loadBookings()]);
      const s = await this.api.getSettings();
      this.settings = s;
      this.welcomeMessage = s.welcomeMessage || '';
      this.notifNumber = s.notificationWhatsAppNumber || '';
      this.applyKeyState(s);
    } catch {
      this.router.navigate(['/auth']);
    }
  }

  async loadFiles() { this.files = await this.api.listFiles(); }
  async loadServices() { this.services = await this.api.listServices(); }
  async addService() {
    if (!this.svcEn && !this.svcAr) return;
    if (!this.svcPrice || this.svcPrice <= 0) { this.svcError = this.i18n.t('priceInvalid'); return; }
    this.svcError = '';
    await this.api.addService(this.svcEn, this.svcAr, this.svcPrice);
    this.svcEn = ''; this.svcAr = ''; this.svcPrice = null;
    await this.loadServices();
  }
  async delService(s: any) {
    if (!confirm(this.i18n.t('confirmDelete'))) return;
    await this.api.deleteService(s.id); await this.loadServices();
  }

  async editService(s: any) {
    const ar = prompt(this.i18n.t('serviceNameAr'), s.nameAr);
    if (ar === null) return;
    const en = prompt(this.i18n.t('serviceNameEn'), s.nameEn);
    if (en === null) return;
    const p = prompt(this.i18n.t('servicePrice'), String(s.priceEgp));
    if (p === null) return;
    const price = Number(p);
    if (!(price > 0)) { this.svcError = this.i18n.t('priceInvalid'); return; }
    try { await this.api.updateService(s.id, en, ar, price); this.svcError = ''; await this.loadServices(); }
    catch { this.svcError = this.i18n.t('priceInvalid'); }
  }

  async delConv(c: any) {
    if (!confirm(this.i18n.t('confirmDelete'))) return;
    await this.api.deleteConversation(c.id);
    if (this.openConvId === c.id) { this.openConvId = ''; this.messages = []; }
    await this.loadConversations();
  }
  async loadSlots() { this.slots = await this.api.listSlots(); }
  async loadConversations() { this.conversations = await this.api.listConversations(); }
  async loadBookings() { this.bookings = await this.api.listBookings(); }

  async onFile(e: any) {
    const file = e.target.files[0];
    if (!file) return;
    if (file.size > 15 * 1024 * 1024) {
      this.fileError = this.i18n.t('fileTooBig');
      e.target.value = '';
      return;
    }
    this.uploading = true; this.uploadPct = 0; this.fileError = '';
    try {
      await this.api.uploadFile(file, (pct: number) => this.uploadPct = pct);
      this.uploadPct = 100;
      await this.loadFiles();
    }
    catch (err: any) {
      this.fileError = err?.name === 'TimeoutError' ? this.i18n.t('uploadTimeout') : (err?.error?.error || this.i18n.t('uploadFailed'));
    }
    finally { this.uploading = false; e.target.value = ''; }
  }

  async delFile(f: any) { if (!confirm(this.i18n.t('confirmDelete'))) return; await this.api.deleteFile(f.id); if (this.openId === f.id) { this.openId = ''; this.openChunks = []; } await this.loadFiles(); }

  async togglePreview(f: any) {
    if (this.openId === f.id) { this.openId = ''; this.openChunks = []; return; }
    this.openId = f.id;
    this.openChunks = await this.api.getFileChunks(f.id);
  }

  async addSlot() {
    if (!this.slotTime || (!this.slotLabelAr && !this.slotLabelEn)) return;
    const label = this.slotLabelAr || this.slotLabelEn;
    await this.api.addSlot(new Date(this.slotTime).toISOString(), label, this.slotLabelEn, this.slotLabelAr);
    this.slotLabelAr = ''; this.slotLabelEn = ''; this.slotTime = '';
    await this.loadSlots();
  }

  async delSlot(s: any) {
    if (!confirm(this.i18n.t('confirmDelete'))) return;
    try { await this.api.deleteSlot(s.id); await this.loadSlots(); }
    catch (err: any) { this.fileError = err?.error?.error ? this.i18n.t('slotBooked') : this.i18n.t('confirmDelete'); }
  }

  visibleConversations() {
    return this.onlyNeedsAnswer ? this.conversations.filter((c: any) => c.needsAnswer) : this.conversations;
  }

  async openConv(c: any) {
    if (this.openConvId === c.id) { this.openConvId = ''; this.messages = []; return; }
    this.openConvId = c.id;
    this.messages = await this.api.getMessages(c.id);
    this.openConvQuestion = c.handedOffQuestion || '';
  }

  async delBooking(b: any) {
    if (!confirm(this.i18n.t('confirmCancel'))) return;
    try { await this.api.deleteBooking(b.id); await Promise.all([this.loadBookings(), this.loadSlots()]); }
    catch { this.fileError = this.i18n.t('cancelFailed'); }
  }

  async enablePush() {
    try {
      if (!('serviceWorker' in navigator) || !('PushManager' in window)) { this.pushState = this.i18n.t('pushUnsupported'); return; }
      const perm = await Notification.requestPermission();
      if (perm !== 'granted') { this.pushState = this.i18n.t('pushDenied'); return; }
      const reg = await navigator.serviceWorker.register('/push-sw.js');
      const key = (await this.api.pushKey() as any).publicKey as string;
      const sub = await reg.pushManager.subscribe({ userVisibleOnly: true, applicationServerKey: this.urlB64ToU8(key) });
      const j: any = sub.toJSON();
      await this.api.pushSubscribe({ endpoint: j.endpoint, p256dh: j.keys.p256dh, auth: j.keys.auth });
      this.pushState = this.i18n.t('pushOn');
    } catch (e) {
      this.pushState = this.i18n.t('pushDenied');
    }
  }

  urlB64ToU8(base64: string): Uint8Array {
    const pad = '='.repeat((4 - base64.length % 4) % 4);
    const b = (base64 + pad).replace(/-/g, '+').replace(/_/g, '/');
    const raw = atob(b);
    const out = new Uint8Array(raw.length);
    for (let i = 0; i < raw.length; i++) out[i] = raw.charCodeAt(i);
    return out;
  }

  applyKeyState(s: any) {
    if (!s || !s.hasGeminiKey) { this.keyState = 'none'; this.keyError = ''; return; }
    if (s.geminiLastError) { this.keyState = 'bad'; this.keyError = s.geminiLastError; return; }
    this.keyState = 'ok'; this.keyError = '';
  }

  async removeKey() {
    if (!confirm(this.i18n.t('removeKeyConfirm'))) return;
    await this.api.saveSettings('', this.welcomeMessage, this.notifNumber, true);
    this.geminiKey = '';
    this.settings = await this.api.getSettings();
    this.applyKeyState(this.settings);
  }

  async saveSettings() {
    const res: any = await this.api.saveSettings(this.geminiKey, this.welcomeMessage, this.notifNumber);
    this.geminiKey = ''; this.saved = true;
    this.settings = await this.api.getSettings();
    if (res && res.keyChecked) {
      this.keyState = res.keyOk ? 'ok' : 'bad';
      this.keyError = res.keyOk ? '' : (res.error || '');
    } else {
      this.applyKeyState(this.settings);
    }
    setTimeout(() => this.saved = false, 2000);
  }

  async doLogout() { await this.api.logout(); this.router.navigate(['/']); }
}
