#!/bin/sh
# Headless tests for Pedal C-fader. Needs the .NET 10 SDK; no ReBuzz install.
# Builds the machine sources against stub SDK types (Stubs.cs) and drives Work directly.
set -e
cd "$(dirname "$0")"
dotnet build -c Release -nologo -v q BadInputTests.csproj
dotnet bin/Release/net10.0/BadInputTests.dll net
dotnet bin/Release/net10.0/BadInputTests.dll bad | tee /tmp/cfader_bad.txt
tail -1 /tmp/cfader_bad.txt | grep -q "ALL PASS"
