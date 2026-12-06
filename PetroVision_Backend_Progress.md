# PetroVision 360 · Backend progress

Project guide for the backend team. The endpoint list lives in [README.md](README.md);
this file tracks features that need more explanation.

## Real-time events (SignalR)

Status: done. Server -> client only: clients receive events and never call hub methods.

### Hub

| | |
|---|---|
| URL | `/hubs/events` (e.g. `http://localhost:5187/hubs/events`) |
| Auth | the same JWT as the REST API. The browser client sends it as `?access_token=` (accepted only for `/hubs`) |
| No / invalid / disabled-user token | negotiate returns **401** |
| CORS | existing `Frontend` policy (any origin, no credentials). Connect with `withCredentials: false` |
| Enums | sent as strings, exactly like REST (`"PPE"`, `"Online"`, ...) |
| JSON | camelCase, same DTOs as the REST responses |

### Groups

On connect the hub puts the connection in one group, from the token claims:

| Role | Group |
|---|---|
| Manager, Agent | `dept-{department}` |
| Owner | `owners` |
| anything else (e.g. no department) | connection aborted |

### Events

| Event | Sent when | Payload | Goes to |
|---|---|---|---|
| `AlertCreated` | AI detection (PPE) creates an alert | `AlertDto` | `dept-{id}` |
| `AlertUpdated` | alert acknowledged or dismissed; escalated while still `New` | `AlertDto` | `dept-{id}` |
| `IncidentCreated` | AI detection (Fall / Fire), manual create, alert escalation | `IncidentDto` | `dept-{id}` + `owners` |
| `IncidentUpdated` | incident acknowledged, closed or reassigned | `IncidentDto` | `dept-{id}` + `owners` |
| `CameraStatusChanged` | camera health really changes (detection or heartbeat), e.g. Offline -> Online | `{ cameraId, health, lastSeenAt }` | `dept-{id}` |
| `CamerasChanged` | camera created, edited, models changed, muted/unmuted, deleted, or changed by an approved camera request | `{ action, cameraId, camera }`, action = `created` / `updated` / `deleted`, `camera` is `null` on delete | `dept-{id}` |
| `TeamRequestsChanged` | an agent sign-up request was sent, approved or rejected; a camera request was sent, approved or rejected | `{ kind }`, kind = `signup` / `camera` (no personal data: reload the counters) | `dept-{id}` |

The Owner never receives alert or camera events (read-only, incidents only).

Rules in the code:
- Events are sent only after `SaveChangesAsync` succeeded.
- A failed push is logged and never fails the HTTP request or the detection
  (`EventNotifierExtensions.TryNotifyAsync` in the BLL, plus a try/catch in `SignalREventNotifier`).
- Repeating the same heartbeat sends nothing; only a health transition does.

### Where things live

| Layer | File |
|---|---|
| BLL contract | `src/PetroVision.BLL/Interfaces/IEventNotifier.cs`, `CameraChangeActions.cs` |
| Emit points | `DetectionService`, `AlertService`, `IncidentService`, `CameraService`, `CameraRequestService` |
| Hub, groups, event names, payloads | `src/PetroVision.API/Hubs/` (`EventsHub`, `EventGroups`, `EventNames`, `*Payload`) |
| SignalR implementation | `src/PetroVision.API/Services/SignalREventNotifier.cs` |
| Wiring (`AddSignalR`, JSON enums, `MapHub`) | `src/PetroVision.API/Extensions/RealtimeExtensions.cs` |
| `access_token` for the hub / evidence / live view | `src/PetroVision.API/Extensions/JwtAuthenticationExtensions.cs`, `QueryTokenPaths.cs` |
| Browser client | `frontend/js/realtime.js` |
| Test page | `frontend/signalr-test.html` |

### Using it from the frontend

