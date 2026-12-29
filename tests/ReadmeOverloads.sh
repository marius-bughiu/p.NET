#!/usr/bin/env bash
# From the repository root, use the cached 1.0.0 package or supply a Release DLL.
# bash tests/ReadmeOverloads.sh
# bash tests/ReadmeOverloads.sh src/PNet/bin/Release/net10.0/PNet.dll
set -euo pipefail

: "${TMPDIR:?Set TMPDIR to a temporary directory}"
work=$(mktemp -d "$TMPDIR/XXXXXXXX")
trap 'rm -rf "$work"' EXIT

# Compile both README snippets together. Only the metadata listing runs.
awk -v dir="$work" '
    { sub(/\r$/, "") }
    /^### Check an installed wrapper$/ { section = 1; next }
    section && /^## / { exit }
    section && /^```csharp$/ { file = ++block == 1 ? "Program.cs" : "Overloads.cs"; next }
    section && /^```text$/ { file = "signatures"; next }
    /^```/ { file = "" }
    file { print > (dir "/" file) }
' README.md

if [[ $# -eq 0 ]]; then
    feed=${NUGET_PACKAGES:-"$HOME/.nuget/packages"}
    reference='<PackageReference Include="p.NET" Version="[1.0.0]" />'
    warning=-
else
    feed=$work
    cp "$1" "$work/PNet.dll"
    reference='<Reference Include="PNet" HintPath="PNet.dll" />'
    warning=PNET0001
fi

cat > "$work/Check.csproj" <<EOF
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <OutputType>Exe</OutputType>
    <TargetFramework>net10.0</TargetFramework>
    <LangVersion>14.0</LangVersion>
    <Nullable>enable</Nullable>
    <TreatWarningsAsErrors>true</TreatWarningsAsErrors>
    <UseAppHost>false</UseAppHost>
  </PropertyGroup>
  <ItemGroup>$reference</ItemGroup>
</Project>
EOF

# Restore only from disk, leaving the existing package cache untouched.
dotnet build "$work/Check.csproj" -c Release -m:1 --source "$feed" \
    -p:RestorePackagesPath="$work/packages" -p:NuGetAudit=false
dotnet "$work/bin/Release/net10.0/Check.dll" | tr -d '\r' > "$work/actual"

for method in p_BaseGet p_BaseGet_1 p_BaseGetAllValues p_BaseGetAllValues_1; do
    grep -Fq ".$method;" "$work/Overloads.cs" || { echo "Missing selection for $method" >&2; exit 1; }
done
grep -E '^NameObjectCollectionBase\.p_BaseGet(AllValues)?(_1)?\(' "$work/actual" | sort > "$work/selected"
sort "$work/signatures" | diff -u - "$work/selected"
test "$(wc -l < "$work/selected")" -eq 4

while IFS= read -r line; do
    grep -Fxq "$line" "$work/actual" || { echo "Expected output line '$line'" >&2; exit 1; }
done <<EOF
NameObjectCollectionBase.p_BaseAdd(System.String, System.Object) -
List<T>.p_size -
List<T>.p_items -
TimeSpan.p_ticks $warning
Index.p_value $warning
KeyValuePair<TKey,TValue>.p_key $warning
KeyValuePair<TKey,TValue>.p_value $warning
DictionaryEntry.p_key $warning
DictionaryEntry.p_value $warning
ImmutableArray<T>.p_array $warning
EOF
echo "4/4 selected signatures, parameter order, properties and warning IDs verified."
