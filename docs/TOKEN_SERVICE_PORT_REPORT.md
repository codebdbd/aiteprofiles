# TOKEN_SERVICE_PORT_REPORT

## Scope
- Ported source: `runtime/token_service.py`
- Target file:
  - `csharp/src/Runtime/CredentialTokenService.cs`

## Preserved Behavior

### 1) Token load-or-create behavior
Python flow preserved in `LoadOrCreateApiToken(appDataDir, tokenFilePath, targetName, appName)`:
1. Try Credential Manager read (`ReadToken`).
2. If not found, try legacy file token (`ReadLegacyFileToken`).
3. If legacy exists:
- attempt credential write
- delete legacy file only when credential write succeeds
- return legacy token regardless of write result
4. If still no token:
- generate new GUID token
- ensure `appDataDir` exists
- attempt credential write
- return token even if credential write fails (in-memory session fallback semantics)

### 2) Token persistence semantics
- Uses Windows Credential Manager generic credential read/write (`CredReadW`, `CredWriteW`).
- Persist scope set to enterprise-level persistence (`CRED_PERSIST_ENTERPRISE` equivalent).
- Token blob encoded as UTF-16LE bytes for compatibility with Python decoding semantics.
- Read path trims null terminators and whitespace before returning token.

### 3) File/path behavior
- Legacy token file read uses UTF-8 and trim.
- Legacy token file deletion is best-effort and logged.
- `appDataDir` creation occurs only in the new-token creation branch, matching Python behavior.

## Supporting Methods Ported
- `ReadToken` <- `cred_read_token`
- `WriteToken` <- `cred_write_token`
- `ReadLegacyFileToken` <- `cred_read_legacy_file_token`
- `DeleteLegacyFile` <- `cred_delete_legacy_file`
- `LoadOrCreateApiToken` <- `load_or_create_api_token`

## Error Handling and Logging
- Credential read failures log at debug level and return null.
- Credential write failures log warning and return false.
- Legacy file read/delete failures log warning.
- New-token write failure logs warning and returns generated token (fallback semantics preserved).

## Contract Stability
- External token lifecycle contract remains stable for runtime integration:
  - load if exists
  - migrate legacy if present
  - otherwise create new token
  - never fail hard solely due to Credential Manager unavailability
