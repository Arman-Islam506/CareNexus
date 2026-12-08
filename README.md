# CareNexus

Smart Healthcare Management Platform with AI-Based Medical Report Analysis.

CareNexus is a web app for doctor chambers in Bangladeshi hospitals. Patients book a serial online and watch a live queue, so they know when to come instead of waiting for hours at the hospital. The doctor's assistant runs the queue with a consultation timer, and every patient's estimated time moves with the real visits. The app also has digital prescriptions with medicine reminders, a doctor insights page, and an AI checker that reads a lab report and explains it in simple words.

This is my internship / final year project for the CSE program at Independent University, Bangladesh (IUB).

Live site: http://carenexus.runasp.net

## The problem

In many private chambers the doctor starts late and every patient is told to come at the same time. People sit in a crowded waiting room for two or three hours, and nobody can tell them when their turn will come. CareNexus gives each patient a 10-minute slot and then updates the expected time during the session, based on how long each visit really takes.

## Users and features

There are four roles. Everyone logs in with an ID or email and a 4-digit password, and the app opens the right dashboard for that account.

### Patient

- Sign up with an email verification code (6 digits, valid for 10 minutes)
- Dashboard with the next serial, today's medicines, the next follow-up and the doctor's food advice
- Doctor list with search, department filter and star ratings, and a doctor details page with contact numbers and patient reviews
- Reviews: after a finished visit, give the doctor 1 to 5 stars and a short comment (one review per doctor, can be edited or removed)
- Take a serial: department, doctor, date (today up to 7 days ahead), chamber, free 10-minute slot, problem
- My Serial: live serial number, people ahead, who is in the room now, and an "arrive by" time
- Cancel a serial that has not started
- Prescriptions: view and print
- My Doctors: every doctor you visited, visit count, follow-ups kept / late / missed, and the full visit history with each doctor
- My Medicines: mark each dose as taken, see a calendar of taken and missed doses and a score
- Report Checker: upload a lab report (PDF or photo) or type the values, and get High / Low / Normal flags with a short explanation
- My Reports: saved report checks to view, print or delete
- Profile with photo upload

### Doctor

- Today's patients for each chamber, with live times and today's collection
- Prescription form with medicine rows (name, morning / noon / night dose, days, before or after meal), diet advice and a follow-up date
- Sees the patient's latest report check and how well they took the last prescription
- Follow-ups: patients due on a day and whether they booked a serial
- Patient history with search by ID, name, phone, email or date range
- My Insights: patients per month, average time per patient, income and expenses, busiest day, no-show rate
- Chamber schedule
- Can choose to show or hide his own phone number to patients

### Assistant

- Serial queue for the doctor's chamber and date
- Present and Absent buttons. Absent once moves the patient to the end of the queue, absent twice removes them
- Start and stop the consultation timer, which drives everyone's estimated time
- Fee entry and today's collection
- Add Serial for walk-in or phone patients (creates a patient account if needed)
- Print a prescription for a patient who wants a paper copy

### Admin

- Dashboard with serials per day, today's status and numbers per department
- Users list (sorted by ID) with role filter and search, add doctor or assistant, edit any user (login ID, email, new password, personal and role details), delete one user or tick several and delete them together
- Departments with search, add and delete
- Chamber schedules (room, days, start and end time)
- Reviews: see all patient reviews, filter by doctor or stars, and delete rude or fake ones

## How the live queue works

1. Each patient books a fixed 10-minute slot (09:00, 09:10, 09:20 ...).
2. During the session the app walks through the queue in order. A finished visit moves the next start time to when it ended. The patient in the room is expected to finish 10 minutes after going in, or later if the visit is already running long. Every waiting patient after that gets 10 more minutes.
3. A patient's estimate is never earlier than their booked slot.
4. The patient sees an "arrive by" time, 15 minutes before the estimate.
5. Queue pages reload every 20 seconds.

So if one visit takes 15 minutes, everyone after it moves 5 minutes later on the patient, doctor and assistant pages.

The code is in `Services/QueueService.cs`.

## How the report checker works

