# Troubleshooting

Common issues and their solutions when using AiteProfiles.

## Chrome Not Detected

### Issue
Application shows error: "Google Chrome was not found on this computer"

### Solutions
1. **Verify Chrome Installation**:
   - Check if Chrome is installed by looking for `chrome.exe` in:
     - `C:\Program Files\Google\Chrome\Application\`
     - `C:\Program Files (x86)\Google\Chrome\Application\`
     - `C:\Users\[Username]\AppData\Local\Google\Chrome\Application\`

2. **Non-Standard Installation**:
   - If Chrome is installed in a custom location, the application cannot detect it
   - Reinstall Chrome to a standard location

3. **Corrupted Installation**:
   - Repair or reinstall Chrome
   - Download from: https://www.google.com/chrome/

## API Not Responding

### Issue
API endpoints return connection refused or timeout errors

### Solutions
1. **Check if Application is Running**:
   - Look for the application in system tray
   - Start the application if it's not running

2. **Verify Port**:
   - Default port is 28282
   - Check if another application is using this port:
     ```cmd
     netstat -ano | findstr :28282
     ```
   - If port is occupied, the application will log this in the log file

3. **Firewall/Security Software**:
   - Since API is localhost-only, firewall shouldn't block it
   - Temporarily disable security software to test

## Port Already in Use

### Issue
Error message: "Failed to start HTTP integration on port 28282"

### Solutions
1. **Find Conflicting Process**:
   ```cmd
   netstat -ano | findstr :28282
   tasklist | findstr [PID]
   ```

2. **Terminate Conflicting Process**:
   - Close the application using port 28282
   - Or restart your computer

3. **No Permanent Fix Available**:
   - Port cannot be changed without recompiling
   - Feature request for configurable port

## Token Not Working

### Issue
API returns "401 Unauthorized" despite providing token

### Solutions
1. **Verify Token Source**:
   - Check Windows Credential Manager for: `Codebdbdb.AiteProfiles.ApiToken`
   - Or check fallback file: `%APPDATA%\Codebdbdb\AiteProfiles\api_token.txt`

2. **Token Regeneration**:
   - If Credential Manager is unavailable, token regenerates on each startup
   - Ensure application runs as standard user, not system service

3. **Copy Exact Token**:
   - Tokens are case-sensitive
   - Include entire token string without extra spaces

## Profiles Not Loading

### Issue
Profile list is empty or incomplete

### Solutions
1. **Refresh Profile List**:
   - Use refresh button in UI
   - Or restart application

2. **Check Chrome Profile Directory**:
   - Navigate to: `%LOCALAPPDATA%\Google\Chrome\User Data\`
   - Verify profile folders exist (Default, Profile 1, etc.)
   - Check if Preferences files exist in each profile folder

3. **Permission Issues**:
   - Ensure application has read access to Chrome user data
   - Run application as same user that owns Chrome profiles

4. **Corrupted Profile Data**:
   - Damaged Preferences files can cause scanning to fail
   - Try opening Chrome normally to repair profiles

## Global Hotkey Not Working

### Issue
Ctrl+Shift+4 doesn't show/hide application window

### Solutions
1. **Check Hotkey Conflicts**:
   - Another application may be using Ctrl+Shift+4
   - Common culprits: IDEs, video players, games
   - Temporarily close other applications to test

2. **Restart Application**:
   - Hotkey registration may fail during startup
   - Close and reopen application

3. **System Restart**:
   - Global hotkey table may be corrupted
   - Restart Windows to reset hotkey registrations

4. **No Alternative Hotkey**:
   - Hotkey is hardcoded and not configurable
   - Use system tray icon as alternative

## System Tray Icon Missing

### Issue
No icon appears in system tray

### Solutions
1. **Check Hidden Icons**:
   - Click the arrow/chevron in system tray
   - Icon may be hidden rather than missing

2. **Explorer Restarts**:
   - Windows Explorer may have restarted
   - Restart AiteProfiles application

3. **Compatibility Issues**:
   - Some Windows 10 versions have tray icon issues
   - Update to latest Windows version

4. **Antivirus/Firewall**:
   - Security software may block tray integration
   - Add application to exceptions list

## Application Won't Start

### Issue
Application crashes immediately or fails to launch

### Solutions
1. **Check Log File**:
   - Review: `%APPDATA%\Codebdbdb\AiteProfiles\app.log`
   - Look for error messages and stack traces

2. **Missing Dependencies**:
   - If not using self-contained build, .NET 8.0 runtime is required
   - Install .NET 8.0 Desktop Runtime from Microsoft

3. **Corrupted Installation**:
   - Redownload and reinstall application
   - Delete existing installation completely

4. **Windows Compatibility**:
   - Ensure Windows 10 Build 19041 or later
   - Check Windows Update for latest patches

## Slow Profile Scanning

### Issue
Application takes a long time to load profile list

### Solutions
1. **Large Number of Profiles**:
   - Performance degrades with 100+ profiles
   - Normal behavior for extensive profile collections

2. **Slow Disk Performance**:
   - Chrome profile directories on slow storage
   - Move Chrome data to SSD if possible

3. **Antivirus Scanning**:
   - Real-time scanning can slow file access
   - Add Chrome and application directories to antivirus exclusions

4. **Profile Cleanup**:
   - Remove unused Chrome profiles
   - Archive old profiles instead of keeping them active

## Quick Links Not Working

### Issue
Entered URLs don't open in Chrome profiles

### Solutions
1. **URL Format**:
   - Ensure URLs include protocol (http:// or https://)
   - Invalid URLs are silently ignored

2. **Profile Selection**:
   - Verify correct profile is selected
   - Check profile exists and is accessible

3. **Chrome Blocking**:
   - Chrome may block rapid URL openings
   - Add delay between requests in automation workflows

## Data Not Persisting

### Issue
Favorites or settings reset after restart

### Solutions
1. **Permission Issues**:
   - Application needs write access to AppData directory
   - Run as standard user, not restricted account

2. **Disk Space**:
   - Insufficient disk space prevents file writes
   - Free up space in AppData partition

3. **Antivirus Interference**:
   - Real-time protection may block file writes
   - Add exception for application data directory

## UI Display Issues

### Issue
Interface appears corrupted or elements are missing

### Solutions
1. **Windows Graphics Drivers**:
   - Update graphics drivers to latest version
   - Especially important for Intel integrated graphics

2. **High DPI Scaling**:
   - Application may not scale correctly on high-DPI displays
   - Adjust scaling settings in Windows

3. **Windows Theme Issues**:
   - Custom themes may conflict with WinUI 3
   - Switch to standard Windows theme temporarily

## Log File Analysis

### Location
```
%APPDATA%\Codebdbdb\AiteProfiles\app.log
```

### Common Log Entries
- `[INFO]` - Normal operational messages
- `[WARN]` - Non-critical issues that may require attention
- `[ERROR]` - Errors that affect functionality
- `[CRITICAL]` - Severe errors that prevent startup

### When to Check Logs
- Any unexpected behavior
- Before reporting issues
- After application crashes

## Getting Help

### Information to Include When Reporting Issues
1. **Error Messages**: Exact text of any error dialogs
2. **Log File Contents**: Relevant sections from app.log
3. **System Information**: Windows version, Chrome version
4. **Steps to Reproduce**: Clear sequence that causes the issue
5. **Expected vs Actual Behavior**: What you expected to happen

### Where to Report
- GitHub Issues: https://github.com/codebdbd/aiteprofiles/issues
- Include label: "bug" for bugs, "question" for support
