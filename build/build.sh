#!/usr/bin/env bash
# Cross-platform part of the ZIPMASTER build (Linux/macOS CI):
#   - restores, builds and tests the engine (ZipMaster.Core + tests)
#   - publishes the self-contained Windows x64 ZIPMASTER.exe (needs the Microsoft-built .NET 8 SDK,
#     which includes the WPF build targets used with EnableWindowsTargeting)
# The installer (Inno Setup) is compiled on Windows by build/build.ps1, or under Wine if available.
set -euo pipefail
cd "$(dirname "$0")/.."
export DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1
mkdir -p artifacts

dotnet restore tests/ZipMaster.Core.Tests/ZipMaster.Core.Tests.csproj
dotnet test tests/ZipMaster.Core.Tests/ZipMaster.Core.Tests.csproj -c Release \
  --logger "trx;LogFileName=test-results.trx" --logger "console;verbosity=normal" \
  --results-directory artifacts/test-results

dotnet publish src/ZipMaster.App/ZipMaster.App.csproj -c Release -r win-x64 -o artifacts/publish/win-x64
cp artifacts/publish/win-x64/ZIPMASTER.exe artifacts/ZIPMASTER.exe

if command -v wine >/dev/null 2>&1; then
  wine tools/InnoSetup/ISCC.exe /Q "/DPublishDir=..\\artifacts\\publish\\win-x64" installer/ZIPMASTER.iss \
    && cp artifacts/installer/ZIPMASTER_Setup.exe artifacts/ || echo "Inno Setup under Wine failed; run build\\build.ps1 on Windows."
fi
ls -la artifacts
