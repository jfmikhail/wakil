import { Component, OnInit } from '@angular/core';
import { ActivatedRoute } from '@angular/router';
import { FormsModule } from '@angular/forms';
import { CommonModule } from '@angular/common';
import { I18nService } from '../i18n.service';
import { ApiService } from '../api.service';

interface ChatMsg { fromCustomer: boolean; text: string; }

@Component({
  standalone: true,
  imports: [FormsModule, CommonModule],
  template: `
    <div class="chat-page" *ngIf="business">
      <div class="chat-head">
        <div class="avatar">{{ business.name[0] }}</div>
        <div>
          <div class="name">{{ business.name }}</div>
          <div class="status">{{ i18n.t('online') }}</div>
        </div>
      </div>
      <div class="chat-body" #body>
        <div class="bubble" dir="auto" *ngFor="let m of msgs" [class.mine]="m.fromCustomer">{{ m.text }}</div>
        <div class="bubble typing" *ngIf="busy">…</div>
      </div>
      <div class="chat-input">
        <input [(ngModel)]="draft" [placeholder]="i18n.t('typeMessage')"
               (keyup.enter)="send()" />
        <button class="btn primary" (click)="send()">{{ i18n.t('send') }}</button>
      </div>
    </div>
  `,
  styles: [`
    .chat-page { max-width:560px; margin:0 auto; height:calc(100vh - 60px); display:flex; flex-direction:column; }
    .chat-head { display:flex; gap:12px; align-items:center; padding:14px 16px; border-bottom:1px solid var(--border); }
    .avatar { width:42px; height:42px; border-radius:50%; background:var(--primary); color:#fff; display:flex; align-items:center; justify-content:center; font-size:20px; font-weight:700; }
    .name { font-weight:700; }
    .status { color:#3ba55d; font-size:12px; }
    .chat-body { flex:1; overflow-y:auto; padding:16px; display:flex; flex-direction:column; gap:8px; }
    .bubble { background:var(--card); border:1px solid var(--border); color:var(--text); border-radius:14px 14px 14px 4px; padding:10px 14px; max-width:80%; white-space:pre-wrap; align-self:flex-start; }
    .bubble.mine { background:var(--primary); color:#fff; border:none; border-radius:14px 14px 4px 14px; align-self:flex-end; }
    [dir="rtl"] .bubble { border-radius:14px 14px 4px 14px; }
    [dir="rtl"] .bubble.mine { border-radius:14px 14px 14px 4px; }
    .typing { opacity:0.6; }
    .chat-input { display:flex; gap:8px; padding:12px 16px; border-top:1px solid var(--border); }
    .chat-input input { flex:1; padding:12px; border:1px solid var(--border); border-radius:24px; background:var(--card); color:var(--text); }
    .chat-input .btn { margin-top:0; width:auto; border-radius:24px; }
  `]
})
export class ChatComponent implements OnInit {
  slug = '';
  business: any = null;
  conversationId: string | null = null;
  msgs: ChatMsg[] = [];
  draft = '';
  busy = false;

  constructor(public i18n: I18nService, private api: ApiService, private route: ActivatedRoute) {}

  async ngOnInit() {
    this.slug = this.route.snapshot.paramMap.get('slug')!;
    this.conversationId = localStorage.getItem('wakil-conv-' + this.slug);
    this.business = await this.api.getPublicBusiness(this.slug);
    if (this.business?.welcomeMessage && !this.msgs.length) {
      this.msgs.push({ fromCustomer: false, text: this.business.welcomeMessage });
    }
  }

  async send() {
    const text = this.draft.trim();
    if (!text || this.busy) return;
    this.msgs.push({ fromCustomer: true, text });
    this.draft = '';
    this.busy = true;
    try {
      const res = await this.api.sendChat(this.slug, this.conversationId, text);
      this.conversationId = res.conversationId;
      localStorage.setItem('wakil-conv-' + this.slug, this.conversationId!);
      this.msgs.push({ fromCustomer: false, text: res.reply });
    } finally { this.busy = false; }
  }
}