```html
<script src="https://cdn.jsdelivr.net/npm/@microsoft/signalr@8.0.7/dist/browser/signalr.min.js"
        integrity="sha384-mU1xC5yC2LldSW74Rj1Ax8wPiLw/28V5eh51uKJMlBbRVsOtUYd4xyzNsgIAJARB"
        crossorigin="anonymous"></script>
<script src="js/realtime.js"></script>
<script>
  const connection = connectRealtime({
    baseUrl: "http://localhost:5187",
    token: loginResponse.token,
    handlers: {
      AlertCreated: alert => addAlertRow(alert),          // same renderer as GET /api/Alerts
      IncidentUpdated: incident => updateIncidentRow(incident),
      CameraStatusChanged: s => setCameraHealth(s.cameraId, s.health)
    }
  });
  await connection.start();   // reconnects automatically after network drops
</script>
```

If you change the SignalR version, update the URL **and** the `integrity` hash
(`sha384` of `dist/browser/signalr.min.js` from that npm version).

### How to test

1. Run the API: `dotnet run --project src/PetroVision.API`.
2. Open `frontend/signalr-test.html` in a browser (double-click works). Keep the base URL
   `http://localhost:5187`, log in as `manager@petrovision.com` / `Manager@123` and press Connect: the state
   should become **Connected**.
3. Open the page in two more tabs as `ahmed@petrovision.com` / `Agent@123` and `owner@petrovision.com` / `Owner@123`.
4. Trigger events and watch the logs:

| Action | Expected |
|---|---|
| `POST /api/Detections` (`X-Api-Key` header) `{"cameraId":2,"type":"PPE","confidence":0.82}` | `AlertCreated` for Manager and Ahmed, not the Owner |
| `POST /api/Detections` `{"cameraId":2,"type":"Fall","confidence":0.9}` | `IncidentCreated` for all three |
| Swagger (as Manager): acknowledge / dismiss an alert | `AlertUpdated` |
| Swagger: acknowledge / close / reassign an incident | `IncidentUpdated` (Owner too) |
| Swagger: escalate a `New` alert | `IncidentCreated` + `AlertUpdated` |
| `POST /api/Detections/heartbeat` `{"cameraId":4,"isOnline":true}` | one `CameraStatusChanged`; the same call again sends nothing |
| Create / edit / mute / delete a camera | `CamerasChanged` |
| Connect with a wrong token | 401, state stays Disconnected |

Notes: cooldowns apply (a second PPE detection on the same camera within the cooldown is ignored,
and a Fall/Fire incident is not duplicated while one is open), so close the incident or use another
camera when you repeat a test. Seeded camera 4 starts Offline, so its first heartbeat is a real transition.

Department isolation: every seeded active user is in Unit 1, so it can't be seen end to end with the
seed. The API logs the group of each connection
(`Realtime connection ... (user 3, Agent) joined dept-1`) and, at Debug level, the target groups of each
event (`Realtime IncidentCreated sent to dept-1, owners`). Turn that on with
`"Logging": { "LogLevel": { "PetroVision": "Debug" } }`.

### Known limits

- The token is checked when the connection starts. A user who is disabled or loses a permission keeps
  their open connection until it drops or the page reloads, and the reconnect then fails with 401.
- The token is in the query string of the hub URL (standard for SignalR in browsers), so don't log full
  request URLs in production.
- One API instance. Running several instances needs a SignalR backplane (Redis or Azure SignalR).

## AI engine integration

