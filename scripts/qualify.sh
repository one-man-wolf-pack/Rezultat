#!/usr/bin/env bash
set -euo pipefail

root="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
artifacts="$root/artifacts"
feed="$artifacts/package/release"
qualification="$artifacts/qualification"
# Restore roots of the qualification projects and diamond cases; scripts/linux.sh moves them into its cache volume.
restore_root="${RezultatRestoreRoot:-$artifacts}"
packages="$restore_root/qualification/packages"
issued_feed="${REZULTAT_LOCAL_FEED:-$HOME/.local/share/nuget/rezultat}"
# The mixed-version diamond must consume the archive that was actually issued as 0.8.0 (review/096). A repack or a
# different file under the same version would compile the old library against other bytes and prove nothing.
issued_core_version=0.8.0
issued_core_sha256=4f2d6cdd7e84380515e559cdf42c2c14e8d9d357373b7d5e82e5c33389cc5469
issued_core_assembly=0.8.0.0
# The public previous-version diamond compiles one library against the issued stable baseline that package validation
# also uses (PackageValidationBaselineVersion). Its archive is downloaded from nuget.org and must be the repository-
# signed download recorded after that release; a re-signed or different file fails instead of standing in for it.
# A new hash for the same version needs a passing NuGet signature check and its other entries equal to the qualified
# archive; a new baseline version changes PackageValidationBaselineVersion and this entry in one change.
public_baseline_sha256() {
    case "$1" in
        1.0.0) echo 0b8a51cd224639a2d9376302af810d97fb3037b1aa891b7c84d9b2ba5ff99c43 ;;
        *) return 1 ;;
    esac
}
. "$root/scripts/release-record.sh"

export DOTNET_NOLOGO=1 DOTNET_CLI_TELEMETRY_OPTOUT=1 TESTINGPLATFORM_TELEMETRY_OPTOUT=1

package_version() {
    dotnet msbuild "$root/src/Rezultat" -getProperty:Version
}

repository_url() {
    local url
    url="$(dotnet msbuild "$root/src/Rezultat" -getProperty:RepositoryUrl)" || return 1
    release_repository_url_valid "$url" || { echo "RepositoryUrl is not a credential-free https://github.com/<owner>/<repo> URL." >&2; return 1; }
    echo "$url"
}

usage() {
    cat <<'EOF'
usage: scripts/qualify.sh <lane> [args]; normally reached through the root justfile (just --list)
  pack | pack-bound <commit> | consumers | diamond | diamond-historical | assertions | analyzers | alloc | publish <rid> |
  release <commit> <package-id>... | release-controls
EOF
}

# Restored in locked mode by the setup recipe; the archives land in the SDK package output. Arguments are passed to
# every dotnet pack.
pack() {
    local id
    rm -rf "$feed"
    for id in Rezultat Rezultat.Testing.Xunit Rezultat.Analyzers; do
        dotnet pack "$root/src/$id" -c Release --no-restore "$@"
    done
}

# The source-bound pack of the release lane. Source Link and the SCM commit are truthful only when every build input
# is the requested commit, so the checkout is checked first and the SDK reads the revision from its own Git metadata.
pack_bound() {
    local revision="${1:?commit required}" head url origin
    head="$(git -C "$root" rev-parse --verify HEAD)" || return 1
    [[ "$head" == "$revision" ]] || { echo "FAIL source-bound pack: HEAD $head, requested $revision" >&2; return 1; }
    [[ -z "$(git -C "$root" status --porcelain --untracked-files=all)" ]] \
        || { echo "FAIL source-bound pack: the checkout has modified or untracked files" >&2; return 1; }
    url="$(repository_url)" || { echo "FAIL source-bound pack: no agreed RepositoryUrl" >&2; return 1; }
    origin="$(git -C "$root" remote get-url origin)" || return 1
    [[ "$origin" == "$url" ]] || { echo "FAIL source-bound pack: origin is not RepositoryUrl $url" >&2; return 1; }
    pack -p:EnableSourceLink=true -p:EnableSourceControlManagerQueries=true -p:ContinuousIntegrationBuild=true
    echo "$revision" >"$feed/source-revision"
}

source_expectation() {
    local revision url
    url="$(repository_url)" || return 1
    expectation=(--repository-url "$url")
    [[ -f "$feed/source-revision" ]] || return 0
    revision="$(cat "$feed/source-revision")"
    release_revision_valid "$revision" || { echo "FAIL $feed/source-revision does not name a full commit" >&2; return 1; }
    [[ "$(git -C "$root" rev-parse --verify HEAD)" == "$revision" && -z "$(git -C "$root" status --porcelain --untracked-files=all)" ]] \
        || { echo "FAIL source-bound packages need the clean checkout of $revision" >&2; return 1; }
    expectation+=(--source-revision "$revision")
}

reset_package_cache() {
    rm -rf "$packages/rezultat" "$packages/rezultat.testing.xunit" "$packages/rezultat.analyzers"
    RezultatPackageVersion="$(package_version)"
    export RezultatPackageVersion
}

# Support tools of the solution, restored in locked mode by the setup recipe.
build_tool() {
    dotnet build "$1" -c Release --no-restore
}

build_clean() {
    dotnet_clean build "$1" --no-incremental "${@:2}"
}

