# Removal of iOS and MacCatalyst Target Platforms

*   **Author:** Elio Ramos
*   **Status:** Approved
*   **Date:** 2026-11-26

--------------------------------------------------------------------------------

## Overview

This design outlines the complete pruning of Apple ecosystem target platforms (iOS and MacCatalyst) from the `inventarioMauiApp2` solution. The application scope is narrowed strictly to Android (mobile/tablet barcode scanning and inventory audit) and Windows desktop (workstation inventory management and reporting), eliminating maintenance overhead, Apple-specific compilation passes, and unused platform assets.

## The Problem

The project currently declares multi-targeting for iOS (`net10.0-ios`) and macOS (`net10.0-maccatalyst`) within `inventarioMauiApp2.csproj`, alongside dedicated platform directories (`Platforms/iOS` and `Platforms/MacCatalyst`). Because this project is exclusively deployed to Android mobile devices and Windows workstations, maintaining Apple targets causes several technical liabilities:

1. **Build and Restore Bloat:** Every multi-target restore or build attempts to evaluate Apple SDK workloads and iOS simulator runtimes, lengthening restore times and introducing potential version mismatches on developer workstations.
2. **Dead Code and Asset Accumulation:** Platform-specific boilerplates (`AppDelegate.cs`, `Info.plist`, `Entitlements.plist`, `Program.cs`, `PrivacyInfo.xcprivacy`) exist in the repository without being tested, packaged, or deployed.
3. **Misleading Project Surface:** IDEs (Visual Studio, JetBrains Rider) present iOS and MacCatalyst build configurations that will never be shipped.

## Goals

*   Remove all `net10.0-ios` and `net10.0-maccatalyst` target frameworks and conditional properties from `inventarioMauiApp2.csproj`.
*   Retain and harden first-class targeting for Android (`net10.0-android`) and Windows (`net10.0-windows10.0.19041.0`).
*   Delete obsolete platform folders: `Platforms/iOS` and `Platforms/MacCatalyst`.
*   Ensure clean builds for both Android and Windows targets with zero Apple SDK residue.

## Non-Goals

*   **Web Deployment:** A web client is out of scope for this task because the project utilizes standard .NET MAUI XAML and direct SQL Server ADO.NET connections (`Microsoft.Data.SqlClient`), which cannot run in client-side WebAssembly without an intermediate backend REST/gRPC API.
*   **UI Redesign:** No alterations to existing views (`MainPage.xaml`, `Reportepage.xaml`) or business models.
*   **Database Refactoring:** Database schema and query mechanisms remain untouched.

## Open Questions

*   **Question 1**: Does the current development workstation require active local Windows execution (`net10.0-windows10.0.19041.0`) during development, or should Android remain the sole default active debugging profile?
*   **Question 2**: Should future Web support be planned as an independent Web API + SPA frontend rather than attempting MAUI Blazor Hybrid?

## Critical User Journeys (CUJs)

### CUJ 1: Developer builds Android package
*   **Given**: .NET 11 SDK environment with Android workload installed.
*   **When**: The developer runs `dotnet build -f net10.0-android`.
*   **Then**: The build completes cleanly without evaluating Apple targets, producing `com.companyname.inventariomauiapp2-Signed.apk`.

### CUJ 2: Developer builds or packages Windows desktop application
*   **Given**: A Windows host with Windows App SDK components.
*   **When**: The developer runs `dotnet build -f net10.0-windows10.0.19041.0`.
*   **Then**: The solution builds targeting Windows desktop without attempting to resolve iOS or MacCatalyst workloads.

## Technical Plan (Architecture)

### Architectural Changes

The technical architecture shifts from a quad-target cross-platform configuration down to a dual-target topology focused solely on Android and Windows:

```text
+-------------------------------------------------------------------+
|                   inventarioMauiApp2.slnx                         |
+-------------------------------------------------------------------+
                                  |
                                  v
+-------------------------------------------------------------------+
|                   inventarioMauiApp2.csproj                       |
|   Targets: [net10.0-android, net10.0-windows10.0.19041.0]         |
+-------------------------------------------------------------------+
            |                                           |
            v                                           v
+-----------------------+                   +-----------------------+
|    Platforms/Android  |                   |   Platforms/Windows   |
|  - MainActivity.cs    |                   |  - App.xaml / cs      |
|  - MainApplication.cs |                   |  - app.manifest       |
|  - AndroidManifest.xml|                   |  - Package.appxman... |
+-----------------------+                   +-----------------------+
```