1. The patient uploads a PDF or photo (up to 10 MB). The file is read in memory and never saved.
2. Google Gemini reads the test names, values, units and the normal range printed on the report. It is told not to return personal details.
3. CareNexus cleans the numbers (for example `2,50,000` becomes `250000`) and decides High, Low or Normal itself, using the printed range. If no range is printed, it uses a built-in table of normal adult ranges.
4. A value more than twice the upper limit, or under half the lower limit, shows a red warning to contact the doctor soon.
5. Gemini writes 4 to 6 plain sentences about the result, with no diagnosis and no medicine advice.
6. Every result says "This is not a diagnosis".

The free Gemini plan allows about 20 requests per model per day, and one check uses two. The app tries backup models when one is used up and retries when the server is busy. Typing the values works without AI.

The code is in `Services/GeminiService.cs` and `Services/ReportChecker.cs`.

## Tech stack

| Part | What I used |
|---|---|
| Framework | ASP.NET Core MVC, C#, .NET 10 |
| Pages | Razor views, HTML, CSS, JavaScript, Bootstrap 5 |
| Database | MongoDB Atlas (free M0 cluster), MongoDB.Driver 3.13.0 |
| Login | Cookie authentication with roles, 7-day session |
| Passwords | BCrypt.Net-Next 4.2.0 (work factor 12) |
| Email | MailKit 4.18.2 with Gmail SMTP |
| AI | Google Gemini API |
| Hosting | MonsterASP.NET (free plan, Web Deploy from Visual Studio) |
| Tools | Visual Studio Community, VS Code, GitHub, Postman, Lighthouse |

## Project structure

```
CareNexus/
├── Controllers/     one controller per role, plus Account, Profile and Home
├── Models/          classes saved in MongoDB (User, Serial, Chamber, Prescription ...)
├── Services/        the main logic: queue, booking, AI, email, medicine tracker, insights
├── Views/           Razor pages, one folder per controller, shared parts in Views/Shared
├── wwwroot/         CSS, JavaScript, images, uploaded profile photos
├── Program.cs       app setup: database, login cookie, services, routes
└── appsettings.json hospital name and AI model names (no secrets)
```

Main files:

| File | What it does |
|---|---|
| `Services/QueueService.cs` | Builds the live queue and estimated times; Present, Absent, timer and fee actions |
| `Services/BookingService.cs` | Free slots and saving a new serial |
| `Services/GeminiService.cs` | Sends the report to Gemini, flags values, gets the explanation |
| `Services/MedicineTracker.cs` | Today's medicines, taken and missed doses, medicine score |
| `Services/InsightsService.cs` | Numbers for the doctor's My Insights page |
| `Services/DbSetup.cs` | Creates indexes and demo data when the app starts |
| `Services/Clock.cs` | Bangladesh time (UTC+6) and date formatting |
| `Services/Db.cs` | All MongoDB collections and small lookup helpers |

## Database

MongoDB with 9 collections. They are created automatically the first time data is saved.

| Collection | Holds |
|---|---|
| `Users` | All accounts (patients, doctors, assistants, admins) |
| `Departments` | Hospital departments |
| `Chambers` | When and in which room a doctor sits |
| `Serials` | Booked serials, status, timer start and end, fee |
| `Prescriptions` | Diagnosis, medicine rows, advice, diet, follow-up date |
| `ReportChecks` | Saved report check results (values only, no files) |
| `DoseLogs` | Medicine doses a patient marked as taken |
| `MoneyEntries` | Extra income and expenses a doctor adds by hand |
| `Reviews` | Star rating (1 to 5) and comment from a patient for a doctor, one per patient per doctor |

Email and login ID have unique indexes.

## Run it on your PC

You need Visual Studio 2022 or later (Community is fine) with the ASP.NET workload, the .NET 10 SDK, and a MongoDB Atlas account.

1. Open `CareNexus.slnx` in Visual Studio.
2. Right-click the project, choose Manage User Secrets, and add:

   ```json
   {
     "MongoDb": { "ConnectionString": "<your Atlas connection string>", "DatabaseName": "CareNexusDb" },
     "Email":   { "From": "<gmail address>", "AppPassword": "<16-letter Gmail app password>" },
     "Gemini":  { "ApiKey": "<key from aistudio.google.com>" }
   }
   ```