dotnet_clean() {
    local verb="$1" project="$2"
    local output
    output="$(dotnet "$verb" "$project" -c Release "${@:3}" 2>&1)" || { echo "$output"; return 1; }
    if grep -Eq 'warning [A-Z]+[0-9]+' <<<"$output"; then
        echo "$output"
        echo "FAIL $verb $project with warnings"
        return 1
    fi
}

# Joins line- or comma-separated items into one sorted, de-duplicated comma list; empty input gives "".
sorted_list() {
    tr ',' '\n' | { grep -v '^$' || true; } | sort -u | paste -sd, -
}

# Builds one control and compares where its diagnostics of the kind land with the `// expect: CODE[,CODE]` markers
# on the intended lines of Cases/<name>.cs. Each item is <line>:<code>; a diagnostic outside the case file is
# elsewhere(<location>):<code>. Errors of any code count, so a build that fails for another reason does not pass.
# A missing diagnostic is an ordinary empty actual set, not an aborted run. Sets control_expected, control_actual,
# control_missing, control_unexpected and control_report, and control_built once the compiler ran; returns 1 unless
# the outcome is exactly the expected one.
control_outcome() {
    local project="$1" name="$2" kind="$3" codes="$4" language="$5"
    local source="$(dirname "$project")/Cases/$name.cs" output status=0 marked code_pattern=CS
    control_expected="" control_actual="" control_missing="" control_unexpected="" control_report="" control_built=0
    [[ -s "$source" ]] || { control_report="no readable fixture $source"; return 1; }
    control_expected="$({ grep -n '// expect: ' "$source" || true; } \
        | sed -E 's#^([0-9]+):.*// expect: ([A-Z0-9,]+).*#\1 \2#' \
        | awk '{ n = split($2, c, ","); for (i = 1; i <= n; i++) print $1 ":" c[i] }' | sorted_list)"
    # `-` in the manifest expects no diagnostic of the kind; it keeps the language column in place.
    [[ "$codes" == - ]] && codes=""
    marked="$(tr ',' '\n' <<<"$control_expected" | sed 's/^[0-9]*://' | sorted_list)"
    [[ "$marked" == "$(sorted_list <<<"$codes")" ]] \
        || { control_report="manifest expects '${codes:-none}', fixture markers give '${marked:-none}'"; return 1; }
    [[ "$kind" == error ]] && code_pattern='[A-Z]+'
    output="$(dotnet build "$project" --no-restore --no-incremental -c Release -p:Case="$name" \
        ${language:+-p:LangVersion="$language"} </dev/null 2>&1)" || status=$?
    control_built=1
    control_actual="$(sed -nE \
        -e "s#^(.*)\(([0-9]+),[0-9]+(,[0-9]+,[0-9]+)?\): $kind ($code_pattern[0-9]+): .*#\1|\2|\4#p" \
        -e "t" -e "s#^(.*): $kind ($code_pattern[0-9]+): .*#\1||\2#p" <<<"$output" \
        | awk -F'|' -v source="$source" '{
            if ($1 == source && $2 != "") print $2 ":" $3; else print "elsewhere(" $1 ($2 == "" ? "" : ":" $2) "):" $3
        }' | sorted_list)"
    control_missing="$(comm -23 <(tr ',' '\n' <<<"$control_expected") <(tr ',' '\n' <<<"$control_actual") | sorted_list)"
    control_unexpected="$(comm -13 <(tr ',' '\n' <<<"$control_expected") <(tr ',' '\n' <<<"$control_actual") | sorted_list)"
    control_report="exit $status; $({ grep -E ": (error|warning) [A-Z]+[0-9]+" <<<"$output" || true; } | sort -u)"
    [[ -z "$control_missing" && -z "$control_unexpected" ]] || return 1
    [[ "$kind" == error && $status -ne 0 ]] || [[ "$kind" == warning && $status -eq 0 ]]
}

# Reads a manifest of `name kind codes [columns...]` rows, failing visibly when it is unreadable or has no rows.
control_manifest() {
    local manifest="$1"
    [[ -r "$manifest" ]] || { echo "FAIL compiler controls: manifest $manifest is missing or unreadable"; return 1; }
    manifest_rows="$({ grep -vE '^[[:space:]]*(#|$)' "$manifest" || true; })"
    [[ -n "$manifest_rows" ]] || { echo "FAIL compiler controls: manifest $manifest has no cases"; return 1; }
}