### 1. Build File Pruning (`inventarioMauiApp2.csproj`)

The project file will be streamlined as follows:

*   **Remove TargetFrameworks for Apple Platforms:**
    Delete `<TargetFrameworks Condition="!$([MSBuild]::IsOSPlatform('linux'))">$(TargetFrameworks);net10.0-ios;net10.0-maccatalyst</TargetFrameworks>`.
*   **Set Pure Dual-Targeting:**
    ```xml
    <TargetFrameworks>net10.0-android</TargetFrameworks>
    <TargetFrameworks Condition="$([MSBuild]::IsOSPlatform('windows'))">$(TargetFrameworks);net10.0-windows10.0.19041.0</TargetFrameworks>
    ```
*   **Eliminate Platform Version Directives:**
    Remove iOS (`15.0`) and MacCatalyst (`15.0`) `<SupportedOSPlatformVersion>` tags.
*   **Remove MacCatalyst Guidance Comments:**
    Purge the legacy comment block regarding `maccatalyst-x64` / `maccatalyst-arm64` runtime identifiers.

### 2. Filesystem Deletion

The following unused directory trees will be deleted from the repository:
*   `inventarioMauiApp2/Platforms/iOS/`
    *   `AppDelegate.cs`
    *   `Info.plist`
    *   `Program.cs`
    *   `Resources/PrivacyInfo.xcprivacy`
*   `inventarioMauiApp2/Platforms/MacCatalyst/`
    *   `AppDelegate.cs`
    *   `Entitlements.plist`
    *   `Info.plist`
    *   `Program.cs`

### 3. Build & Restore Impact

*   **NuGet Evaluation:** NuGet will only compute asset dependency graphs for `net10.0-android` and `net10.0-windows10.0.19041.0`, reducing `project.assets.json` size and cutting restore duration.
*   **Workload Independence:** The solution no longer depends on Apple Xcode SDK manifests (`maui-ios`, `maui-maccatalyst`) being synchronized with local .NET workloads.

## Alternatives Considered

### Alternative A: Retain Apple Targets Under Inactive Build Conditions

Keep the iOS and MacCatalyst files in the repository, but disable their compilation using MSBuild conditional checks (e.g., `<TargetFrameworks Condition="'$(EnableAppleTargets)' == 'true'">`).

*   **Pros**: Retains existing boilerplate configuration in the tree without compiling it during normal development.
*   **Cons**: Leaves dead files (`AppDelegate.cs`, `Info.plist`, `Entitlements.plist`) in the tree, introduces IDE clutter in project explorers, and requires ongoing manual maintenance to prevent configuration drift when dependencies upgrade.
*   **Reason for Rejection**: Rejected by author: Retaining unused platform boilerplate introduces unnecessary maintenance overhead. Version control history preserves all Apple assets and manifests if future support is ever required.

### Alternative B: Immediate Migration to Web via MAUI Blazor Hybrid

Replace native platform targets with a Blazor WebAssembly or MAUI Blazor Hybrid web client.

*   **Pros**: Enables browser-based inventory access without requiring local application installs on client PCs.
*   **Cons**: The application relies on native XAML controls and direct database connections via `Microsoft.Data.SqlClient`. Direct TCP connections to SQL Server cannot run in browser WebAssembly sandboxes, necessitating an architectural rewrite to introduce a dedicated backend Web API and convert XAML views to Razor components.
*   **Reason for Rejection**: Rejected by author: A web migration requires a full backend service rewrite and frontend refactoring, which violates the scope of targeted platform cleanup.

### Alternative C: Restrict to Android Only (Drop Windows Desktop)

Remove both Apple platforms and Windows desktop, leaving `net10.0-android` as the sole target.

*   **Pros**: Simplifies the project to a single-framework mobile build with minimal restore overhead.
*   **Cons**: Eliminates workstation support, preventing desktop users from reviewing reports, monitoring dashboard metrics, and performing inventory audits on desktop screens.
*   **Reason for Rejection**: Rejected by author: Windows workstation execution is a core operational requirement alongside mobile Android devices.

