# CareNexus

**Smart Healthcare Management Platform with AI-Based Medical Report Analysis**

A doctor-chamber serial and live-queue system for Bangladesh, with an AI lab-report checker.
IUB CSE internship / final year project.

## Tech stack
- ASP.NET Core MVC (C#, .NET 10), Razor views + Bootstrap 5
- MongoDB Atlas (`MongoDB.Driver`)
- Cookie login with roles, BCrypt password hashing
- Gmail SMTP email sender (MailKit), ready for later use

## What's new in v23 — contact numbers + demo pictures
- **Doctors list:** each card shows the assistant's number for serials (tap to call on a phone) and a **View details** button
- **Doctor details page:** profile, chambers, and a Contact box (assistant, doctor, hospital). The doctor's own number shows **only if the doctor turns on** "Show my phone number to patients" in My Profile → Edit (off by default)
- **My Serial:** "Running late or can't come? Call …" button; **follow-up card:** Call button; **prescription print:** serial number in the header
- **Demo pictures:** drawn pictures in `wwwroot/img/demo` are given to doctors, assistants and patients who have no photo yet (a real uploaded photo is never replaced). Turn off with `"DemoPhotos": false` in `appsettings.json`.
- v22: time-based greeting on the patient dashboard and spacing fix

## What's new in v21 — medicines, follow-ups and insights
- **Prescription with medicine rows:** the doctor types the name and the dose (Morning / Noon / Night: 1 = take, 0 = skip, ½ and 2 work), how long (days / weeks / months / continue) and before/after meal. "+ Add medicine" adds a row. Names used before are suggested. The print is built from the rows automatically.
- **Food / diet advice** and a **follow-up date** (+7 / +14 / +1 month buttons) on every prescription
- **Patient reminders on the dashboard:** today's medicines with **Mark taken** / **Undo**, the next follow-up (with "Book serial"), and the doctor's food advice
- **My Medicines (patient):** a calendar per medicine (taken / missed / due today), doses taken, missed, course end and a score (%). A new prescription from the same doctor replaces the old one. No AI is used: the reminders come straight from the medicine rows.
- **Follow-ups (doctor):** pick a day and see every patient due, whether they booked a serial, and how well they took their medicines
- **My Insights (doctor):** patients seen (vs last month), average time per patient (from the timer), income, net income, patients-per-day chart, income vs expense with expense ratio, time with patients, by chamber, on-time %, no-show %, busiest day
- **Income & expenses (doctor):** add extra income or expenses (assistant payment, rent, travel ...) by hand; fees from the assistant are added automatically
- **Patient History:** search by date (From / To)
- New database collections: `DoseLogs` (doses marked taken) and `MoneyEntries` (doctor's income/expense). They are created by themselves.
- Old prescriptions (text only) still show and print as before; they just have no reminders.

## What's new in v7 — professional UI
- New public **home page** (`/`): hero, departments, how it works, doctors, report checker, call to action
- Dark sidebar with icons; phone menu (☰) that slides in
- Sticky top bar with date and user chip; footer
- Stat cards with coloured icons on every dashboard
- Patient dashboard: big "next serial" card + quick action tiles
- Admin dashboard: serials-per-day bar chart, today's status donut, collection bars per department (pure CSS, no chart library)
- Restyled tables, badges, forms, buttons, login/register, timer, prescription
- All styles in `wwwroot/css/healthcare.css`; icons in `Views/Shared/_Icon.cshtml`

## Features (v6)
- **Register:** patients sign up and verify their email with a 6-digit code (Gmail SMTP, MailKit)
- **Login:** pick a role (Patient, Doctor, Assistant, Admin) + ID or email + 4-digit password (BCrypt)
- **Patient:** dashboard, doctor list by department, take serial (department → doctor → date on a calendar → free 10-min slot → problem), My Serial with live "arrive by" time, cancel, prescriptions (view + print), AI report checker (Gemini reads the PDF/photo, CareNexus flags High/Low, Gemini explains in simple words), My Reports (saved report checks: view, print, delete)
- **Assistant:** add serial for walk-in / phone patients (new account made if needed), print prescription after the visit, live serial queue, Present / Absent (absent once → end of queue, twice → removed), consultation timer, fee entry, today's collections
- **Doctor:** today's patients with live times and collection, prescription notepad, patient history search, chamber schedule, sees the patient's latest report check on the prescription page
- **Admin:** dashboard by department, users (add doctor / assistant), departments, chamber schedules
- Starting data (5 departments, 5 doctors with 2 chambers each, 5 assistants) is added automatically on first run

## Demo accounts (password for all: `1234`)
Log in with the **ID** or the **email**. Added automatically when the app starts.
IDs: patients 1xx, doctors 2xx, assistants 3xx, admins 9xx. Every password is 4 digits.

| ID | Role | Name | Email |
|---|---|---|---|
| 901 | Admin | Hospital Admin | admin901@carenexus.com |
| 101 | Patient | Arman Islam | patient101@carenexus.com |
| 102 | Patient | Sadia Akter | patient102@carenexus.com |
| 103 | Patient | Rafiq Hasan | patient103@carenexus.com |
| 201 | Doctor | Dr. Rahman Khan (Cardiology) | doctor201@carenexus.com |
| 202 | Doctor | Dr. Nusrat Jahan (Medicine) | doctor202@carenexus.com |
| 203 | Doctor | Dr. Tanvir Ahmed (Pediatrics) | doctor203@carenexus.com |
| 204 | Doctor | Dr. Kamrul Hasan (Orthopedics) | doctor204@carenexus.com |
| 205 | Doctor | Dr. Farhana Islam (Dermatology) | doctor205@carenexus.com |
| 301 | Assistant | Assistant of Rahman Khan | assistant301@carenexus.com |
| 302 | Assistant | Assistant of Nusrat Jahan | assistant302@carenexus.com |
| 303 | Assistant | Assistant of Tanvir Ahmed | assistant303@carenexus.com |
| 304 | Assistant | Assistant of Kamrul Hasan | assistant304@carenexus.com |
| 305 | Assistant | Assistant of Farhana Islam | assistant305@carenexus.com |

New patients who register get the next ID (104, 105 ...). Doctors and assistants added by the admin get 206 / 306 ...

Remove the demo box on the login page before giving the app to a real hospital.

## One hospital per copy
CareNexus is sold to one hospital at a time. Change the hospital's name, address and phone in
`appsettings.json` → `"Hospital"` (no code changes). Many hospitals in one system is future work.

## Still to do
- Notifications, Azure deploy

## Run it locally
1. Open `CareNexus.slnx` in Visual Studio.
2. Right-click the project → **Manage User Secrets**, and add:
   ```json
   {
     "MongoDb": { "ConnectionString": "<atlas connection string>", "DatabaseName": "CareNexusDb" },
     "Email":   { "From": "<gmail address>", "AppPassword": "<16-letter gmail app password>" },
     "Gemini":  { "ApiKey": "<key from aistudio.google.com>" },
     "Admin":   { "Email": "<admin email>", "Password": "<admin password>" }
   }
   ```
3. Press **F5**.

Secrets are kept in User Secrets and are never committed to GitHub.
