# Build and Deployment

Instructions for building, running, and deploying the AiteProfiles application.

## Prerequisites

### Development Environment
- Windows 10 (Build 19041) or Windows 11
- Visual Studio 2022 or newer, or VS Code with C# extensions
- .NET 8.0 SDK
- Git (for version control)

### Required Workloads
- .NET Desktop Development
- Windows App Development (Universal Windows Platform development)

## Solution Structure

The solution consists of:
- `src/AiteProfiles.csproj`: Main application project
- `tests/AiteProfiles.Tests/AiteProfiles.Tests.csproj`: Unit tests
- `tests/AiteProfiles.ParitySmoke/AiteProfiles.ParitySmoke.csproj`: Smoke tests

## Building the Project

### Debug Build
```cmd
cd scripts
build.bat
```

Or manually:
```cmd
dotnet build "AiteProfiles.sln" -c Debug
```

### Release Build
```cmd
dotnet build "AiteProfiles.sln" -c Release
```

### Release Publish For Installer
Use `dotnet publish` for distributable builds. The publish output is configured as self-contained and includes the Windows App SDK runtime so end users do not get a first-launch prompt to install Windows App Runtime.

From scripts:
```cmd
cd scripts
publish.bat win-x64
publish.bat win-x86
publish.bat win-arm64
```

Or manually:
```cmd
dotnet publish ".\src\AiteProfiles.csproj" -c Release -r win-x64 -p:PublishProfile=win-x64 -p:Platform=x64
dotnet publish ".\src\AiteProfiles.csproj" -c Release -r win-x86 -p:PublishProfile=win-x86 -p:Platform=x86
dotnet publish ".\src\AiteProfiles.csproj" -c Release -r win-arm64 -p:PublishProfile=win-arm64 -p:Platform=ARM64
```

Installer input folders:
- `artifacts\publish\win-x64\`
- `artifacts\publish\win-x86\`
- `artifacts\publish\win-arm64\`

Important:
- Build output in `src\bin\Release\...` is for developer builds.
- Installers such as Nutika should package files from `artifacts\publish\<RID>\`, not from `bin\Release`.
- The publish output is architecture-specific; build a separate installer per RID.

## Running the Application

### From Scripts
```cmd
cd scripts
run.bat
```

### Direct Execution
```cmd
cd src
dotnet run
```

### From Build Output
After building, execute the compiled binary:
```cmd
cd src\bin\Debug\net8.0-windows10.0.19041.0
AiteProfiles.exe
```

For installer validation, test the published executable instead:
```cmd
cd artifacts\publish\win-x64
AiteProfiles.exe
```

## Publishing

The application supports multiple publishing methods for different deployment scenarios.

### Self-Contained Deployment
Creates standalone executables that include the .NET runtime:

```cmd
dotnet publish ".\src\AiteProfiles.csproj" -c Release -r win-x64 -p:PublishProfile=win-x64 -p:Platform=x64
dotnet publish ".\src\AiteProfiles.csproj" -c Release -r win-x86 -p:PublishProfile=win-x86 -p:Platform=x86
dotnet publish ".\src\AiteProfiles.csproj" -c Release -r win-arm64 -p:PublishProfile=win-arm64 -p:Platform=ARM64
```

Output locations:
- x64: `artifacts\publish\win-x64\`
- x86: `artifacts\publish\win-x86\`
- ARM64: `artifacts\publish\win-arm64\`

### Framework-Dependent Deployment
Smaller deployment that requires .NET runtime to be installed separately:

```cmd
dotnet publish -c Release -r win-x64 --self-contained false
```

### Trimming
The project is configured to use trimming to reduce deployment size:

```cmd
dotnet publish -c Release -r win-x64 --self-contained true -p:PublishTrimmed=true
```

## Windows/.NET Requirements

### Target Framework
- .NET 8.0
- Windows 10 Build 19041 (version 2004) or later
- Windows 11 fully supported

### Runtime Dependencies
For self-contained deployments:
- All required .NET libraries are included
- No additional runtime installation required

For framework-dependent deployments:
- .NET 8.0 Desktop Runtime must be installed on target machines

### Supported Architectures
- x86 (32-bit)
- x64 (64-bit) - Recommended
- ARM64 (ARM processors)

## Known Warning: NETSDK1206

During build, you may encounter warning NETSDK1206:
```
 warning NETSDK1206: Found version-specific or distribution-specific runtime identifier(s): ...
```

This warning indicates that the application targets a specific Windows version. It's expected and can be safely ignored because:

1. The application is designed for Windows 10/11 specifically
2. The targeted runtime (19041) ensures compatibility with required APIs
3. Self-contained deployments include all necessary runtime components
4. The warning does not affect functionality or deployment

To suppress this warning (not recommended):
```xml
<PropertyGroup>
  <SuppressTfmSupportBuildWarnings>true</SuppressTfmSupportBuildWarnings>
</PropertyGroup>
```

## Deployment Packages

### Standalone Executables
Self-contained executables for each architecture:
- Size: ~17-18 MB each
- No external dependencies
- Recommended for most users

### Installer Scripts
Batch and PowerShell scripts for automated installation:
- Detects system architecture automatically
- Installs to standard Program Files location
- Creates Start Menu shortcuts
- Requires administrator privileges

### Portable Deployment
Extract and run directly:
- No installation required
- Can run from USB drives or network shares
- Data stored in user AppData directory

### MSIX Package
Modern Windows package format:
- Supports automatic updates (infrastructure ready)
- Installs via Microsoft Store or sideloading
- Uninstalls cleanly through Windows Settings
- Requires MSIX packaging tools

## Build Configuration

### Project Properties
Key settings in AiteProfiles.csproj:

```xml
<PropertyGroup>
  <OutputType>WinExe</OutputType>
  <TargetFramework>net8.0-windows10.0.19041.0</TargetFramework>
  <TargetPlatformMinVersion>10.0.17763.0</TargetPlatformMinVersion>
  <Platforms>x86;x64;ARM64</Platforms>
  <RuntimeIdentifiers>win-x86;win-x64;win-arm64</RuntimeIdentifiers>
  <UseWinUI>true</UseWinUI>
  <WindowsPackageType>None</WindowsPackageType>
</PropertyGroup>
```

### NuGet Dependencies
- Microsoft.Extensions.DependencyInjection
- Microsoft.Extensions.Logging.Debug
- Microsoft.Data.Sqlite.Core
- Microsoft.WindowsAppSDK
- CommunityToolkit.Mvvm

## Version Management

Update version information in:
1. `src\AiteProfiles.csproj` - Assembly version
2. `Core\Configuration\AppConfig.cs` - AppVersion constant

Follow semantic versioning (MAJOR.MINOR.PATCH).

## Testing

### Unit Tests
Run with:
```cmd
dotnet test tests/AiteProfiles.Tests/AiteProfiles.Tests.csproj
```

### Smoke Tests
Verify basic functionality:
```cmd
dotnet run --project tests\AiteProfiles.ParitySmoke
```

## Continuous Integration

The project is configured for CI/CD with:
- Clean build on each commit
- Automated testing
- Deployment package generation
- Version tagging

## Troubleshooting Build Issues

### Missing Workloads
If build fails with missing SDK errors:
1. Open Visual Studio Installer
2. Modify your installation
3. Ensure ".NET Desktop Development" workload is selected
4. Ensure "Windows App Development" is selected

### Restore Packages
If package references are broken:
```cmd
dotnet restore "AiteProfiles.sln"
```

### Clean Build
To resolve persistent build issues:
```cmd
cd scripts
clean.bat
build.bat

## Source of truth

- src/AiteProfiles.csproj
```
