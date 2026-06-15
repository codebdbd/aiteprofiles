# AiteProfiles

AiteProfiles is a Chrome Profile Manager with local HTTP API integration for workflow automation tools like n8n.

## Purpose

This application provides a unified interface for managing multiple Chrome profiles and enables programmatic access through a secure local HTTP API. It's designed specifically for integration with workflow automation platforms.

## Key Features

- Manage multiple Chrome profiles from a single interface
- Secure local HTTP API for programmatic profile access
- System tray integration with global hotkey (`Ctrl+Shift+4`)
- Profile favorites and quick access
- Detailed profile information (passwords, bookmarks, disk usage)
- Quick link snippets for rapid URL access

## Quick Start

1. Ensure Google Chrome is installed on your system
2. Download and run the appropriate executable for your system:
   - `x64/AiteProfiles.exe` for 64-bit Windows (most common)
   - `x86/AiteProfiles.exe` for 32-bit Windows
   - `arm64/AiteProfiles.exe` for ARM64 devices
3. The application will automatically detect your Chrome profiles
4. Access the HTTP API at `http://127.0.0.1:28282`
5. Find your API token in Windows Credential Manager or in `%APPDATA%\Codebdbdb\AiteProfiles\api_token.txt`

## Requirements

- Windows 10 (Build 19041 or later) or Windows 11
- Google Chrome installed and accessible
- Administrator privileges for installation (not required for portable use)

## Documentation

Full documentation is available in the [docs](docs/) directory:

- [Architecture](docs/ARCHITECTURE.md) - Project structure and components
- [API](docs/API.md) - HTTP API endpoints and usage
- [Security](docs/SECURITY.md) - Security measures and considerations
- [Configuration](docs/CONFIGURATION.md) - Data storage and configuration
- [Build](docs/BUILD.md) - Building and deployment instructions
- [Troubleshooting](docs/TROUBLESHOOTING.md) - Common issues and solutions
- [Data Flow](docs/DATA_FLOW.md) - How data moves through the application
- [Localization](docs/LOCALIZATION_PLAN.md) - Multi-language support plan
