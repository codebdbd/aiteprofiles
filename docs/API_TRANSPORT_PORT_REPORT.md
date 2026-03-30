# API_TRANSPORT_PORT_REPORT

## Scope
- Ported source: `api/api_transport.py`
- Target implementation:
  - `csharp/src/Api/LocalHttpServer.cs`
- Transport validation hook:
  - `csharp/src/Api/ApiTransportValidationHooks.cs`

## 1) Local bind behavior
- Python behavior: binds to `127.0.0.1:{port}`.
- C# behavior: `HttpListener` binds to `http://127.0.0.1:{port}/` only.
- External visibility remains loopback-only.

## 2) Request parsing
- HTTP methods supported:
  - `OPTIONS`, `GET`, `POST`
- Route handling preserved:
  - `GET /health`
  - `GET /profiles`
  - `POST /open_profile`
  - `POST /compose_email`
- Unknown route returns 404 error payload.

## 3) JSON handling
- Request body parsing is JSON object-only for POST routes.
- Non-object JSON maps to invalid payload behavior (400 + `status=invalid`).
- Invalid JSON maps to 400 with `status=error` and message prefix `Invalid JSON`.

## 4) Body size limits
- Preserved max size: `64 * 1024` bytes.
- Preserved checks:
  - invalid `Content-Length` -> 400 error
  - empty body -> 400 error
  - oversized body -> 400 error

## 5) Error-to-status mapping
- Transport maps service response statuses to HTTP status codes:
  - `ok` -> 200
  - `not_found` -> 404
  - `invalid` -> 400
  - other -> 500
- Unauthorized requests return 401 with `{status:error, message:Unauthorized}`.

## 6) Token auth behavior
- Header preserved: `X-Token`
- Applied to protected routes (`/profiles`, POST routes).
- Token mismatch returns 401.

## 7) Start/stop behavior
- Start:
  - returns `false` if already running
  - initializes background request loop
- Stop:
  - idempotent
  - cancels loop, stops listener, waits for server task (timeout-supported)

## 8) Stable external contract confirmation
- Endpoint paths, auth header, status payload keys, and main response semantics remain stable.
- CORS behavior preserved:
  - origin allowlist pass-through
  - fallback origin `http://127.0.0.1`
  - OPTIONS includes required allow headers/methods.

## 9) Validation hook coverage
- `ApiTransportValidationHooks.ValidateTransportContractAsync()` verifies:
  - `/health` returns 200
  - `/profiles` unauthorized returns 401
  - `/profiles` authorized returns 200
  - `/open_profile` invalid payload returns 400
