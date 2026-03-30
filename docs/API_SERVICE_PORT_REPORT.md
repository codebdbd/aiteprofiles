# API_SERVICE_PORT_REPORT

## Scope
- Ported source files:
  - `api/api_service.py`
  - `api/api_transport.py` (required to preserve lifecycle + endpoint wiring + token auth behavior)
- Target files:
  - `csharp/src/Api/ProfilesApiService.cs`
  - `csharp/src/Api/ApiResult.cs`
  - `csharp/src/Api/LocalHttpServer.cs`
  - `csharp/src/Api/ApiServiceValidationHooks.cs`

## 1) Service lifecycle preserved
- Python: `AiteHttpServer.start()` creates server once, returns `False` if already running; `stop()` shuts down gracefully.
- C#: `LocalHttpServer.Start()` returns `false` when already running, starts background loop task; `Stop()` cancels, stops listener, and waits with timeout.
- `Port` property is exposed and lifecycle-managed.

## 2) Endpoint wiring preserved
- `GET /health` -> `{ "status": "ok" }`
- `GET /profiles` -> token-protected, returns store projection
- `POST /open_profile` -> maps to `ProfilesApiService.OpenProfileByData`
- `POST /compose_email` -> maps to `ProfilesApiService.ComposeEmailByData`
- Unknown routes -> `{status:error, message:Not found}` with 404.

## 3) Token auth behavior preserved
- Header key: `X-Token`
- Behavior:
  - token mismatch => `401` + `{ "status": "error", "message": "Unauthorized" }`
- Applied to protected endpoints exactly as in Python behavior.

## 4) Response semantics preserved
- Service-level statuses from `ProfilesApiService`:
  - `ok`
  - `invalid`
  - `not_found`
  - `error`
- Transport maps service status to HTTP code:
  - `ok` -> 200
  - `invalid` -> 400
  - `not_found` -> 404
  - other -> 500

## 5) Status and error handling preserved
- Body parsing:
  - invalid content-length -> 400 error
  - empty body -> 400 error
  - body > 64KB -> 400 error
  - invalid JSON -> 400 error
  - non-object payload -> 400 invalid payload
- API action failures in service return `{status:error,message}`.
- Unhandled transport exceptions return 500 error payload.

## 6) CORS behavior preserved
- `Access-Control-Allow-Origin`: request origin when whitelisted, otherwise `http://127.0.0.1`.
- `OPTIONS` returns 204 with allowed methods and headers (`Content-Type, X-Token`).

## 7) Validation hook
- `ApiServiceValidationHooks.ValidateResponseSemantics()` checks core `ProfilesApiService` status semantics:
  - invalid payload
  - not found
  - ok open profile
  - ok compose email

## 8) Notes
- API layer remains isolated from UI logic.
- This step ports API service/transport behavior only.
