# Data Flow

Understanding how data moves through the AiteProfiles application from profile detection to Chrome execution.

## Profile Discovery

### 1. Chrome Detection
- Application starts and looks for Chrome executable in standard locations
- If not found, shows error and exits
- If found, proceeds to profile scanning

### 2. Profile Directory Scanning
- Navigates to: `%LOCALAPPDATA%\Google\Chrome\User Data\`
- Lists all directories that could contain profiles:
  - `Default` (primary profile)
  - `Profile 1`, `Profile 2`, etc. (additional profiles)
  - Any custom-named profile directories

### 3. Profile Metadata Extraction
For each profile directory:
- Reads `Preferences` file (JSON format)
- Extracts:
  - Profile name
  - Associated email address
  - Last used timestamp
- Calculates:
  - Bookmark count (from Bookmarks file)
  - Saved password count (from Login Data SQLite database)
  - Disk usage (directory size)

### 4. Profile Cache Update
- Stores extracted metadata in `profiles_cache.json`
- Uses cache to speed up subsequent startups
- Cache invalidated when profiles change

## UI Data Flow

### 1. Profile List Population
- ProfilesStore loads data from cache or live scan
- Converts to ProfileListItemViewModel objects
- Binds to ListView in MainPage.xaml

### 2. User Interaction
- User searches profiles using TextBox
- Profiles filtered in real-time
- User selects profile(s) for action

### 3. Context Menu Actions
- Right-click or menu selections trigger commands
- Commands route through MainPage code-behind
- Actions executed via injected services

## API Data Flow

### 1. Request Reception
- LocalHttpServer receives HTTP request
- Validates source IP (localhost only)
- Checks X-Token header against stored token

### 2. Request Parsing
- JSON payload parsed into dictionaries
- Parameters validated and sanitized
- Profile lookup keys extracted (folder/name/email)

### 3. Profile Resolution
- ProfilesApiService searches for matching profile
- Uses ProfilesStore.FindProfile method
- Returns profile folder path if found

### 4. Action Execution
- ChromeService executes requested action
- Opens Chrome with appropriate parameters
- Returns success/failure status

### 5. Response Generation
- ApiResult helpers format response JSON
- HTTP status codes set appropriately
- Response sent back to client

## Chrome Launch Process

### 1. Profile Path Preparation
- Resolved profile folder path validated
- Temporary directory created for safe operations

### 2. Chrome Execution
Command format:
```
chrome.exe --profile-directory="Profile Name" [--incognito] [urls...]
```

### 3. Specialized Actions
- **Gmail Compose**: 
  ```
  chrome.exe --profile-directory="Profile Name" "https://mail.google.com/mail/?view=cm&fs=1"
  ```
- **Google Drive**:
  ```
  chrome.exe --profile-directory="Profile Name" "https://drive.google.com/"
  ```

## Data Storage Flow

### 1. Favorites Persistence
- User toggles favorite status in UI
- ProfilesStore.MarkFavorite called
- Updates in-memory HashSet
- Saves to `favorites.json` asynchronously

### 2. Snippet Management
- User creates/edit snippets in terminal area
- TerminalViewModel manages snippet collection
- Changes saved to `snippets.json`

### 3. Window Geometry
- Window position/size saved on close
- Stored in Windows Runtime LocalSettings
- Restored on next startup

## Temporary Data Handling

### 1. SQLite Database Access
- Chrome's Login Data and Bookmarks databases are SQLite
- Application opens read-only connections
- No modifications made to Chrome databases
- Connections properly closed after reading

### 2. File Copy Operations
- For safety, some operations use temporary copies
- Temporary files deleted after use
- No permanent copies of user data created

## Security Data Flow

### 1. Token Validation
- Incoming API requests checked for X-Token header
- Token compared to securely stored value
- No token logging or exposure in responses

### 2. URL Sanitization
- All URLs validated before passing to Chrome
- Malformed URLs rejected
- No shell command injection possible

### 3. Error Handling
- Exceptions caught at service boundaries
- Generic error messages returned to API clients
- Detailed errors logged internally only

## Asynchronous Operations

### 1. Profile Scanning
- Can be resource-intensive with many profiles
- Performed asynchronously to avoid UI freeze
- Progress not currently shown to user

### 2. File Operations
- Disk I/O operations performed asynchronously
- Prevents blocking UI thread
- Uses async/await patterns throughout

## Data Lifecycle

### Creation
- Profile data discovered during scanning
- User preferences created through interaction
- API tokens generated on first run

### Usage
- Profile data displayed in UI
- API requests processed and acted upon
- User actions trigger Chrome operations

### Persistence
- Favorites saved to JSON file
- Snippets saved to JSON file
- Profile cache updated after scans
- Window geometry saved on close

### Deletion
- No automatic data deletion
- Users can manually delete AppData directory
- Chrome profile data never deleted by application

## Performance Considerations

### Startup Optimization
- Profile cache reduces startup time
- Async loading prevents UI blocking
- Lazy loading of non-critical data

### Memory Management
- Profile objects created as needed
- ViewModels disposed when UI closes
- No memory leaks in normal operation

### Disk I/O
- Read operations optimized with caching
- Write operations batched where possible
- Temporary files cleaned up immediately

## Source of truth

- src/Application/