--------------------------------------------------------------------------------

## Detailed Implementation Plan

### Target Files to Create, Modify, or Delete

#### 1. `inventarioMauiApp2/inventarioMauiApp2.csproj` (Modify)
*   **Type / Scope**: MSBuild Project Configuration
*   **Rationale**: Strip Apple target frameworks and conditional properties to constrain the build pipeline strictly to Android and Windows.
*   **Planned Changes**:
    *   Replace conditional `<TargetFrameworks>` definition with:
        ```xml
        <TargetFrameworks>net10.0-android</TargetFrameworks>
        <TargetFrameworks Condition="$([MSBuild]::IsOSPlatform('windows'))">$(TargetFrameworks);net10.0-windows10.0.19041.0</TargetFrameworks>
        ```
    *   Delete the MacCatalyst architecture comment block (lines 8–13).
    *   Remove `<SupportedOSPlatformVersion>` for `ios` and `maccatalyst` (lines 43–44).
    *   Retain Android and Windows `<SupportedOSPlatformVersion>` and `<TargetPlatformMinVersion>`.

#### 2. `inventarioMauiApp2/Platforms/iOS/AppDelegate.cs` (Delete)
*   **Type / Scope**: iOS Application Lifecycle Handler
*   **Rationale**: Unused boilerplate entry point following the removal of `net10.0-ios`.

#### 3. `inventarioMauiApp2/Platforms/iOS/Info.plist` (Delete)
*   **Type / Scope**: Apple Application Manifest
*   **Rationale**: Obsolete package configuration for iOS deployment.

#### 4. `inventarioMauiApp2/Platforms/iOS/Program.cs` (Delete)
*   **Type / Scope**: iOS Main Executable Entry Point
*   **Rationale**: Obsolete runtime bootstrapper for iOS.

#### 5. `inventarioMauiApp2/Platforms/iOS/Resources/PrivacyInfo.xcprivacy` (Delete)
*   **Type / Scope**: Apple Privacy Declaration Manifest
*   **Rationale**: Unused privacy manifest for Apple App Store compliance.

#### 6. `inventarioMauiApp2/Platforms/MacCatalyst/AppDelegate.cs` (Delete)
*   **Type / Scope**: MacCatalyst Application Lifecycle Handler
*   **Rationale**: Unused boilerplate entry point following the removal of `net10.0-maccatalyst`.

#### 7. `inventarioMauiApp2/Platforms/MacCatalyst/Entitlements.plist` (Delete)
*   **Type / Scope**: macOS Sandbox Entitlements Manifest
*   **Rationale**: Obsolete security and sandbox declarations for macOS.

#### 8. `inventarioMauiApp2/Platforms/MacCatalyst/Info.plist` (Delete)
*   **Type / Scope**: macOS Application Manifest
*   **Rationale**: Obsolete package configuration for MacCatalyst deployment.

#### 9. `inventarioMauiApp2/Platforms/MacCatalyst/Program.cs` (Delete)
*   **Type / Scope**: MacCatalyst Main Executable Entry Point
*   **Rationale**: Obsolete runtime bootstrapper for MacCatalyst.

### Verification Plan

*   **Filesystem Inspection**: Verify that directory trees `inventarioMauiApp2/Platforms/iOS/` and `inventarioMauiApp2/Platforms/MacCatalyst/` are completely removed.
*   **Dependency Restore Validation**: Run `dotnet restore` and confirm zero references to iOS/MacCatalyst targets in `project.assets.json`.
*   **Android Build Verification**: Execute `dotnet build -f net10.0-android` and verify `0 Error(s)` with valid signed APK output in `bin/Debug/net10.0-android/`.
*   **Windows Build Verification**: Execute `dotnet build -f net10.0-windows10.0.19041.0` and confirm clean compilation for the Windows desktop target.
*   **Artifact Sanitization**: Verify that no new iOS or MacCatalyst binary directories (`bin/Debug/net10.0-ios`, `bin/Debug/net10.0-maccatalyst`) are regenerated.

--------------------------------------------------------------------------------

*Drafted with EGM*