Status: done. AI repo: [PetroVision-360/PetroVision-AI-engine](https://github.com/PetroVision-360/PetroVision-AI-engine)
(`petrovision-ppe-engine` + the `petrovision-fire-smoke-detection` model).

### How the pieces talk

```
Camera --RTSP--> AI engine (FastAPI, one container per camera)
                   |  POST /api/Detections (multipart: fields + snapshot)   on a CONFIRMED violation / fire / smoke
                   |  POST /api/Detections/heartbeat  every 10 s             online + fps
                   |  GET  /api/Detections/config/{id} every 30 s            enabled models, thresholds
                   |  MJPEG /api/v1/stream/video                            annotated live frames
                   v
                 API (ASP.NET Core) --SignalR--> dashboards        (alerts / incidents / camera status)
                 API GET /api/Cameras/{id}/live  <- relays the MJPEG to signed-in users of that department
                 API GET /api/Evidence/{day}/{file} <- snapshot images (permission checked)
```

| What the AI detects | Confirmation in the AI engine | What the backend creates |
|---|---|---|
| Worker without helmet / vest (RT-DETR + CLIP + ByteTrack) | missing in ≥ 90% of frames for 3 s, 60 s per worker | `PPE` alert (Low/Medium by confidence), `trackId`, snapshot |
| Fire (YOLO26s) | present in ≥ 70% of samples for 2 s | `Fire` **incident** (Owner notified too) |
| Smoke (YOLO26s) | present in ≥ 70% of samples for 5 s | `Smoke` **High** alert (often steam/dust: a person checks, then escalates → Fire incident) |

Backend rules on top: the model must be enabled for the camera, `confidence >= threshold`, and a cooldown
(per worker when `trackId` is sent, per camera otherwise). Fire/Fall incidents are not duplicated while one is open.
Snapshots of ignored detections are deleted immediately; kept ones are deleted after `Evidence:RetentionDays` (30).

### Setup (without Docker)

1. API: `dotnet user-secrets set "Detection:ApiKey" "<16+ chars>" --project src/PetroVision.API`, then run it.
2. AI engine (`petrovision-ppe-engine`): copy `.env.example` to `.env`, set `RTSP_CAMERA_URL`,
   `BACKEND_URL=http://localhost:5187`, `BACKEND_API_KEY` (same key), `CAMERA_ID` (the camera's Id), and
   `FIRE_SMOKE_WEIGHTS=../petrovision-fire-smoke-detection/fire-smoke-model-results/weights/best.pt`.
   Run `uvicorn app.main:app --host 0.0.0.0 --port 8000`. `GET http://localhost:8000/api/v1/health` shows
   `backend.reachable`, `sent`, `last_error` and the fire/smoke detector.
3. In Swagger (as the Manager), connect the live view and enable smoke on the camera (samples in
   `PetroVision.API.http`):
   - `PUT /api/Cameras/2` with `"liveStreamUrl": "http://localhost:8000/api/v1/stream/video"`
   - `PUT /api/Cameras/2/models` with `Smoke` enabled. New databases already have Smoke on the Fire cameras.
4. Open `frontend/live-view.html`, sign in as `manager@petrovision.com`: the live annotated video, and alerts
   with their snapshots as soon as they are confirmed.

With Docker: `copy .env.example .env`, fill it in, `docker compose up --build`
(the AI repo must be at `..\PetroVision-AI-engine`). Inside Docker the live stream URL is
`http://ai-engine:8000/api/v1/stream/video`.

### Tested

- Python client → real `DetectionsController`: multipart fields, snapshot stored byte-identical, heartbeat with fps,
  config with string enums.
- Real YOLO26 model → `FireSmokeWorker` → backend client → API → evidence saved: one event per occurrence.
- Live relay: streaming without buffering, upstream closed when the viewer leaves, 401/403/404/502 cases.
- `frontend/live-view.html` in headless Chrome: login, live MJPEG, evidence thumbnails, pushed alerts,
  camera status, acknowledge.
- AI repo: `python -m unittest discover -s tests -v` (20 tests, no weights needed).

Not tested end to end here: the real PPE weights (`best.pt` is not in git) and SQL Server.
The first full run is on a machine with the weights.

### Known limits

- One AI engine per camera (the tracker and confirmation state are per stream). Add a container per camera
  in `docker-compose.yml` with its own `RTSP_CAMERA_URL` / `CAMERA_ID`.
- The live view is MJPEG at 640×360 relayed by the API: fine for a few viewers and cameras. For many cameras,
  move to WebRTC (MediaMTX) and draw the boxes in the browser.
- Evidence is on the API's local disk (a Docker volume). Swap `IEvidenceStorage` for a cloud bucket
  (e.g. Huawei OBS) for multi-server deployments.
