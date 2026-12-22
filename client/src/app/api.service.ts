import { Injectable } from '@angular/core';
import { HttpClient, HttpEventType } from '@angular/common/http';
import { firstValueFrom, map, filter, timeout } from 'rxjs';

@Injectable({ providedIn: 'root' })
export class ApiService {
  constructor(private http: HttpClient) {}

  register(businessName: string, type: string, email: string, password: string) {
    return firstValueFrom(this.http.post<any>('/api/auth/register', { businessName, type, email, password }));
  }
  login(email: string, password: string) {
    return firstValueFrom(this.http.post<any>('/api/auth/login', { email, password }));
  }
  logout() { return firstValueFrom(this.http.post('/api/auth/logout', {})); }
  me() { return firstValueFrom(this.http.get<any>('/api/me')); }

  listFiles() { return firstValueFrom(this.http.get<any[]>('/api/files')); }
  // Reports upload progress so a big file does not look frozen, and gives up after
  // two minutes instead of spinning forever on a stalled connection.
  uploadFile(file: File, onProgress?: (pct: number) => void) {
    const fd = new FormData();
    fd.append('file', file);
    return firstValueFrom(
      this.http.post<any>('/api/files', fd, { reportProgress: true, observe: 'events' }).pipe(
        timeout(120000),
        map((ev: any) => {
          if (ev.type === HttpEventType.UploadProgress && ev.total && onProgress) {
            onProgress(Math.round((ev.loaded / ev.total) * 100));
          }
          return ev;
        }),
        filter((ev: any) => ev.type === HttpEventType.Response),
        map((ev: any) => ev.body)
      )
    );
  }
  deleteFile(id: string) { return firstValueFrom(this.http.delete(`/api/files/${id}`)); }
  getFileChunks(id: string) { return firstValueFrom(this.http.get<any[]>(`/api/files/${id}/chunks`)); }

  listSlots() { return firstValueFrom(this.http.get<any[]>('/api/slots')); }
  addSlot(startsAt: string, label: string, labelEn?: string, labelAr?: string) {
    return firstValueFrom(this.http.post<any>('/api/slots', { startsAt, label, labelEn, labelAr }));
  }
  deleteSlot(id: string) { return firstValueFrom(this.http.delete(`/api/slots/${id}`)); }

  listServices() { return firstValueFrom(this.http.get<any[]>('/api/services')); }
  addService(nameEn: string, nameAr: string, priceEgp: number) {
    return firstValueFrom(this.http.post<any>('/api/services', { nameEn, nameAr, priceEgp }));
  }
  deleteService(id: string) { return firstValueFrom(this.http.delete(`/api/services/${id}`)); }
  updateService(id: string, nameEn: string, nameAr: string, priceEgp: number) {
    return firstValueFrom(this.http.put(`/api/services/${id}`, { nameEn, nameAr, priceEgp }));
  }

  listConversations() { return firstValueFrom(this.http.get<any[]>('/api/conversations')); }
  getMessages(id: string) { return firstValueFrom(this.http.get<any[]>(`/api/conversations/${id}/messages`)); }
  deleteConversation(id: string) { return firstValueFrom(this.http.delete(`/api/conversations/${id}`)); }
  listBookings() { return firstValueFrom(this.http.get<any[]>('/api/bookings')); }
  deleteBooking(id: string) { return firstValueFrom(this.http.delete(`/api/bookings/${id}`)); }

  getSettings() { return firstValueFrom(this.http.get<any>('/api/settings')); }
  saveSettings(geminiKey: string, welcomeMessage: string, notificationWhatsAppNumber?: string, clearGeminiKey = false) {
    return firstValueFrom(this.http.put('/api/settings', { geminiKey, welcomeMessage, notificationWhatsAppNumber, clearGeminiKey }));
  }
  pushKey() { return firstValueFrom(this.http.get<any>('/api/push/key')); }
  pushSubscribe(sub: any) { return firstValueFrom(this.http.post('/api/push/subscribe', sub)); }

  getPublicBusiness(slug: string) { return firstValueFrom(this.http.get<any>(`/api/public/${slug}`)); }
  sendChat(slug: string, conversationId: string | null, text: string) {
    return firstValueFrom(this.http.post<any>(`/api/public/${slug}/chat`, { conversationId, text }));
  }
}
