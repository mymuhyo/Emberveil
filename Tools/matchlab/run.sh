#!/bin/bash
# run.sh <matches> [name] [option=value ...]: plays bot matches with the game's own rules, outside Unity, and measures them.
# tell=<seed> tells one match as a story instead; speed=1 only measures what a step costs. Options: dawn= and dusk= (easy, normal, hard), first= (first seed), threads=. Writes build/<name>.csv for heat.py.
# Uses the .NET that comes with Unity, or else an installed .NET 10.
# SIM=<folder> measures another copy of the rules, for example an older one.
H=$(cd "$(dirname "$0")" && pwd); SIM=${SIM:-$H/../../Assets/_Game/Sim}; B=$H/build/$(echo "$SIM" | md5sum | cut -c1-6); mkdir -p "$B"
export DOTNET_CLI_HOME=$H/build/home DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1 DOTNET_SKIP_FIRST_TIME_EXPERIENCE=1
D=$(ls -d ~/Unity/Hub/Editor/*/Editor/Data/DotNetSdk/dotnet 2>/dev/null | tail -1); D=${D:-$(command -v dotnet)}
cat > "$B/lab.csproj" <<P
<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><OutputType>Exe</OutputType><TargetFramework>net10.0</TargetFramework><Nullable>disable</Nullable><ImplicitUsings>disable</ImplicitUsings><LangVersion>9.0</LangVersion><Optimize>true</Optimize><EnableDefaultCompileItems>false</EnableDefaultCompileItems><InvariantGlobalization>true</InvariantGlobalization><SatelliteResourceLanguages>en</SatelliteResourceLanguages><ServerGarbageCollector>false</ServerGarbageCollector></PropertyGroup><ItemGroup><Compile Include="$H/lab.cs;$SIM/**/*.cs" /></ItemGroup></Project>
P
( flock 9; [ -n "$(find "$H/lab.cs" "$SIM" "$B/lab.csproj" -newer "$B/out/lab.dll" 2>/dev/null | head -1)" ] || [ ! -f "$B/out/lab.dll" ] && { "$D" build "$B/lab.csproj" -c Release -o "$B/out" --disable-build-servers 9>&- 2>&1 | grep -E "error|rror\(s\)" | sort -u | head -20 | grep -v " 0 Error" ; }; true ) 9> "$B/lock"
N=${2:-now}; [ -n "$1" ] && nice -n 5 "$D" "$B/out/lab.dll" "$1" "$H/build/$N.csv" "${@:3}"
