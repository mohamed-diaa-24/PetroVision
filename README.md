# PetroVision 360

Safety intelligence platform for petroleum facilities.
Backend: ASP.NET Core Web API (3-tier: API / BLL / DAL), EF Core + SQL Server, JWT.

## Structure

- `src/PetroVision.API` - Presentation layer (controllers)
- `src/PetroVision.BLL` - Business logic layer (services, DTOs)
- `src/PetroVision.DAL` - Data access layer (entities, DbContext)
- `tests/PetroVision.BLL.Tests` - Unit tests for the business rules (services on SQLite in memory)
- `tests/PetroVision.API.IntegrationTests` - The real API over HTTP (`WebApplicationFactory`) on SQLite + demo seed

## Run

```bash
dotnet ef database update --project src/PetroVision.DAL --startup-project src/PetroVision.API   # optional, Development migrates on start
dotnet run --project src/PetroVision.API
```

Swagger: `/swagger` (Development). Seeded accounts: manager `1001` / `Manager@123`,
agent `4710` / `Agent@123`, owner `1002` / `Owner@123` (login accepts employee ID or email).
`src/PetroVision.API/PetroVision.API.http` has a sample request for every area.

## Tests

```bash
dotnet test
```

No SQL Server, Docker or AI engine needed: both projects use SQLite in memory.

- **Unit tests** call the services directly with fakes (`FakeCurrentUser`, `RecordingEventNotifier`,
  `FakeEmailSender`) and a `FakeTimeProvider`, so cooldowns and expiry times are tested without waiting.
  Services read the clock through the injected `TimeProvider`; never call `DateTime.UtcNow` in a service.
- **Integration tests** run the real pipeline (JWT, policies, `X-Api-Key`, multipart, evidence files, Swagger).
  `PetroVisionApiFactory` swaps SQL Server for SQLite and loads the same seed data as Development.

## Run with Docker (API + SQL Server + AI engine + web frontend)

With the AI repo (`..\PetroVision-AI-engine`) and the frontend repo (`..\PetroVision-frontEnd`) cloned next to this one:

```bash
copy .env.example .env        # fill in the passwords and the API key
docker compose up --build
```

**Cameras are added in the web app, not in `.env`.** The AI engine asks the API for every camera
(`GET /api/Detections/cameras`, every 15 s) and watches each one with the models turned on for it. Add, edit,
pause or remove a camera in **Configuration** and the engine follows; each camera shows Online once the engine
reads its stream. One engine watches the whole site; how many cameras it keeps up with depends on the machine.

