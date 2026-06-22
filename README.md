# ADS Symbol Browser

A WPF C# desktop tool for browsing TwinCAT ADS symbols and monitoring selected variable values in a watch table.

## Project

- UI: WPF on .NET 9, targeting Windows Desktop
- ADS package: `Beckhoff.TwinCAT.Ads`
- Solution: `ADS_Symbol_Browser.sln`
- App project: `AdsSymbolBrowser/AdsSymbolBrowser.csproj`

## Current Features

- Connect to a local or remote ADS target by AMS Net ID and port
- Load symbols from the target ADS server
- Filter symbols by path, name, type, category, or comment
- Add selected value symbols to a watch table
- Poll selected watch values at a configurable interval

## Common ADS Ports

- `851`: TwinCAT 3 PLC runtime 1
- `852`: TwinCAT 3 PLC runtime 2
- `10000`: TwinCAT System Service

## Run

```powershell
dotnet restore
dotnet build
dotnet run --project .\AdsSymbolBrowser\AdsSymbolBrowser.csproj
```

The machine running the app must have access to a TwinCAT ADS router/runtime or a configured ADS route to the remote target.

## GitHub

Target repository:

https://github.com/BluceLai/ADS_Symbol_Browser.git

Git is not available on this machine's PATH right now. After installing Git, link and push this workspace with:

```powershell
git init
git remote add origin https://github.com/BluceLai/ADS_Symbol_Browser.git
git add .
git commit -m "Initial ADS symbol browser WPF app"
git branch -M main
git push -u origin main
```
