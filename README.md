<div align="center">

# SkinHolder Desktop

**Your Counter-Strike skins and their price records on Windows.**

[![Release](https://img.shields.io/github/v/release/jagobainda/SkinHolderDesktop?color=a78bfa)](https://github.com/jagobainda/SkinHolderDesktop/releases/latest)
![Windows x64](https://img.shields.io/badge/windows-x64-60a5fa)
![.NET 11](https://img.shields.io/badge/.NET-11-f97316)
[![License](https://img.shields.io/github/license/jagobainda/SkinHolderDesktop?color=a78bfa)](LICENSE.txt)

<img src="docs/screenshot.png" alt="SkinHolder Desktop records view with the totals on Steam, CSFloat and Buff after pricing 28 items" width="900">

</div>

## What it does

SkinHolder Desktop is the Windows client of SkinHolder. It keeps your items and
prices them on Steam, CSFloat and Buff.

- **Records**: price all your items, save the record to your account, browse
  past records and export them to JSON.
- **Items**: search, add and edit your items with their quantity and average
  purchase price.
- **Account**: change your password, review your active sessions and sign them
  out.

The interface is in Spanish. You need a SkinHolder account, and registration is
private for now: the sign-in window explains how to request one.

## Install

Download and run the
[installer](https://cdn.jagoba.dev/downloads/skinholder-desktop-latest/SkinHolderDesktop-win-Setup.exe).
It includes the .NET runtime, and the application checks for updates when it
starts.

## Build

On Windows, with the .NET 11 SDK:

```powershell
dotnet build SkinHolderDesktop.sln --configuration Release
```

See [build and validation](.agents/build-and-validation.md) for the full checks.