3. In MongoDB Atlas, add your IP address under Network Access.
4. Press Ctrl+F5.

On first start the app creates the demo departments, doctors, assistants and patients. Email and Gemini are optional: without them the app still runs, but sign-up codes and AI reading won't work.

## Demo accounts

The login page has two tabs. "Log in" is the clean form for real users: just the ID or email and the password, and the app finds the role from the account. "Demo" shows the role buttons and the list of demo accounts below. Set `"DemoLogin": false` in `appsettings.json` to hide the demo tab for a real hospital.

Password for all demo accounts: `1234`. You can use the ID or the email. These accounts are created on a new, empty database.

| ID | Role | Name |
|---|---|---|
| 901 | Admin | Hospital Admin |
| 101, 102, 103 | Patient | Tahmid Rahman, Sadia Akter, Rafiq Hasan |
| 201 | Doctor | Dr. Rahman Khan (Cardiology, 4 PM to 10 PM) |
| 202 | Doctor | Dr. Nusrat Jahan (Medicine, 9 AM to 2 PM) |
| 203 | Doctor | Dr. Tanvir Ahmed (Pediatrics, 3 PM to 9 PM) |
| 204 | Doctor | Dr. Kamrul Hasan (Orthopedics, 10 AM to 4 PM) |
| 205 | Doctor | Dr. Farhana Islam (Dermatology, 5 PM to 10 PM) |
| 301 to 305 | Assistant | One for each doctor above (301 works for 201, and so on) |

New patients get the next free ID (104, 105 ...). Doctors and assistants added by the admin get 206, 306 and so on.

## Setting it up for a hospital

Each hospital gets its own copy. Its name, address and phone are in `appsettings.json`:

```json
"Hospital": {
  "Name": "CareNexus General Hospital",
  "Address": "Dhanmondi, Dhaka",
  "Phone": "09610-000000"
}
```

The theme colour is `--teal` at the top of `wwwroot/css/healthcare.css`. Demo pictures for users without a photo can be turned off with `"DemoPhotos": false`, and the demo login tab with `"DemoLogin": false`.

## Deployment

The live site runs on MonsterASP.NET (free plan, EU datacenter). I publish from Visual Studio with the site's Web Deploy profile. The secret keys live in an `appsettings.Production.json` file on the server, created through the host's file manager, so they never go to GitHub. MongoDB Atlas allows connections from any IP (`0.0.0.0/0`) because the host's IP can change.

HTTPS is on (free certificate from the host), and the app sends every http:// visitor to https://. The login cookie only travels over HTTPS.

When publishing, keep "Exclude files from the App_Data folder" ticked in the publish settings. The app keeps its cookie keys in `App_Data/keys` on the server; if that folder is deleted, users get an HTTP 400 error on their next login until they reload the page.

## Security

- Passwords and email codes are stored as BCrypt hashes
- Every page checks the user's role, and every record is checked to belong to the logged-in user (a patient can't open another patient's prescription, an assistant can only change his own doctor's serials)
- All forms use antiforgery tokens
- The login cookie is HttpOnly
- Wrong ID and wrong password show the same message, so accounts can't be guessed
- Secrets are kept in User Secrets locally and in a server-only file on the host
- Uploaded reports are never saved, and the AI is told not to return names or other personal details

## Testing

| Test | Result |
|---|---|
| Functional test cases (all 4 roles, queue, AI, printing) | 25 of 25 passed |
| Postman API checks (login page, protected pages, form token) | 5 of 5 passed |
| Lighthouse on the login page (mobile) | Performance 98, Accessibility 91, Best Practices 100, SEO 90 |

## Limitations and future work

Current limits: free hosting on a single server, the free MongoDB tier (512 MB), the Gemini free daily limit, and pages that refresh every 20 seconds instead of updating instantly.

Planned next: Google sign-in, SMS and push reminders, a "doctor is running late" message, Bangla language, letting the patient confirm the AI values before the check, more than one hospital in one system with a head-office panel, real-time updates with SignalR, and pharmacy integration so prescribed medicines are ready when the patient arrives.

## Author

Arman Islam Seam, CSE, Independent University, Bangladesh.
GitHub: https://github.com/Arman-Islam506/CareNexus
