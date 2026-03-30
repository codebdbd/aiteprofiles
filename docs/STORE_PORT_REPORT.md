# STORE_PORT_REPORT

## Scope
- Ported source: `profiles/store.py`
- Target implementation:
  - `csharp/src/Domain/Profiles/Profile.cs`
  - `csharp/src/Domain/Profiles/ProfileCacheDocument.cs`
  - `csharp/src/Domain/Profiles/ProfilesStore.cs`
  - `csharp/src/Domain/Profiles/ProfilesStoreValidationHooks.cs`
  - supporting artifacts:
    - `csharp/src/Domain/Chrome/ProfileScanRow.cs`
    - `csharp/src/Domain/Chrome/CacheProfileEntry.cs`
    - `csharp/src/Domain/Chrome/Contracts/IProfileScanner.cs`
    - `csharp/src/Core/IO/AtomicJsonWriter.cs`

## 1) Actual Python Behavior (ported)
- Constructor behavior:
  - resolves data dir
  - initializes `favorites.json` and `profiles_cache.json` paths
  - loads favorites
  - restores profile snapshots from cache
- Core behaviors preserved:
  - `snapshot_profiles()` returns immutable copies
  - `profiles_for_api()` projects fields for API payload
  - `find_profile()` lookup priority: folder -> name -> email
  - `refresh()` passes cached profiles to scanner and persists cache
  - `mark_favorite()` updates in-memory favorites and profile flag, optional persistence
  - `persist_favorites()` writes current favorites snapshot
  - `is_favorite()` uses `folder::path` key
- Fault tolerance preserved:
  - favorites/cache load failures are non-fatal
  - invalid or incomplete cache rows are skipped
  - save failures are logged and do not throw upstream
- Legacy migration preserved:
  - favorites file dictionary format is migrated to set/list format (`folder::path` keys)

## 2) Target File Selection Under `/csharp/src`
- Domain placement chosen to match target architecture and template extension policy.
- Store is isolated in `Domain/Profiles`.
- Scanner dependency is abstracted via `IProfileScanner` to preserve future scanner port decoupling.
- Atomic JSON writes are isolated in core IO utility.

## 3) Implementation Notes
- Thread safety:
  - `ReaderWriterLockSlim` used to guard `_profiles` and `_favorites`.
- Snapshot semantics:
  - all outbound profile objects are returned via copy (`with { }`).
- Sorting on cache restore:
  - replicates Python sort intent (`Default` first, then `Profile N`, then others).
- Data normalization:
  - lookup normalizes folder/name/email like Python behavior.

## 4) Tests / Validation Hooks
- Added non-invasive validation hook:
  - `ProfilesStoreValidationHooks.RunInMemorySmokeValidation()`
- Hook validates:
  - refresh path
  - favorite marking + persistence
  - snapshot and API projection access paths
  - lookup path

## 5) Behavior Preservation Checklist
- [x] favorites load/save
- [x] cache load/restore
- [x] snapshot behavior
- [x] API projection behavior
- [x] lookup semantics
- [x] invalid data tolerance
- [x] legacy favorites migration

## 6) Constraints Honored
- No Python source files modified.
- All generated C# artifacts created only under `/csharp`.
- No business logic from other modules ported in this step.
