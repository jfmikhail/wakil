# WhatsApp message templates for Wakil (ready to submit, nothing submitted yet)

Templates are only needed for messages the **business starts**, or sends more than 24 hours
after the customer's last message. Replies inside a live conversation stay free-form and need
no template. The sandbox number cannot send templates at all, so these are written now and
submitted the day a production WhatsApp Business number is connected.

All three are `UTILITY` (appointment related), which Meta prices below marketing. Each has an
English and an Arabic version; a template is approved per language.

Meta reviews each template; typical turnaround is minutes to a few hours, occasionally a day.
Placeholders use named parameters.

---

## 1. Booking confirmation (`booking_confirmation`)

When: the booking is saved but the customer has gone quiet (no message in the last 24 hours),
so a normal reply would be refused.

EN (`en_US`)
```
Hi {{customer_name}}, your appointment at {{business_name}} is confirmed for {{slot}} on {{date_time}}. Reply here if you need to change it.
```
Example values: customer_name=Ahmed, business_name=Smile Clinic, slot=Dental cleaning, date_time=Wednesday 23 December, 12:00 PM

AR (`ar`)
```
أهلاً {{customer_name}}، ميعادك في {{business_name}} اتأكد: {{slot}} يوم {{date_time}}. لو محتاج تغيّره رد على الرسالة دي.
```
Example values: customer_name=أحمد، business_name=عيادة سمايل، slot=تنظيف الأسنان، date_time=الأربعاء 23 ديسمبر، 12 الضهر

---

## 2. Appointment reminder, 24 hours before (`appointment_reminder_24h`)

When: scheduled job the day before the appointment. This is the one that actually reduces
no-shows.

EN (`en_US`)
```
Reminder: your appointment at {{business_name}} is tomorrow, {{date_time}}, for {{slot}}. Reply 1 to confirm or 2 to reschedule.
```
AR (`ar`)
```
تذكير: ميعادك في {{business_name}} بكرة {{date_time}}، {{slot}}. رد 1 للتأكيد أو 2 للتأجيل.
```

---

## 3. Cancellation / reschedule notice (`appointment_cancelled`)

When: the business cancels or moves an appointment and the customer is outside the window.

EN (`en_US`)
```
Hi {{customer_name}}, your appointment at {{business_name}} on {{date_time}} has been {{change_type}}. {{next_step}}
```
Example: change_type=cancelled, next_step=Reply here and we will find you another slot.

AR (`ar`)
```
أهلاً {{customer_name}}، ميعادك في {{business_name}} يوم {{date_time}} ات{{change_type}}. {{next_step}}
```
Example: change_type=ألغى، next_step=رد على الرسالة دي ونحددلك ميعاد تاني.

---

## What submission will need

- A production WhatsApp Business Account with a verified number (Kapso sandbox numbers cannot
  send or sync templates).
- Business verification on the WABA, which is also what raises messaging limits.
- One submission per template per language; Meta may ask for a sample value for each placeholder
  (already written above).
- Meta charges per delivered template message; Kapso passes the fee through at cost.

## What Wakil needs when that happens

The send path is already in place (`KapsoWhatsAppSender`); a template send is a different
payload (`type: "template"` with `name`, `language` and `components`) on the same endpoint.
Nothing in the code changes for the in-conversation replies.

---

## Handoff alert to the owner (not submitted yet)

Sent to the number the owner sets in Settings when a customer asks something the agent
cannot answer. WhatsApp only allows free text inside the 24-hour customer window, so this
needs an approved **utility** template once a real WABA exists; until then the dashboard
flag and web push carry it.

Name suggestion: `handoff_needs_answer`

- Language: `ar`
- Category: Utility
- Body:

```
عميل بيسأل سؤال محتاج رد من الفريق.
السؤال: {{1}}
رقم العميل: {{2}}
الاسم: {{3}}
افتح المحادثة: {{4}}
```

Parameters: the customer's question, the captured phone number (or "-"), the name (or "زائر"),
and the conversation link.
