import { Injectable } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { firstValueFrom } from 'rxjs';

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
  uploadFile(file: File) {
    const fd = new FormData();
    fd.append('file', file);
    return firstValueFrom(this.http.post<any>('/api/files', fd));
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
