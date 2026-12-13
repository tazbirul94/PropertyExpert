#!/usr/bin/env bash
# Deterministic architecture checks from docs/Plan.md ("Dependency rules", "Dependencies").
# Exit 1 on any violation. Passes vacuously while no projects exist.
set -uo pipefail
cd "$(dirname "$0")/.."
fail=0
bad() { echo "VIOLATION: $*"; fail=1; }

refs() { grep -o 'ProjectReference Include="[^"]*"' "$1" 2>/dev/null | sed 's/.*[\\\/]\(DamageAssessment\.[A-Za-z]*\)\.csproj"/\1/'; }
allowed() { # project -> allowed project references
  case "$1" in
    Domain) echo "";;
    Application) echo "Domain";;
    Infrastructure) echo "Application Domain";;
    Api) echo "Application Infrastructure";;
    UnitTests) echo "Domain Application";;
    IntegrationTests) echo "Api Infrastructure";;
  esac
}
for layer in Domain Application Infrastructure Api; do
  f="src/DamageAssessment.$layer/DamageAssessment.$layer.csproj"; [ -f "$f" ] || continue
  for r in $(refs "$f"); do
    n=${r#DamageAssessment.}; case " $(allowed "$layer") " in *" $n "*) ;; *) bad "$layer must not reference $n ($f)";; esac
  done
done
for t in UnitTests IntegrationTests; do
  f="tests/DamageAssessment.$t/DamageAssessment.$t.csproj"; [ -f "$f" ] || continue
  for r in $(refs "$f"); do
    n=${r#DamageAssessment.}; case " $(allowed "$t") " in *" $n "*) ;; *) bad "$t must not reference $n ($f)";; esac
  done
done
# Domain: no package references at all. Application: no EF Core / ASP.NET packages.
f=src/DamageAssessment.Domain/DamageAssessment.Domain.csproj
[ -f "$f" ] && grep -q '<PackageReference' "$f" && bad "Domain must not have package references"
f=src/DamageAssessment.Application/DamageAssessment.Application.csproj
[ -f "$f" ] && grep -Eq 'EntityFrameworkCore|AspNetCore|Npgsql' "$f" && bad "Application must not reference EF Core, ASP.NET or Npgsql"
# Forbidden packages (Plan: "Deliberately NOT used") anywhere.
forbidden='MediatR|AutoMapper|FluentValidation|Serilog|FluentAssertions|Moq|NSubstitute|FakeItEasy|Swashbuckle\.AspNetCore(\.SwaggerGen|\.Annotations|\.Newtonsoft|")|Scrutor'
paths=(); for x in src tests Directory.Packages.props; do [ -e "$x" ] && paths+=("$x"); done
if [ ${#paths[@]} -gt 0 ]; then
  hits=$(grep -rEho --include='*.csproj' --include='Directory.Packages.props' "($forbidden)" "${paths[@]}" 2>/dev/null | sort -u | tr '\n' ' ' || true)
  [ -n "$hits" ] && bad "forbidden package found (see Plan 'Deliberately NOT used'): $hits"
fi
# Source rules.
grep -rEn --include='*.cs' 'DateTime\.(UtcNow|Now|Today)|DateTimeOffset\.(UtcNow|Now)' src tests 2>/dev/null | grep -v '/Migrations/' | sed 's/^/VIOLATION: system clock (use TimeProvider): /' | grep . && fail=1
grep -rEn --include='*.cs' '\b(double|float)\b +[A-Za-z_]*(Amount|Threshold)' src 2>/dev/null | sed 's/^/VIOLATION: floating point money: /' | grep . && fail=1
grep -rEn --include='*.cs' 'Microsoft\.EntityFrameworkCore|Npgsql' src/DamageAssessment.Domain src/DamageAssessment.Application 2>/dev/null | sed 's/^/VIOLATION: persistence type in Domain\/Application: /' | grep . && fail=1
grep -rEn --include='*.cs' 'Thread\.Sleep|Task\.Delay\(' tests 2>/dev/null | sed 's/^/WARNING (check justified): sleep in tests: /' | grep .
grep -rEn --include='*.cs' 'BeginTransaction' src 2>/dev/null | grep -i migrat | sed 's/^/VIOLATION: migrations must not run in an explicit transaction: /' | grep . && fail=1
grep -rEn 'ports:|- "[0-9]+:[0-9]+"' docker-compose.yml 2>/dev/null | grep -E '"[0-9]+:[0-9]+"' | sed 's/^/VIOLATION: fixed host port in compose (use env-configurable range): /' | grep . && fail=1
# One top-level type per file, file named after the type (generated code, EF migrations and Program.cs excluded).
type_re='^(public|internal)[[:space:]]+((sealed|static|abstract|partial|readonly)[[:space:]]+)*(class|record|struct|enum|interface)[[:space:]]+(struct[[:space:]]+)?[A-Za-z_][A-Za-z0-9_]*'
while IFS= read -r f; do
  names=$(grep -E "$type_re" "$f" | sed -E 's/^(public|internal)[[:space:]]+((sealed|static|abstract|partial|readonly)[[:space:]]+)*(class|record|struct|enum|interface)[[:space:]]+(struct[[:space:]]+)?([A-Za-z_][A-Za-z0-9_]*).*/\6/')
  count=$(printf '%s\n' "$names" | grep -c . || true)
  if [ "$count" -gt 1 ]; then bad "$f declares $count top-level types ($(echo $names)); one type per file"
  elif [ "$count" -eq 1 ] && [ "$(basename "$f" .cs)" != "$names" ]; then bad "$f declares '$names'; the file must be named after the type"; fi
done < <(find src tests -name '*.cs' -not -path '*/obj/*' -not -path '*/bin/*' -not -path '*/Migrations/*' -not -name Program.cs 2>/dev/null)
[ $fail -eq 0 ] && echo "architecture check: OK" || { echo "architecture check: FAILED"; exit 1; }