# Runs every control of Cases/expected.txt. An optional witness manifest lists deliberately wrong controls, each with
# the exact missing and unexpected items its rejection must report (`-` for none); they keep the check itself honest.
compiler_controls() {
    local project="$root/qualification/$1/$1.csproj" witnesses="${2:-}"
    local cases="$root/qualification/$1/Cases" failures=0 count=0 witnessed=0 name kind codes language missing unexpected output
    local manifest_rows control_expected control_actual control_missing control_unexpected control_report control_built
    output="$(dotnet restore "$project" 2>&1)" || { echo "$output"; echo "FAIL $1: restore"; return 1; }
    control_manifest "$cases/expected.txt" || return 1
    while read -r name kind codes language; do
        count=$((count + 1))
        if control_outcome "$project" "$name" "$kind" "$codes" "$language"; then
            echo "PASS $name: $kind ${control_actual:-none}${language:+ (C# $language)}"
        elif [[ $control_built -eq 0 ]]; then
            echo "FAIL $name: expected $kind ${codes}; $control_report"
            failures=$((failures + 1))
        else
            echo "FAIL $name: expected $kind ${control_expected:-none}, actual ${control_actual:-none}${language:+ (C# $language)}"
            echo "  missing: ${control_missing:-none}; unexpected: ${control_unexpected:-none}"
            echo "  $control_report"
            failures=$((failures + 1))
        fi
    done <<<"$manifest_rows"
    if [[ -n "$witnesses" ]]; then
        control_manifest "$cases/$witnesses" || return 1
        while read -r name kind codes missing unexpected; do
            witnessed=$((witnessed + 1))
            [[ "$missing" == - ]] && missing=""
            [[ "$unexpected" == - ]] && unexpected=""
            if ! control_outcome "$project" "$name" "$kind" "$codes" "" && [[ $control_built -eq 1 ]] \
                && [[ "$control_missing" == "$missing" && "$control_unexpected" == "$unexpected" ]]; then
                echo "PASS witness $name: rejected, missing ${missing:-none}, unexpected ${unexpected:-none}"
            else
                echo "FAIL witness $name: expected rejection with missing ${missing:-none}, unexpected ${unexpected:-none};" \
                    "got missing ${control_missing:-none}, unexpected ${control_unexpected:-none}"
                echo "  $control_report"
                failures=$((failures + 1))
            fi
        done <<<"$manifest_rows"
    fi
    if [[ $failures -ne 0 ]]; then
        echo "FAIL $1: $failures of $count compiler controls and $witnessed witnesses failed"
        return 1
    fi
    echo "PASS $1: $count compiler controls, $witnessed witnesses"
}

extract_readme_examples() {
    local readme="$1" snippets="$2"
    rm -rf "$snippets"
    mkdir -p "$snippets"
    awk -v dir="$snippets" '
        /^```csharp$/ { file = sprintf("%s/example%02d.cs", dir, ++count); inside = 1; next }
        /^```ini$/ { file = sprintf("%s/example%02d.ini", dir, ++count); inside = 1; next }
        /^```csharp shouldly$/ { file = sprintf("%s/recipe%02d.shouldly", dir, ++count); inside = 1; next }
        /^```csharp http$/ { file = sprintf("%s/recipe%02d.httprecipe", dir, ++count); inside = 1; next }
        /^```csharp json$/ { file = sprintf("%s/recipe%02d.jsonrecipe", dir, ++count); inside = 1; next }
        /^```csharp async$/ { file = sprintf("%s/recipe%02d.asyncrecipe", dir, ++count); inside = 1; next }
        /^```csharp span$/ { file = sprintf("%s/recipe%02d.spanrecipe", dir, ++count); inside = 1; next }
        /^```$/ { if (inside) close(file); inside = 0; next }
        inside { print > file }
    ' "$readme"
    compgen -G "$snippets/*.cs" >/dev/null || { echo "FAIL $readme has no csharp examples"; return 1; }
}

