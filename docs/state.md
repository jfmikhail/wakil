# Wakil — where things stand

Written 22 December 2026, after the document-pipeline audit, the QA pass and the
three-step booking change. Read this before touching the app; it is the shortest
path from a cold start to knowing what is live.

## What the app is

Wakil is a customer-service agent a small business runs on its own WhatsApp
number and on a public chat link. It answers questions from the business's own
documents (prices, hours, doctors, policies), books appointments from the slots
the owner publishes, and hands a question to the team when it cannot answer it
honestly. It is a single ASP.NET API with an Angular dashboard, one SQLite
database per deployment, and one Gemini call per knowledge question.

Live tenant: slug `smile-clinic`, dashboard at `/dashboard`, login
`demo2@smile-clinic.com` / `demo123456`. It is a dental clinic demo with five
documents, ten services, ten slots and two bookings.

The WhatsApp side runs on a Kapso sandbox number, bound at startup from the
`Kapso:SandboxPhoneNumberId` environment variable to the tenant in
`Kapso:DemoTenantSlug`. The current sandbox phone number ID is
`597907523413541`. The webhook is `POST /api/whatsapp/kapso`, signed with
HMAC-SHA256 over the raw body using `Kapso:WebhookSecret`; without a valid
signature it answers 401.

## The parts that matter

**Service catalog → price answers.** `Service` rows (Arabic name, English name,
price) are the only source for price questions, so "بكام حشو" is answered from
the catalog, never from document search. `AgentBrain.MatchService` picks the
service a message is about: an exact name wins, then all of a service's words,
and a single generic word shared by two services ("checkup") deliberately
matches nothing so the full list is shown instead of a guess.

**Booking: service, then day, then time.** The conversation carries the state in
`Conversation.BookingStage` (`service` → `day` → `slot`), `PendingServiceId` and
`OfferedSlotIds`. `AgentBrain.ListSlotsReply` and friends are gone from the main
path: a booking request shows the catalog numbered, then the day question
(today / tomorrow / a typed date), then that service's slots on that day. The
pick number is resolved against `OfferedSlotIds` — the list the customer was
actually looking at — so numbering and booking cannot drift apart. If the
chosen day has no slot for that service, the reply says so and offers the next
day that does. Dates can be typed as `25/12`, `25-12-2026`, `25 ديسمبر`, or as a
weekday name. Slot times are stored in UTC and printed in clinic-local time
(`Clinic:TimeZone`, default `Africa/Cairo`) by `AgentBrain.WhenLabel`, with
Arabic weekdays and months and 12-hour ص/م. The confirmation carries service,
date and time.

**Handoff.** When the model cannot answer from the documents, or the model
itself says it will pass the question on, the conversation is flagged
(`NeedsAnswer`, `HandedOffQuestion`, `HandedOffAt`) and the customer gets the
handoff line instead of raw document text. A phone number the customer types is
saved on the conversation so the clinic can call back. The owner sees the flag
in the conversations tab and gets a web push if they enabled it
(`PushSubscriptions` table, `/api/push/key`, `/api/push/subscribe`,
`client/public/push-sw.js`). Email and Telegram notifications were considered
and rejected by the owner.

**Gemini key.** The key lives on the tenant. Saving settings tests it once and
reports three states in the dashboard (working, wrong, none). An empty key field
means "leave the stored key alone"; removing the key is its own confirmed action
(`clearGeminiKey`). This matters: before that fix, saving any other setting with
the key field empty wiped the key and every question silently fell back to the
handoff line. A model failure is recorded on the tenant (`GeminiLastError`) and
shown in Settings rather than swallowed.

**Documents.** Upload takes a PDF up to 15 MB (`POST /api/files`), extracts text
line-aware with PdfPig, and chunks by sentence with a maximum chunk length of
800 characters. `GET /api/files/{id}/chunks` returns the stored text so the
owner can see exactly what the agent reads. Uploads made before commit `dc83449`
kept run-on text and had to be re-uploaded; the five demo documents were
re-uploaded and verified line-identical. The client shows upload progress and
gives up after 120 seconds with a message.

**WhatsApp templates.** `docs/whatsapp-templates.md` holds the three message
bodies (booking confirmed, reminder, change) in the Arabic the owner wants. They
are written, not submitted: templates can only be created on a real WhatsApp
Business number, not on the sandbox.

## Deploying

Push to `main` on GitHub (`jfmikhail/wakil`), then open the Render dashboard for
service `srv-dc51g9nf3r2c73d5ae9g` and use Manual Deploy → Deploy latest commit.
Auto-deploy is off, so a push alone changes nothing. The client is compiled
inside the Docker build; a broken client build fails the deploy and leaves the
previous version serving.

The GitHub deploy token is in the vault as "GitHub PAT (wakil-deploy)". It is a
classic token on the `wakil-deploy-2026-12-22` entry, expiring 21 January 2027.
Regenerating it invalidates the old one immediately, so push right after
regenerating.

## The open decision: a real WhatsApp number

The clinic runs on a Kapso sandbox number today. A sandbox cannot send approved
templates and is not a professional number to hand a clinic's customers. Three
ways forward:

1. Coexistence — connect the number the clinic already uses in the WhatsApp
   Business app. The app keeps working, Meta pairs it with a QR code. Best fit
   for a clinic that already answers on WhatsApp.
2. A fresh SIM — a dedicated number verified by SMS or call.
3. Stay on the sandbox for the demo and connect a real number later.

All three go through Meta's embedded signup in Kapso and need: a Facebook
account with a Meta Business Portfolio, complete business information in Meta
(legal name, address, business phone, public HTTPS website), a payment method on
the Meta account, and display-name review. A number already on the personal
WhatsApp app must be deleted from WhatsApp first; a number in the WhatsApp
Business app does not.

Cost: Meta charges per delivered message, by category and country. For Egypt the
current list rates are about $0.0644 for marketing, $0.0036 for utility,
authentication and service, with 1,000 free service messages per number each
month; user-to-business messages are free. Kapso's own plan is Free (2,000
messages a month, 1 number) or Pro at $25 a month (100,000 messages, 3 numbers).
A second connected number needs Pro. The number the owner added, "El-Farah"
+1 201-277-8874, is a real WABA number but its status in Kapso reads "Payment
issue" — it will not send until Meta billing is settled.

## Known limits

- Render free tier sleeps after ~15 minutes and takes ~50 seconds to wake, while
  Kapso waits about 10 seconds for a webhook. A GitHub Action
  (`.github/workflows/keepalive.yml`) pings `/health` every 10 minutes to keep it
  warm. If that action is disabled, WhatsApp messages will be dropped.
- The Gemini key is on the free tier, so answer quality and rate limits are
  capped, and a busy day can produce model failures that show up as handoffs.
- The sandbox cannot send templates: no reminders, no re-engagement, no
  confirmation sent proactively. Everything today is a reply inside the
  customer's message window.
- Browser push only reaches the owner if they press "فعّل إشعارات المتصفح" in
  Settings; that has not been verified on a real device.
- The conversation language is fixed on the customer's first real message, so a
  customer who opens in English and switches to Arabic keeps English until a new
  conversation.