**USB webcam (Linux only):** set `LOCAL_CAMERA_ID` (the camera's id in the web app) and
`LOCAL_CAMERA_SOURCE=/dev/video0` in `.env`, and add the override file:

```bash
docker compose -f docker-compose.yml -f docker-compose.usbcam.yml up --build
```

Then open **http://localhost:3000** (the web app). Its nginx forwards `/api` and `/hubs` to the API,
so the browser sees a single origin. To run only the web app and the API (no camera / AI engine):
`docker compose up --build frontend`.

The API trusts `X-Forwarded-For` only from the networks in `ReverseProxy:TrustedNetworks`
(compose sets Docker's `172.16.0.0/12`), so the per-IP login rate limit sees each real user.
Outside Docker the setting is empty and the header is ignored.

The old test pages in `frontend/` (`live-view.html`) still work. See [PetroVision_Backend_Progress.md](PetroVision_Backend_Progress.md#ai-engine-integration) for the AI integration.

## E-mail

Account approvals, rejections and password reset codes use branded HTML e-mails with plain-text versions.
After approval is saved, the applicant receives their assigned role and department. Configure the public sign-in URL to include a sign-in button in the approval email.

| Setting | Where | Default |
|---|---|---|
| `Email:Username` | `.env` → `EMAIL_USERNAME` | empty (e-mails go to the log) |
| `Email:Password` | `.env` → `EMAIL_APP_PASSWORD` | empty |
| `Email:SignInUrl` | `.env` → `FRONTEND_SIGN_IN_URL` | empty (no button). Set the web app's HTTPS sign-in URL, such as `https://petrovision.example.com/sign-in`. |
| `Email:Host` / `Port` / `EnableSsl` | appsettings or env | `smtp.gmail.com` / `587` / `true` |
| `Email:FromName` | appsettings or env | `PetroVision 360` |

**Gmail:** turn on 2-Step Verification on the sending account, create an App Password at
https://myaccount.google.com/apppasswords and put it in `.env` (never the real account password, never in git).
A personal Gmail account sends up to about 500 e-mails a day, enough for the project; use SendGrid / Amazon SES
(only the settings change) for production.

Without credentials (local runs, tests) `LoggingEmailSender` writes the e-mail to the log:

```bash
docker compose logs api | grep -A3 "password reset code"
```

If sending fails, the API logs the error and still answers forgot-password normally, so an outage cannot reveal
which accounts exist; the user can ask for a new code after a minute.

## Endpoints

| Area | Endpoints | Who |
|---|---|---|
| Auth | `POST login`, `POST signup`, `GET/PUT me`, `POST change-password`, `POST forgot-password`, `POST reset-password` | public / signed in |
| Departments | `GET /api/Departments`, `GET /api/Departments/{id}`, `POST`, `PUT {id}`, `DELETE {id}` | Owner |
| Managers | `GET /api/Managers`, `GET /api/Managers/{id}`, `POST`, `PUT {id}`, `DELETE {id}`, `POST {id}/reactivate` | Owner |
| Dashboard | `GET /api/Dashboard` (department: counters, latest events, camera health, setup state, manager's pending requests; no stream addresses), `GET /api/Dashboard/owner` | Staff / Owner |
| Cameras | `GET`, `GET {id}`, `GET {id}/live` (AI live view), `POST`, `PUT {id}`, `PUT {id}/models`, `PATCH {id}/mute`, `DELETE {id}` (soft), `POST test-connection` | Staff, ManageCameras, EditModelSettings |
| Camera requests | `POST`, `GET mine`, `GET {id}`, `GET ?status=`, `POST {id}/approve`, `POST {id}/reject` | Staff / Manager |
| Alerts | `GET`, `GET page`, `GET {id}`, `POST {id}/acknowledge`, `POST {id}/dismiss`, `POST {id}/escalate` | Staff |
| Incidents | `GET`, `GET page`, `GET {id}`, `GET assignees`, `POST`, `POST {id}/acknowledge`, `POST {id}/close`, `POST {id}/reassign` | Staff (Owner read-only) |
| Sign-up requests | `GET`, `GET {userId}`, `POST {userId}/approve`, `POST {userId}/reject`, `POST {userId}/route` | Owner for all requests and routing / Manager for agent requests assigned to their department |
| Agents | `GET`, `GET {id}`, `POST`, `PUT {id}/permissions`, `PUT permissions` (several agents in one save), `POST {id}/end-service`, `POST {id}/reactivate` | Manager |
| Activity | `GET mine`, `GET team` | signed in / Manager, Owner, ViewTeamLogs |
| Analytics | `GET ?days=7&departmentId=` | Manager / Owner |
| Announcements | `GET`, `POST`, `POST {id}/seen`, `PATCH {id}/pin`, `DELETE {id}` | Staff / PostAnnouncements |
| Handovers | `GET`, `POST`, `POST {id}/read` | Staff |
| Detections | `POST` (JSON or multipart with `snapshot`), `POST heartbeat`, `GET config/{cameraId}` | AI engine (`X-Api-Key`) |
| Evidence | `GET /api/Evidence/{day}/{file}` (snapshot images) | Staff of the department / Owner for incidents |
| Real-time | SignalR hub `/hubs/events` (see [PetroVision_Backend_Progress.md](PetroVision_Backend_Progress.md)) | signed in |

Notes:
- Owners manage departments and managers. A department can be deleted only when it has no linked staff, cameras or operational history. Deactivating a manager preserves their record and ends their access. Created managers use the normal Forgot password flow with their work email to set their first password.
- Public sign-up accepts identity and password. The owner creates facility departments and approves new accounts with an explicit role and department, or routes Safety Agent requests to an active department manager. Pending accounts cannot sign in. On upgrade, legacy pending assignments are cleared for owner review.
- Every token carries a security stamp; changing permissions, status or password signs the user out.
- Cameras are soft-deleted so alert / incident history is never lost.
- **Muting a camera** (`PATCH /api/Cameras/{id}/mute` with `durationMinutes` 15-720 and a `reason`) pauses its
  **PPE alerts only**, until a set time. Fire, smoke and falls are life-safety events and are never paused.
  The mute ends by itself (the watchdog logs it as done by the system); who muted, why and until when is in the
  activity log. A camera with no PPE model cannot be muted. Rules: `PetroVision.BLL/Rules/MuteRules.cs`.
- **Stream URL** is required when adding or editing a camera (and for camera add requests): a full `rtsp`,
  `rtsps`, `rtmp`, `http` or `https` address. The connection test uses the same rule, so a URL that passes the
  test can always be saved. Rules: `PetroVision.BLL/Rules/StreamUrlRules.cs`.
- **Live monitoring:** `GET /api/Cameras/live?page=1&pageSize=9&filter=All|Warning|Incident|Offline&search=` pages,
  filters and counts in the database (page size up to 48); `GET /api/Cameras/{id}/overview` adds the camera's last
  10 events. Pictures come from the AI engine (`AiEngine:Url`, set by docker compose): `GET /api/Cameras/{id}/snapshot`
  is kept one second and shared by every viewer (the engine is asked at most once per camera per second), and
  `GET /api/Cameras/{id}/live` relays the engine's stream at 12 fps unless the camera has its own live URL.
- **Media tokens:** `<img src>` cannot send a header, so pictures and video take `?access_token=`. Put a
  `POST /api/Auth/media-token` token there (10 minutes, opens pictures and video only), not the session token.
- **Camera passwords:** the stream address is returned in full only to managers and agents with `ManageCameras`;
  everyone else (and every SignalR event) gets it with the password masked (`rtsp://admin:***@10.0.0.9/...`).
- A camera is Online only while the AI engine reports it (heartbeat every 10 s). `CameraWatchdogService` marks
  it Offline after `CameraHealth:OfflineAfterSeconds` (45 s) of silence and pushes `CameraStatusChanged`, so a
  crashed engine or a lost network shows on the dashboard. With no AI engine running, the demo cameras go
  Offline after 45 s; that is the correct state.
- Password reset codes are e-mailed through SMTP (see [E-mail](#e-mail)); without credentials they go to the API log.