readme_examples() {
    local project="$root/qualification/ReadmeExamples"
    local label readme snippets snippet
    dotnet restore "$project" >/dev/null
    for label in package root; do
        readme="$packages/rezultat/$RezultatPackageVersion/README.md"
        [[ "$label" == root ]] && readme="$root/README.md"
        snippets="$qualification/readme-$label"
        extract_readme_examples "$readme" "$snippets"
        for snippet in "$snippets"/*.cs; do
            build_clean "$project" -p:Snippet="$snippet"
            dotnet run --project "$project" -c Release --no-build
            echo "PASS $label README example $(basename "$snippet")"
        done
    done
}

readme_recipe() {
    local project="$root/qualification/$1" extension="$2"
    local snippets="$qualification/$1"
    extract_readme_examples "$packages/rezultat/$RezultatPackageVersion/README.md" "$snippets"
    compgen -G "$snippets/*.$extension" >/dev/null || { echo "FAIL packaged Rezultat README has no $extension block"; return 1; }
    build_clean "$project" -p:SnippetDirectory="$snippets"
    dotnet run --project "$project" -c Release --no-build
    echo "PASS $1"
}

consumers() {
    reset_package_cache
    build_clean "$root/qualification/PackageConsumer"
    dotnet run --project "$root/qualification/PackageConsumer" -c Release --no-build
    build_clean "$root/qualification/NullableDisabledConsumer"
    dotnet run --project "$root/qualification/NullableDisabledConsumer" -c Release --no-build
    compiler_controls CompilerControls witnesses.txt
    readme_examples
    shouldly_recipe
    readme_recipe HttpReadmeRecipe httprecipe
    readme_recipe JsonReadmeRecipe jsonrecipe
    readme_recipe AsyncReadmeRecipe asyncrecipe
    readme_recipe SpanReadmeRecipe spanrecipe
    build_tool "$root/qualification/PackageInspector"
    source_expectation
    dotnet run --project "$root/qualification/PackageInspector" -c Release --no-build -- Rezultat "${expectation[@]}" \
        "$root" "$RezultatPackageVersion" "$feed/Rezultat.$RezultatPackageVersion.nupkg" \
        "$feed/Rezultat.$RezultatPackageVersion.snupkg" "$packages" \
        "$artifacts/obj/PackageConsumer/project.assets.json" \
        "$artifacts/obj/NullableDisabledConsumer/project.assets.json" \
        "$artifacts/obj/ShouldlyRecipeConsumer/project.assets.json" \
        "$artifacts/obj/HttpReadmeRecipe/project.assets.json" \
        "$artifacts/obj/JsonReadmeRecipe/project.assets.json" \
        "$artifacts/obj/AsyncReadmeRecipe/project.assets.json" \
        "$artifacts/obj/SpanReadmeRecipe/project.assets.json"
    diamond
}

diamond_case() {
    local name="$1" candidate_sha="$2" inventory_core="$3" inventory_feed="$4" inventory_sha="$5" inventory_assembly="$6"
    local d="$root/qualification/Diamond" out="$qualification/diamond/$name" library_feed="$qualification/diamond/feed"
    local case_packages="$restore_root/qualification/diamond/$name/packages" restore
    rm -rf "$out" "$library_feed" "$case_packages"
    mkdir -p "$out/assets" "$library_feed"
    restore=(-p:RestorePackagesPath="$case_packages")
    build_clean "$d/Inventory" "${restore[@]}" -p:RezultatPackageVersion="$inventory_core"
    dotnet_clean pack "$d/Inventory" --no-build -o "$library_feed" "${restore[@]}" -p:RezultatPackageVersion="$inventory_core"
    cp "$artifacts/obj/DiamondInventory/project.assets.json" "$out/assets/DiamondInventory.json"
    build_clean "$d/Orders" "${restore[@]}"
    dotnet_clean pack "$d/Orders" --no-build -o "$library_feed" "${restore[@]}"
    cp "$artifacts/obj/DiamondOrders/project.assets.json" "$out/assets/DiamondOrders.json"
    build_clean "$d/App" "${restore[@]}"
    cp "$artifacts/obj/DiamondApp/project.assets.json" "$out/assets/DiamondApp.json"
    cp -R "$library_feed" "$out/feed"
    dotnet run --project "$d/App" -c Release --no-build -- "$candidate_assembly" "$inventory_assembly"
    dotnet run --project "$d/Inspector" -c Release --no-build -- "$name" "$case_packages" "$library_feed" \
        "$artifacts/bin/DiamondApp/release" "$out/assets" \
        "$RezultatPackageVersion" "$feed" "$candidate_sha" "$inventory_core" "$inventory_feed" "$inventory_sha"
}

diamond_candidate() {
    reset_package_cache
    build_tool "$root/qualification/Diamond/Inspector"
    candidate_sha="$(sha256sum "$feed/Rezultat.$RezultatPackageVersion.nupkg" | cut -d' ' -f1)"
    candidate_assembly="$(dotnet msbuild "$root/src/Rezultat" -getProperty:AssemblyVersion)"
}

diamond() {
    local issued="$qualification/diamond/issued" candidate_sha candidate_assembly
    # qualification/Diamond/NuGet.Config always lists this issued source; NuGet fails on a missing local source, so the
    # same-version case keeps it present and empty and every Rezultat archive can come only from the candidate feed.
    rm -rf "$issued"
    mkdir -p "$issued"
    diamond_candidate
    diamond_case same-version "$candidate_sha" "$RezultatPackageVersion" "$feed" "$candidate_sha" "$candidate_assembly"
    diamond_public
}

# Prints -1, 0 or 1 as the stable version $1 is lower than, equal to or higher than $2.
version_order() {
    local left right i
    [[ "$1" =~ ^[0-9]+\.[0-9]+\.[0-9]+$ && "$2" =~ ^[0-9]+\.[0-9]+\.[0-9]+$ ]] \
        || { echo "FAIL '$1' and '$2' are not both MAJOR.MINOR.PATCH versions" >&2; return 1; }
    IFS=. read -r -a left <<<"$1"
    IFS=. read -r -a right <<<"$2"
    for i in 0 1 2; do
        ((10#${left[i]} < 10#${right[i]})) && { echo -1; return 0; }
        ((10#${left[i]} > 10#${right[i]})) && { echo 1; return 0; }
    done
    echo 0
}

# Inventory stays compiled against the issued baseline from nuget.org while Orders and the app use the candidate.
# An equal ID/version cannot name both archives in one restore graph, so applicability is decided before the mixed
# restore: a lower candidate fails, an equal one is not applicable to an ordinary candidate and fails for source-bound
# archives of a release clone.
diamond_public() {
    local issued="$qualification/diamond/issued" baseline order expected archive actual candidate_sha candidate_assembly
    reset_package_cache
    baseline="$(dotnet msbuild "$root/src/Rezultat" -getProperty:PackageValidationBaselineVersion)"
    [[ -n "$baseline" ]] || { echo "FAIL public diamond: no PackageValidationBaselineVersion"; return 1; }
    order="$(version_order "$RezultatPackageVersion" "$baseline")" || return 1
    if [[ "$order" == -1 ]]; then
        echo "FAIL public diamond: candidate Rezultat $RezultatPackageVersion is lower than the issued baseline $baseline"
        return 1
    elif [[ "$order" == 0 && -f "$feed/source-revision" ]]; then
        echo "FAIL public diamond: release candidate Rezultat $RezultatPackageVersion must be higher than the issued baseline $baseline"
        return 1
    elif [[ "$order" == 0 ]]; then
        echo "NOT APPLICABLE public previous-version diamond: candidate Rezultat $RezultatPackageVersion equals the issued baseline $baseline"
        return 0
    fi
    expected="$(public_baseline_sha256 "$baseline")" \
        || { echo "FAIL public diamond: no recorded nuget.org SHA-256 for the issued Rezultat $baseline"; return 1; }
    rm -rf "$issued"
    mkdir -p "$issued"
    archive="$issued/Rezultat.$baseline.nupkg"
    curl -fsSL -o "$archive" "https://api.nuget.org/v3-flatcontainer/rezultat/$baseline/rezultat.$baseline.nupkg" \
        || { echo "FAIL public diamond: cannot download Rezultat $baseline from nuget.org"; return 1; }
    actual="$(sha256sum "$archive" | cut -d' ' -f1)"
    [[ "$actual" == "$expected" ]] \
        || { echo "FAIL public diamond: nuget.org Rezultat $baseline has sha256 $actual, recorded $expected"; return 1; }
    diamond_candidate
    diamond_case public-previous "$candidate_sha" "$baseline" "$issued" "$expected" "${baseline%%.*}.0.0.0"
}

diamond_historical() {
    local issued="$qualification/diamond/issued" archive="$issued_feed/Rezultat.$issued_core_version.nupkg" actual candidate_sha
    local candidate_assembly
    reset_package_cache
    [[ "$RezultatPackageVersion" != "$issued_core_version" ]] || { echo "FAIL candidate must differ from issued $issued_core_version"; return 1; }
    [[ -f "$archive" ]] || { echo "FAIL issued Rezultat $issued_core_version not found: $archive (set REZULTAT_LOCAL_FEED)"; return 1; }
    actual="$(sha256sum "$archive" | cut -d' ' -f1)"
    [[ "$actual" == "$issued_core_sha256" ]] || { echo "FAIL $archive has sha256 $actual, issued $issued_core_sha256"; return 1; }
    rm -rf "$issued"
    mkdir -p "$issued"
    cp "$archive" "$issued/"
    diamond_candidate
    diamond_case mixed-version "$candidate_sha" "$issued_core_version" "$issued" "$issued_core_sha256" "$issued_core_assembly"
}

# Runs one xUnit consumer pair. Expected-failure fixtures make the runner exit non-zero, so the exit
# code is only checked to be the runner's "tests failed" value; the native report carries the evidence.
xunit_v3_pair() {
    local version="$1" project="$root/qualification/XunitV3Consumer" status=0
    local report="$qualification/runner-reports/v3-$version"
    build_clean "$project" -p:XunitV3Version="$version"
    rm -rf "$report"
    dotnet test --project "$project" -c Release --no-build --results-directory "$report" \
        --report-xunit-xml --report-xunit-xml-filename results.xml >"$report.log" 2>&1 || status=$?
    [[ $status -eq 2 ]] || { cat "$report.log"; echo "FAIL xunit.v3 $version: dotnet test exit $status, expected 2 (test failures)"; return 1; }
    status=0
    "$artifacts/bin/XunitV3Consumer/release/XunitV3Consumer" -reporter json -noAutoReporters -noColor \
        >"$report/native.log" 2>&1 || status=$?
    [[ $status -eq 1 ]] || { cat "$report/native.log"; echo "FAIL xunit.v3 $version: native runner exit $status, expected 1"; return 1; }
    dotnet run --project "$root/qualification/RunnerReports" -c Release --no-build -- \
        v3 "$version" "$report/results.xml" "$report/native.log"
    mkdir -p "$qualification/assets/XunitV3Consumer-$version"
    cp "$artifacts/obj/XunitV3Consumer/project.assets.json" "$qualification/assets/XunitV3Consumer-$version/"
}

# dotnet test takes its mode from the global.json of the working directory, and the repository one selects
# Microsoft.Testing.Platform. The xUnit v2 projects run with VSTest from a directory whose global.json is the
# repository one with only the runner changed, so the SDK version keeps its single owner.
vstest_directory() {
    local directory="$qualification/vstest" sdk
    mkdir -p "$directory"
    sed 's/"runner": "Microsoft.Testing.Platform"/"runner": "VSTest"/' "$root/global.json" >"$directory/global.json"
    grep -q '"runner": "VSTest"' "$directory/global.json" \
        || { echo "FAIL $root/global.json has no Microsoft.Testing.Platform runner to replace" >&2; return 1; }
    sdk="$(cd "$directory" && dotnet --version)" || return 1
    [[ "$sdk" == "$(cd "$root" && dotnet --version)" ]] || { echo "FAIL the VSTest directory resolves SDK $sdk" >&2; return 1; }
    echo "$directory"
}

xunit_v2_pair() {
    local project="$root/qualification/XunitV2Consumer" status=0 vstest
    local report="$qualification/runner-reports/v2"
    vstest="$(vstest_directory)" || return 1
    build_clean "$project"
    rm -rf "$report"
    (cd "$vstest" && dotnet test "$project" -c Release --no-build --logger "trx;LogFileName=results.trx" \
        --results-directory "$report") >"$report.log" 2>&1 || status=$?
    [[ $status -eq 1 ]] || { cat "$report.log"; echo "FAIL xunit v2: dotnet test exit $status, expected 1 (test failures)"; return 1; }
    dotnet run --project "$root/qualification/RunnerReports" -c Release --no-build -- \
        v2 "xunit 2.9.3/VSTest" "$report/results.trx"
    mkdir -p "$qualification/assets/XunitV2Consumer"
    cp "$artifacts/obj/XunitV2Consumer/project.assets.json" "$qualification/assets/XunitV2Consumer/"
}

readme_facts() {
    local label="$1" project="$2" snippets="$3" pattern="$4" status=0
    local report="$qualification/runner-reports/$label" readme_count facts total
    # Without README facts the project's own facts could still make the counts agree.
    compgen -G "$snippets/$pattern" >/dev/null || { echo "FAIL $label: no README input $snippets/$pattern"; return 1; }
    readme_count="$(cat "$snippets"/$pattern | grep -c '\[Fact\]' || true)"
    [[ $readme_count -gt 0 ]] \
        || { echo "FAIL $label: expected at least 1 README fact in $snippets/$pattern, found $readme_count"; return 1; }
    build_clean "$project" -p:SnippetDirectory="$snippets"
    rm -rf "$report"
    dotnet test --project "$project" -c Release --no-build --results-directory "$report" \
        --report-xunit-xml --report-xunit-xml-filename results.xml || status=$?
    facts="$({ cat "$snippets"/$pattern; find "$project" -maxdepth 1 -name '*.cs' -exec cat {} +; } | grep -c '\[Fact\]' || true)"
    total="missing $report/results.xml"
    [[ -r "$report/results.xml" ]] && total="$({ grep -oE '<assembly [^>]*' "$report/results.xml" || true; } \
        | { grep -oE ' (total|passed|failed|errors)="[0-9]+"' || true; } | tr -d ' ' | paste -sd' ' -)"
    if [[ $status -eq 0 && $facts -gt 0 && "$total" == *"total=\"$facts\""* && "$total" == *"passed=\"$facts\""* ]]; then
        echo "PASS $label: $facts facts ($total)"
    else
        echo "FAIL $label: exit $status, $facts facts, report $total"
        return 1
    fi
}

# The same README snippets under xUnit v2 with VSTest, run like XunitV2Consumer.
readme_facts_v2() {
    local label="$1" project="$2" snippets="$3" status=0 vstest
    local report="$qualification/runner-reports/$label" facts total
    vstest="$(vstest_directory)" || return 1
    compgen -G "$snippets/*.cs" >/dev/null || { echo "FAIL $label: no README input $snippets/*.cs"; return 1; }
    build_clean "$project" -p:SnippetDirectory="$snippets"
    rm -rf "$report"
    (cd "$vstest" && dotnet test "$project" -c Release --no-build -p:SnippetDirectory="$snippets" \
        --logger "trx;LogFileName=results.trx" --results-directory "$report") || status=$?
    facts="$(cat "$snippets"/*.cs | grep -c '\[Fact\]' || true)"
    total="missing $report/results.trx"
    [[ -r "$report/results.trx" ]] && total="$({ grep -oE '<Counters [^>]*' "$report/results.trx" || true; } \
        | { grep -oE ' (total|passed|failed)="[0-9]+"' || true; } | tr -d ' ' | paste -sd' ' -)"
    if [[ $status -eq 0 && $facts -gt 0 && "$total" == *"total=\"$facts\""* && "$total" == *"passed=\"$facts\""* ]]; then
        echo "PASS $label: $facts facts ($total)"
    else
        echo "FAIL $label: exit $status, $facts facts, report $total"
        return 1
    fi
}

assertion_readme_examples() {
    local snippets="$qualification/assertion-readme"
    extract_readme_examples "$packages/rezultat.testing.xunit/$RezultatPackageVersion/README.md" "$snippets"
    readme_facts readme "$root/qualification/AssertionReadmeExamples" "$snippets" '*.cs'
    readme_facts_v2 readme-v2 "$root/qualification/AssertionReadmeExamplesV2" "$snippets"
}

# Compiles the recipe from the installed package README, never from a checkout copy, so the shipped text is checked.
shouldly_recipe() {
    local snippets="$qualification/shouldly-readme"
    extract_readme_examples "$packages/rezultat/$RezultatPackageVersion/README.md" "$snippets"
    mkdir -p "$qualification/runner-reports"
    readme_facts shouldly-recipe "$root/qualification/ShouldlyRecipeConsumer" "$snippets" '*.shouldly'
}

assertions() {
    reset_package_cache
    rm -rf "$qualification/runner-reports" "$qualification/assets"
    mkdir -p "$qualification/runner-reports"
    build_clean "$root/qualification/AssertionConsumer"
    dotnet run --project "$root/qualification/AssertionConsumer" -c Release --no-build
    build_clean "$root/qualification/AssertionNullableDisabledConsumer"
    dotnet run --project "$root/qualification/AssertionNullableDisabledConsumer" -c Release --no-build
    compiler_controls AssertionCompilerControls
    assertion_readme_examples
    build_tool "$root/qualification/RunnerReports"
    xunit_v2_pair
    xunit_v3_pair 4.0.1
    xunit_v3_pair 4.0.2
    build_tool "$root/qualification/PackageInspector"
    source_expectation
    dotnet run --project "$root/qualification/PackageInspector" -c Release --no-build -- Rezultat.Testing.Xunit "${expectation[@]}" \
        "$root" "$RezultatPackageVersion" "$feed/Rezultat.Testing.Xunit.$RezultatPackageVersion.nupkg" \
        "$feed/Rezultat.Testing.Xunit.$RezultatPackageVersion.snupkg" "$packages" \
        "$artifacts/obj/AssertionConsumer/project.assets.json" \
        "$artifacts/obj/AssertionNullableDisabledConsumer/project.assets.json" \
        "$qualification/assets/XunitV2Consumer/project.assets.json" \
        "$artifacts/obj/AssertionReadmeExamplesV2/project.assets.json" \
        "$qualification/assets/XunitV3Consumer-4.0.1/project.assets.json" \
        "$qualification/assets/XunitV3Consumer-4.0.2/project.assets.json"
}

analyzer_build() {
    local label="$1" mode="$2" project="$3" status=0
    local log="$qualification/analyzer-logs/$label.log" properties=()
    shift 3
    while [[ $# -gt 0 && "$1" != -- ]]; do properties+=("$1"); shift; done
    shift
    # SDK 10.0.403 to 10.0.405: the console logger prints each diagnostic twice even with NoSummary, which would fail
    # the exactly-once check of AnalyzerReports. Return to the console log once it reports every diagnostic once.
    dotnet build "$project" -c Release --no-incremental -tl:off -noconlog -flp:"logfile=$log;verbosity=minimal;NoSummary" \
        ${properties[@]+"${properties[@]}"} </dev/null >/dev/null 2>&1 || status=$?
    dotnet run --project "$root/qualification/AnalyzerReports" -c Release --no-build -- "$label" "$mode" "$status" "$log" "$@" \
        || { cat "$log"; return 1; }
}

analyzers() {
    local q="$root/qualification" library_feed="$qualification/library-feed" snippets="$qualification/analyzer-readme"
    local corpus=("$q/AnalyzerConsumer" "$q/AnalyzerLibrary")
    reset_package_cache
    rm -rf "$qualification/analyzer-logs" "$qualification/analyzer-assets" "$library_feed" "$packages/rezultat.qualification.analyzerlibrary"
    mkdir -p "$qualification/analyzer-logs" "$qualification/analyzer-assets"
    build_tool "$q/AnalyzerReports"
    analyzer_build direct-warning warning "$q/AnalyzerConsumer" -- "${corpus[@]}"
    cp "$artifacts/obj/AnalyzerConsumer/project.assets.json" "$qualification/analyzer-assets/AnalyzerConsumer.json"
    cp "$artifacts/obj/AnalyzerLibrary/project.assets.json" "$qualification/analyzer-assets/AnalyzerLibrary.json"
    # Build only the consumer: -warnaserror and global properties would otherwise also apply to the referenced
    # library, whose own RZT0001 is not part of the consumer's severity configuration and would fail these checks.
    local consumer=("$q/AnalyzerConsumer" -p:BuildProjectReferences=false)
    analyzer_build direct-error error "${consumer[@]}" -p:RztSeverity=error -- "$q/AnalyzerConsumer"
    analyzer_build direct-none none "${consumer[@]}" -p:RztSeverity=none -- "$q/AnalyzerConsumer"
    analyzer_build direct-warnaserror wae "${consumer[@]}" -warnaserror -- "$q/AnalyzerConsumer"
    analyzer_build direct-treat-warnings-as-errors wae "${consumer[@]}" -p:TreatWarningsAsErrors=true -- "$q/AnalyzerConsumer"
    analyzer_build direct-rule-as-error error "${consumer[@]}" -p:WarningsAsErrors=RZT0001 -- "$q/AnalyzerConsumer"
    analyzer_build wrapper-homonyms warning "$q/AnalyzerWrapperHomonyms" -- "$q/AnalyzerLibrary" "$q/AnalyzerWrapperHomonyms"
    analyzer_build downstream-project warning "$q/AnalyzerDownstream" -- "$q/AnalyzerLibrary" "$q/AnalyzerDownstream"
    cp "$artifacts/obj/AnalyzerDownstream/project.assets.json" "$qualification/analyzer-assets/AnalyzerDownstream.json"
    dotnet pack "$q/AnalyzerLibrary" -c Release -o "$library_feed" >"$qualification/analyzer-logs/library-pack.log" 2>&1 \
        || { cat "$qualification/analyzer-logs/library-pack.log"; return 1; }
    analyzer_build packed-library-consumer warning "$q/AnalyzerPackedConsumer" -- "$q/AnalyzerPackedConsumer"
    cp "$artifacts/obj/AnalyzerPackedConsumer/project.assets.json" "$qualification/analyzer-assets/AnalyzerPackedConsumer.json"
    analyzer_build core-only warning "$q/AnalyzerCoreOnly" -- "$q/AnalyzerCoreOnly"
    cp "$artifacts/obj/AnalyzerCoreOnly/project.assets.json" "$qualification/analyzer-assets/AnalyzerCoreOnly.json"
    extract_readme_examples "$packages/rezultat.analyzers/$RezultatPackageVersion/README.md" "$snippets"
    mv "$snippets"/*.ini "$qualification/analyzer-readme.ini"
    analyzer_build readme-warning warning "$q/AnalyzerReadmeExamples" -p:SnippetDirectory="$snippets" -- "$snippets"
    cp "$qualification/analyzer-readme.ini" "$snippets/.editorconfig"
    analyzer_build readme-editorconfig-error error "$q/AnalyzerReadmeExamples" -p:SnippetDirectory="$snippets" -- "$snippets"
    build_tool "$q/AnalyzerInspector"
    source_expectation
    dotnet run --project "$q/AnalyzerInspector" -c Release --no-build -- "${expectation[@]}" "$root" "$RezultatPackageVersion" \
        "$feed/Rezultat.Analyzers.$RezultatPackageVersion.nupkg" "$packages" \
        "$library_feed/Rezultat.Qualification.AnalyzerLibrary.1.0.0.nupkg" \
        --direct "$qualification/analyzer-assets/AnalyzerConsumer.json" "$qualification/analyzer-assets/AnalyzerLibrary.json" \
        --absent "$qualification/analyzer-assets/AnalyzerDownstream.json" "$qualification/analyzer-assets/AnalyzerPackedConsumer.json" \
        "$qualification/analyzer-assets/AnalyzerCoreOnly.json"
}

alloc() {
    reset_package_cache
    build_clean "$root/qualification/AllocationControls"
    dotnet run --project "$root/qualification/AllocationControls" -c Release --no-build
}

publish() {
    local rid="${1:?runtime identifier required}"
    local project="$root/qualification/PackageConsumer"
    local rooting mode output
    reset_package_cache
    for rooting in rooted unrooted; do
        for mode in trimmed aot; do
            local properties=(-p:PublishTrimmed=true -p:TrimmerSingleWarn=false)
            [[ "$mode" == aot ]] && properties=(-p:PublishAot=true -p:TrimmerSingleWarn=false)
            [[ "$rooting" == unrooted ]] && properties+=(-p:RezultatRootLibrary=false)
            output="$qualification/publish/$rooting-$mode-$rid"
            rm -rf "$output"
            dotnet publish "$project" -c Release -r "$rid" --self-contained \
                -p:ArtifactsPivots="release_${rid}_${rooting}_$mode" "${properties[@]}" -o "$output"
            "$output/PackageConsumer"
            echo "PASS $rooting $mode $rid publication"
        done
    done
}

release() {
    local revision snapshot packages id version found archives record url
    revision="$(git -C "$root" rev-parse --verify --end-of-options "${1:?commit required}^{commit}")" || return 1
    shift
    [[ $# -gt 0 ]] || { echo 'at least one package id required' >&2; return 1; }
    for id in "$@"; do
        release_known_id "$id" || { echo "Unknown package id: $id" >&2; return 1; }
    done
    snapshot="$artifacts/release/$revision"
    packages="$(release_packages "$snapshot")"
    bash "$root/scripts/linux.sh" --remove-caches "$snapshot/artifacts"
    rm -rf "$snapshot"
    # Build only an isolated clean checkout of the commit: the working tree may hold modified or untracked inputs,
    # and attributing them to the commit would make the source record and Source Link false. The clone keeps Git
    # metadata for the SDK; its origin is the agreed credential-free repository of that commit, not this checkout.
    git clone --quiet --no-checkout --no-hardlinks "$root" "$snapshot"
    url="$(git -C "$snapshot" show "$revision:src/Directory.Build.props" | release_repository_url -)" \
        || { echo "No agreed repository URL in $revision." >&2; return 1; }
    git -C "$snapshot" remote set-url origin "$url"
    git -C "$snapshot" -c advice.detachedHead=false checkout --quiet --detach "$revision"
    release_pack_bound "$snapshot" "$revision"
    [[ "$(cat "$packages/source-revision")" == "$revision" ]] || { echo "Packages in $packages are not bound to $revision" >&2; return 1; }
    for id in "$@"; do
        found=("$packages/$id".[0-9]*.nupkg)
        [[ ${#found[@]} -eq 1 && -f "${found[0]}" ]] || { echo "Expected one $id package in $packages" >&2; return 1; }
        version="$(release_nuspec_value "${found[0]}" version)" || return 1
        archives=("$packages/$id.$version.nupkg")
        release_has_symbols "$id" && archives+=("$packages/$id.$version.snupkg")
        release_bound "${archives[0]}" "$revision" "$url" || { echo "No source record written for $id $version." >&2; return 1; }
        record="$packages/$id.$version.record"
        if ! release_record "$id" "$version" "$revision" "${archives[@]}" >"$record.partial"; then
            rm -f "$record.partial"
            echo "No source record written for $id $version." >&2
            return 1
        fi
        mv "$record.partial" "$record"
        echo "Recorded $id $version from $revision: $record"
    done
}

command="${1:-}"
[[ $# -gt 0 ]] && shift
case "$command" in
    pack) pack ;;
    pack-bound) pack_bound "$@" ;;
    consumers) consumers ;;
    diamond) diamond ;;
    diamond-historical) diamond_historical ;;
    assertions) assertions ;;
    alloc) alloc ;;
    publish) publish "$@" ;;
    analyzers) analyzers ;;
    release) release "$@" ;;
    release-controls) bash "$root/qualification/ReleaseControls/run.sh" "$root" ;;
    *) usage; exit 2 ;;
esac
