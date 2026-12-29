#!/usr/bin/env bash
# From the repository root with a populated NuGet cache: bash tests/PackageReadme.sh
set -euo pipefail

: "${TMPDIR:?Set TMPDIR to a temporary directory}"
work=$(mktemp -d "$TMPDIR/XXXXXXXX")
trap 'rm -rf "$work"' EXIT
cache=${NUGET_PACKAGES:-"$HOME/.nuget/packages"}
export HOME="$work/home" DOTNET_CLI_HOME="$work/home" DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1
export XDG_DATA_HOME="$HOME/.local/share" XDG_CONFIG_HOME="$HOME/.config" XDG_CACHE_HOME="$HOME/.cache"
export DOTNET_CLI_WORKLOAD_UPDATE_NOTIFY_DISABLE=true DOTNET_PROCESSOR_COUNT=1
export NuGetAudit=false MinVerSkip=true UseSharedCompilation=false
export NUGET_PACKAGES="$work/packages" NUGET_CERT_REVOCATION_MODE=offline
export NUGET_HTTP_CACHE_PATH="$work/http" NUGET_SCRATCH="$work/scratch"
mkdir "$HOME" "$work/empty" "$work/feed" "$work/consumer"
cat > "$work/NuGet.Config" <<'EOF'
<configuration><packageSources><clear/><add key="local" value="feed"/></packageSources></configuration>
EOF

# Build from the cache, then exercise the separate --no-build pack used for releases.
version=1.0.1-local.1
project=src/PNet/PNet.csproj
args=(-m:1 --artifacts-path "$work/artifacts")
dotnet restore "$project" "${args[@]}" --configfile "$work/NuGet.Config" \
    --source "$work/empty" -p:RestoreFallbackFolders="$cache"
dotnet build "$project" "${args[@]}" -c Release --no-restore -clp:ErrorsOnly

# Simulate MinVer setting PackageVersion late, without relying on any Git tags.
cat > "$work/late.targets" <<'EOF'
<Project>
  <PropertyGroup>
    <GenerateNuspecDependsOn>$(GenerateNuspecDependsOn);SetTestVersion</GenerateNuspecDependsOn>
  </PropertyGroup>
  <Target Name="SetTestVersion">
    <PropertyGroup><PackageVersion>2.3.4</PackageVersion></PropertyGroup>
  </Target>
</Project>
EOF
pack=(dotnet pack "$project" "${args[@]}" -c Release --no-build -o "$work/feed")
"${pack[@]}" -p:CustomAfterMicrosoftCommonTargets="$work/late.targets"
"${pack[@]}" -p:PackageVersion="$version"
unzip -p "$work/feed/p.NET.2.3.4.nupkg" README.md | tr -d '\r' | grep -Fx 'dotnet add package p.NET --version "[2.3.4]"'

package="$work/feed/p.NET.$version.nupkg"
unzip -p "$package" p.NET.nuspec > "$work/spec"
grep -Fq "<version>$version</version>" "$work/spec"
grep -Fq '<readme>README.md</readme>' "$work/spec"
test "$(unzip -Z1 "$package" | grep -iE '(^|/)readme\.md$')" = README.md
unzip -p "$package" README.md | tr -d '\r' > "$work/readme"

extract_block() {
    awk -v language="$1" '$0 == "```" language { show=1; next } /^```$/ { show=0 } show' "$work/readme"
}

# Compare the documented commands without evaluating Markdown as shell code.
extract_block sh > "$work/commands"
diff -u "$work/commands" - <<EOF
dotnet new console -f net10.0
dotnet add package p.NET --version "[$version]"
dotnet restore --use-lock-file
dotnet restore --locked-mode
dotnet run -c Release --no-restore
EOF
grep -Fq '.NET 10 SDK' "$work/readme"
grep -Fq 'C# 14' "$work/readme"

# Validate all three absolute destinations against this checkout, including the anchor.
base=https://github.com/marius-bughiu/p.NET/blob/main
grep -oE '\]\([^)]+\)' "$work/readme" | sort > "$work/links"
for path in README.md#runtime-compatibility LICENSE samples/PNet.Samples.Diagnostics/README.md; do
    test -f "${path%%#*}"
    echo "]($base/$path)"
done | sort | diff -u "$work/links" -
tr -d '\r' < README.md | grep -Fx '## Runtime compatibility'

cd "$work/consumer"
dotnet new console -f net10.0 --no-restore
extract_block csharp > Program.cs
extract_block text > "$work/expected"
printf '1\n2\n1\n' | diff -u - "$work/expected"

# Start with the selected package locked, then repeat the README install and restore.
dotnet add package p.NET --version "[$version]" --no-restore
dotnet restore --use-lock-file --configfile "$work/NuGet.Config"
grep -Fq '"p.NET": {' packages.lock.json
grep -Fq "\"requested\": \"[$version, $version]\"" packages.lock.json
grep -Fq "\"resolved\": \"$version\"" packages.lock.json
cp packages.lock.json "$work/initial.lock"
dotnet add package p.NET --version "[$version]" --source "$work/feed"
dotnet restore --use-lock-file --configfile "$work/NuGet.Config"
dotnet restore --locked-mode --configfile "$work/NuGet.Config"
diff -u "$work/initial.lock" packages.lock.json
dotnet run -c Release --no-restore -p:LangVersion=14.0 -p:TreatWarningsAsErrors=true | tr -d '\r' > "$work/actual"
diff -u "$work/expected" "$work/actual"
echo "p.NET $version README, links, locked restore and dictionary output verified."
