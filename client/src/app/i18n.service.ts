import { Injectable } from '@angular/core';

type Lang = 'ar' | 'en';

const DICT: Record<string, { ar: string; en: string }> = {
  appName: { ar: 'وكيل', en: 'Wakil' },
  tagline: { ar: 'موظف خدمة عملاء بالذكاء الاصطناعي لكل نشاط تجاري', en: 'An AI customer-service agent for every business' },
  heroSub: { ar: 'ارفع ملفاتك، حدد مواعيدك، وخلّي الوكيل يرد على عملائك ويحجز لهم — بالعربي والإنجليزي.', en: 'Upload your files, set your slots, and let the agent answer your customers and book for them, in Arabic and English.' },
  getStarted: { ar: 'ابدأ مجانًا', en: 'Start free' },
  login: { ar: 'دخول', en: 'Log in' },
  register: { ar: 'حساب جديد', en: 'Sign up' },
  logout: { ar: 'خروج', en: 'Log out' },
  businessName: { ar: 'اسم النشاط', en: 'Business name' },
  businessType: { ar: 'نوع النشاط', en: 'Business type' },
  clinic: { ar: 'عيادة', en: 'Clinic' },
  restaurant: { ar: 'مطعم', en: 'Restaurant' },
  store: { ar: 'متجر', en: 'Store' },
  other: { ar: 'أخرى', en: 'Other' },
  email: { ar: 'البريد الإلكتروني', en: 'Email' },
  password: { ar: 'كلمة السر', en: 'Password' },
  createAccount: { ar: 'إنشاء الحساب', en: 'Create account' },
  haveAccount: { ar: 'عندك حساب؟ دخول', en: 'Have an account? Log in' },
  needAccount: { ar: 'جديد هنا؟ اعمل حساب', en: 'New here? Sign up' },
  dashboard: { ar: 'لوحة التحكم', en: 'Dashboard' },
  files: { ar: 'الملفات', en: 'Files' },
  slots: { ar: 'المواعيد', en: 'Slots' },
  conversations: { ar: 'المحادثات', en: 'Chats' },
  bookings: { ar: 'الحجوزات', en: 'Bookings' },
  settings: { ar: 'الإعدادات', en: 'Settings' },
  services: { ar: 'الخدمات والأسعار', en: 'Services & prices' },
  serviceNameEn: { ar: 'اسم الخدمة بالإنجليزي', en: 'Service name (English)' },
  serviceNameAr: { ar: 'اسم الخدمة بالعربي', en: 'Service name (Arabic)' },
  servicePrice: { ar: 'السعر بالجنيه', en: 'Price (EGP)' },
  addService: { ar: 'إضافة خدمة', en: 'Add service' },
  noServices: { ar: 'مفيش خدمات لسه. ضيف خدماتك وأسعارها والوكيل هيرد بيها فورًا.', en: 'No services yet. Add your services and prices and the agent will answer from them.' },
  servicesHint: { ar: 'الأسعار دي اللي الوكيل بيستخدمها لما حد يسأل عن الأسعار — مش من الملفات.', en: 'The agent answers price questions from this list, not from the files.' },
  uploadPdf: { ar: 'رفع PDF', en: 'Upload PDF' },
  uploading: { ar: 'جاري الرفع', en: 'Uploading' },
  uploadFailed: { ar: 'الرفع مامشيش. جرّب تاني.', en: 'Upload failed. Try again.' },
  uploadTimeout: { ar: 'الرفع واخد وقت أطول من اللازم. اتأكد من النت وجرّب تاني.', en: 'The upload took too long. Check your connection and try again.' },
  noFiles: { ar: 'لسه مفيش ملفات. ارفع ملفات منتجاتك وأسعارك وأسئلتك الشائعة.', en: 'No files yet. Upload your product, price and FAQ documents.' },
  viewText: { ar: 'عرض النص المخزّن', en: 'View stored text' },
  hideText: { ar: 'إخفاء', en: 'Hide' },
  storedText: { ar: 'النص اللي الوكيل بيقراه فعليًا بعد قراءة الملف:', en: 'The text the agent actually reads after parsing the file:' },
  addSlot: { ar: 'إضافة ميعاد', en: 'Add slot' },
  slotLabel: { ar: 'اسم الميعاد بالعربي (مثال: الأحد 5 مساءً)', en: 'Slot label in Arabic (e.g. الأحد 5 مساءً)' },
  slotLabelEn: { ar: 'اسم الميعاد بالإنجليزي (مثال: Sunday 5 PM)', en: 'Slot label in English (e.g. Sunday 5 PM)' },
  slotTime: { ar: 'التاريخ والوقت', en: 'Date and time' },
  noSlots: { ar: 'مفيش مواعيد لسه.', en: 'No slots yet.' },
  booked: { ar: 'محجوز', en: 'Booked' },
  free: { ar: 'متاح', en: 'Free' },
  delete: { ar: 'حذف', en: 'Delete' },
  noConversations: { ar: 'مفيش محادثات لسه.', en: 'No conversations yet.' },
  noBookings: { ar: 'مفيش حجوزات لسه.', en: 'No bookings yet.' },
  customer: { ar: 'العميل', en: 'Customer' },
  slot: { ar: 'الميعاد', en: 'Slot' },
  date: { ar: 'التاريخ', en: 'Date' },
  publicLink: { ar: 'لينك الوكيل بتاعك', en: 'Your agent link' },
  publicLinkHint: { ar: 'شارك اللينك ده مع عملائك (هيبقى رقم الواتساب بتاعك لما نربط واتساب).', en: 'Share this link with your customers (it becomes your WhatsApp number once connected).' },
  geminiKey: { ar: 'مفتاح Gemini API (اختياري)', en: 'Gemini API key (optional)' },
  geminiHint: { ar: 'بالمفتاح الوكيل بيرد من ملفاتك بأسلوب طبيعي. من غير مفتاح، أو لو المفتاح غلط، أسئلة الملفات بتتحول للفريق.', en: 'With a key the agent answers your file questions in natural language. Without one, or with a wrong key, those questions go to the team.' },
  noKey: { ar: 'مفيش مفتاح Gemini متسجل — أسئلة الملفات هتتحول للفريق.', en: 'No Gemini key is set — file questions will be handed to the team.' },
  modelError: { ar: 'آخر محاولة رد من الموديل فشلت', en: 'Last model call failed' },
  keyOk: { ar: 'المفتاح شغال', en: 'Key works' },
  needsAnswer: { ar: 'محتاج رد', en: 'Needs an answer' },
  onlyNeedsAnswer: { ar: 'اعرض اللي محتاج رد بس', en: 'Only ones needing an answer' },
  visitor: { ar: 'زائر', en: 'Visitor' },
  notifWhatsApp: { ar: 'رقم واتساب لإشعارات الرد (اختياري)', en: 'WhatsApp number for handoff alerts (optional)' },
  notifHint: { ar: 'بيتبعت لما عميل يسأل سؤال الوكيل مش عارفه، وقانونيًا بس داخل نافذة 24 ساعة أو بقالب معتمد.', en: 'Sent when a customer asks something the agent cannot answer, and only when WhatsApp allows it: inside the 24-hour window or with an approved template.' },
  edit: { ar: 'تعديل', en: 'Edit' },
  confirmDelete: { ar: 'متأكد من الحذف؟', en: 'Delete this?' },
  priceInvalid: { ar: 'السعر لازم يكون أكبر من صفر.', en: 'The price must be greater than zero.' },
  slotBooked: { ar: 'الميعاد ده محجوز — الغي الحجز الأول.', en: 'This slot has a booking. Cancel the booking first.' },
  cancelBooking: { ar: 'إلغاء الحجز', en: 'Cancel booking' },
  confirmCancel: { ar: 'تأكيد إلغاء الحجز؟ الميعاد هيرجع متاح تاني.', en: 'Cancel this booking? The slot becomes free again.' },
  cancelFailed: { ar: 'مش عارف ألغي الحجز ده.', en: 'Could not cancel this booking.' },
  fileTooBig: { ar: 'الملف أكبر من 15 ميجا. قسّمه لملفات أصغر.', en: 'This file is larger than 15 MB. Split it into smaller PDFs.' },
  whatsappSoon: { ar: 'ربط رقم واتساب من الداشبورد لسه مش متاح. الردود بتوصل من صفحة العيادة العامة.', en: 'Connecting a WhatsApp number from the dashboard is not available yet. Replies work through the public clinic page.' },
  enablePush: { ar: 'فعّل إشعارات المتصفح', en: 'Enable browser notifications' },
  removeKey: { ar: 'إزالة المفتاح', en: 'Remove key' },
  removeKeyConfirm: { ar: 'إزالة المفتاح؟ الأسئلة هتتحول للفريق لحد ما تحط مفتاح جديد.', en: 'Remove the key? Questions go to the team until you add a new one.' },
  pushOn: { ar: 'الإشعارات متفعّلة على الجهاز ده', en: 'Notifications are on for this device' },
  pushDenied: { ar: 'المتصفح رفض الإشعارات — المحادثة هتفضل متعلّمة في القايمة', en: 'The browser refused notifications — the flagged conversation still shows in the list' },
  pushUnsupported: { ar: 'المتصفح ده مش بيدعم الإشعارات', en: 'This browser does not support notifications' },
  keyBad: { ar: 'المفتاح مش شغال', en: 'Key does not work' },
  welcomeMsg: { ar: 'رسالة الترحيب (اختياري)', en: 'Welcome message (optional)' },
  save: { ar: 'حفظ', en: 'Save' },
  saved: { ar: 'اتحفظ', en: 'Saved' },
  typeMessage: { ar: 'اكتب رسالتك...', en: 'Type your message...' },
  send: { ar: 'إرسال', en: 'Send' },
  online: { ar: 'متصل الآن', en: 'Online' },
  feature1t: { ar: 'بيعرف من ملفاتك', en: 'Learns from your files' },
  feature1d: { ar: 'ارفع PDFs فيها منتجاتك وأسعارك وسياساتك، والوكيل يرد منها مش من دماغه.', en: 'Upload PDFs with your products, prices and policies; the agent answers from them, not its imagination.' },
  feature2t: { ar: 'بيحجز مواعيد', en: 'Books appointments' },
  feature2d: { ar: 'حدد المواعيد المتاحة، والوكيل يعرضها على العميل ويسجل الحجز ويمنع التضارب.', en: 'Set available slots; the agent shows them, books them, and prevents double-booking.' },
  feature3t: { ar: 'لكل نشاط حسابه', en: 'Every business isolated' },
  feature3d: { ar: 'كل شركة ليها وكيلها وملفاتها ومحادثاتها المنفصلة تمامًا عن غيرها.', en: 'Each business gets its own agent, files and conversations, fully isolated.' },
  backHome: { ar: 'الرئيسية', en: 'Home' },
  demoNote: { ar: 'نسخة تجريبية', en: 'Demo version' },
  wrongLogin: { ar: 'بيانات الدخول مش صحيحة', en: 'Wrong email or password' },
  loading: { ar: 'جاري التحميل...', en: 'Loading...' },
};

@Injectable({ providedIn: 'root' })
export class I18nService {
  lang: Lang = (localStorage.getItem('wakil-lang') as Lang) || 'ar';

  constructor() { this.apply(); }

  t(key: string): string {
    return DICT[key]?.[this.lang] ?? key;
  }

  toggle() {
    this.lang = this.lang === 'ar' ? 'en' : 'ar';
    localStorage.setItem('wakil-lang', this.lang);
    this.apply();
  }

  apply() {
    document.documentElement.lang = this.lang;
    document.documentElement.dir = this.lang === 'ar' ? 'rtl' : 'ltr';
  }

  get isAr() { return this.lang === 'ar'; }
}

@Injectable({ providedIn: 'root' })
export class ThemeService {
  dark = localStorage.getItem('wakil-dark') === '1';

  constructor() { this.apply(); }

  toggle() {
    this.dark = !this.dark;
    localStorage.setItem('wakil-dark', this.dark ? '1' : '0');
    this.apply();
  }

  apply() {
    document.body.classList.toggle('dark', this.dark);
  }
}
