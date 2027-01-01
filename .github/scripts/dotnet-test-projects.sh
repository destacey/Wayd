#!/usr/bin/env bash
# Runs one half of the .NET test suite, or one shard of the integration half.
#
#   unit                  every test project that does NOT need Docker
#   integration [shard]   the Testcontainers suites (SQL Server), which need Docker; they share one engine
#                         this script starts, unless WAYD_TEST_SQLSERVER already names one. With a shard,
#                         only that shard's suites (see integration_shards below); without, all of them.
#
# Set COLLECT_COVERAGE=true to also collect Cobertura coverage (rules in testconfig.json). It is
# opt-in because instrumentation slows the run noticeably, and PRs do not publish a coverage report
# -- only the main-branch build does, where the extra time is not on anyone's feedback loop.
#
# The split is derived from Wayd.slnx at run time rather than hard-coded, so a new test project cannot
# be silently dropped from CI. A project is "integration" iff its .csproj has a PackageReference to a
# Testcontainers module -- the dependency that actually requires a Docker daemon, rather than a name or
# trait convention that can drift out of sync with what the project really needs. Directory.Build.targets
# stamps the Requires=Docker trait from the same signal, so a test's trait and the job it runs in agree.
# (Category is by project name, so a *.IntegrationTests project that needs no Docker runs in "unit".)
#
# This runs on the Linux CI runner AND on a developer's machine, where on Windows that means Git Bash.
# Keep the text processing to POSIX sed/tr: Git Bash's grep refuses `-P` outside a unibyte or UTF-8
# locale, and a matcher that silently finds nothing here selects no projects and tests nothing.
#
# The selection is handed to `dotnet test --solution` as a generated solution filter (.slnf). Two
# alternatives do not work here: `--project` takes only ONE project, and a solution-wide `--filter` fails
# every test module in which it matches nothing (Microsoft.Testing.Platform exit code 8, "zero tests ran").
set -euo pipefail

mode="${1:?usage: dotnet-test-projects.sh <unit|integration [shard]>}"
shard="${2:-}"
collect_coverage="${COLLECT_COVERAGE:-false}"
cd "$(dirname "$0")/../.."

# The integration shards CI runs as parallel jobs. A suite long enough to set the pace of the whole run gets a
# shard of its own, keyed here by shard name; `other` is every integration project no shard names, so a new
# suite lands there rather than in no job at all.
#
# The integration matrix in .github/workflows/docker.yml must list exactly shard_names, in this order. CI passes
# each job's strategy.job-index and job-total, and a job whose index does not hold its shard here fails: a
# dropped, duplicated, extra or reordered matrix entry would otherwise leave suites in no job while CI passes.
declare -A integration_shards=(
    [infrastructure]="Wayd.Infrastructure.IntegrationTests"
    [api]="Wayd.Web.Api.IntegrationTests"
)
shard_names=(infrastructure api other)

case "$mode" in
    unit)
        if [[ -n "$shard" ]]; then
            echo "The unit half has no shards (got '$shard')." >&2
            exit 1
        fi
        ;;
    integration)
        if [[ -n "$shard" && "$shard" != "other" && -z "${integration_shards[$shard]:-}" ]]; then
            echo "Unknown integration shard '$shard'; expected one of: ${shard_names[*]}." >&2
            exit 1
        fi
        if [[ -n "${WAYD_TEST_SHARD_COUNT:-}" ]]; then
            index="${WAYD_TEST_SHARD_INDEX:?WAYD_TEST_SHARD_INDEX must be set with WAYD_TEST_SHARD_COUNT}"
            if [[ "$WAYD_TEST_SHARD_COUNT" != "${#shard_names[@]}" || ! "$index" =~ ^[0-9]+$ \
                || "${shard_names[$index]:-}" != "$shard" ]]; then
                echo "The integration matrix in docker.yml does not match this script: job $index of $WAYD_TEST_SHARD_COUNT runs '$shard', but the matrix must list exactly: ${shard_names[*]} (in that order)." >&2
                exit 1
            fi
        fi
        ;;
    *)
        echo "usage: dotnet-test-projects.sh <unit|integration [shard]>" >&2
        exit 1
        ;;
esac

if [[ ${#shard_names[@]} -ne $((${#integration_shards[@]} + 1)) || "${shard_names[-1]}" != "other" ]]; then
    echo "shard_names must list every integration_shards key, then other." >&2
    exit 1
fi
for name in "${shard_names[@]:0:${#shard_names[@]}-1}"; do
    if [[ -z "${integration_shards[$name]:-}" ]]; then
        echo "shard_names lists '$name', which integration_shards does not define." >&2
        exit 1
    fi
done

# The shard a dedicated project belongs to, by project name.
declare -A dedicated_shard=()
for name in "${!integration_shards[@]}"; do
    dedicated_shard["${integration_shards[$name]}"]="$name"
done

# Extracted with sed rather than `grep -oP`: PCRE is a GNU extension, absent from BSD/macOS grep and
# refused by Git Bash's grep unless the locale is unibyte or UTF-8. On a Windows dev box it therefore
# matched nothing and the run selected no projects. Splitting on '<' first keeps one element per line,
# so the greedy `.*` cannot reach past the element it is matching.
mapfile -t all_projects < <(tr '<' '\n' < Wayd.slnx | sed -n 's/^Project .*Path="\([^"]*\)".*/\1/p')

selected=()
declare -A found_dedicated=()
for proj in "${all_projects[@]}"; do
    # Only test projects are candidates; src projects have no tests to run.
    [[ "$proj" == *Tests.csproj ]] || continue
    # Matched on a PackageReference to any Testcontainers module, not the bare word: a comment or an
    # unrelated string mentioning Testcontainers must not move a project into the Docker job. Keep this
    # in step with the prefix match in Directory.Build.targets, which stamps the Requires=Docker trait.
    if grep -qE '<PackageReference[^>]*Include="Testcontainers' "$proj"; then
        [[ "$mode" == "integration" ]] || continue
        project_name="$(basename "$proj" .csproj)"
        project_shard="${dedicated_shard[$project_name]:-other}"
        [[ "$project_shard" == "other" ]] || found_dedicated["$project_name"]=1
        if [[ -z "$shard" || "$shard" == "$project_shard" ]]; then
            selected+=("$proj")
        fi
    else
        [[ "$mode" == "unit" ]] && selected+=("$proj")
    fi
done

# A shard naming a project that was renamed, removed or no longer uses Testcontainers would otherwise test
# nothing while that project ran in `other`, or nowhere.
if [[ "$mode" == "integration" ]]; then
    for project_name in "${!dedicated_shard[@]}"; do
        if [[ -z "${found_dedicated[$project_name]:-}" ]]; then
            echo "Integration shard '${dedicated_shard[$project_name]}' names $project_name, which is not a Testcontainers test project in Wayd.slnx." >&2
            exit 1
        fi
    done
fi

label="$mode${shard:+ ($shard)}"

if [[ ${#selected[@]} -eq 0 ]]; then
    echo "No $label test projects found — the Wayd.slnx parse or the Testcontainers heuristic broke." >&2
    exit 1
fi

echo "Running ${#selected[@]} $label test project(s):"
printf '  %s\n' "${selected[@]}"

# A solution filter needs Windows-style separators and its paths relative to the named solution.
filter="test-${mode}${shard:+-$shard}.slnf"
{
    printf '{\n  "solution": {\n    "path": "Wayd.slnx",\n    "projects": [\n'
    for i in "${!selected[@]}"; do
        sep=","
        [[ $i -eq $((${#selected[@]} - 1)) ]] && sep=""
        # JSON needs each Windows separator escaped, so "a/b" is written as "a\b".
        printf '      "%s"%s\n' "$(printf '%s' "${selected[$i]}" | sed 's#/#\\\\#g')" "$sep"
    done
    printf '    ]\n  }\n}\n'
} > "$filter"

parallel_args=()
if [[ "$mode" == "integration" ]]; then
    # One SQL Server for the whole run, shared by every suite through WAYD_TEST_SQLSERVER; each suite creates a
    # database of its own on it (SqlServerTestDatabase). The image ships system databases older than its
    # binaries, so every first boot spends about a minute upgrading them -- paid once here instead of once per
    # suite. A developer who already runs an engine can point WAYD_TEST_SQLSERVER at it and none is started.
    if [[ -z "${WAYD_TEST_SQLSERVER:-}" ]]; then
        # sed, not `grep -oP` -- see the note on the project list above. Matched against the whole const
        # declaration so an unrelated `Name = "..."` appearing later cannot be picked up instead.
        image="$(sed -n 's/.*const string Name = "\([^"]*\)".*/\1/p' Wayd.Common/tests/Wayd.Tests.Containers/SqlServerTestImage.cs)"
        if [[ -z "$image" ]]; then
            echo "Could not read the SQL Server image from SqlServerTestImage.cs — the const was renamed or moved." >&2
            exit 1
        fi
        echo "Pulling $image"
        docker pull --quiet "$image"

        container="wayd-test-sqlserver-$$"
        # Random per run, and only ever on loopback. Meets SQL Server's complexity rule (upper, lower, digit, symbol).
        password="Wayd-$(od -An -N12 -tx1 /dev/urandom | tr -d ' \n')-T1"
        startup_timeout="${SQLSERVER_STARTUP_TIMEOUT_SECONDS:-240}"

        remove_container() {
            docker rm --force --volumes "$container" > /dev/null 2>&1 || true
        }
        print_log() {
            # An out-of-memory error is followed by a memory report far longer than the tail below.
            echo "SQL Server errors (last 20 lines):" >&2
            docker logs "$container" 2>&1 | grep -A1 -E 'Error: [0-9]+, Severity' | tail -n 20 >&2 || true
            echo "SQL Server log (tail):" >&2
            docker logs --tail 80 "$container" >&2 2>&1 || true
        }

        # One sample of the machine and the engine. The host half needs Linux's /proc, so Git Bash skips it.
        sample_query="SET NOCOUNT ON;
            SELECT CONCAT('sql: ', physical_memory_in_use_kb / 1024, ' MB in use, low=', CAST(process_physical_memory_low AS int),
                ', idle sessions=', (SELECT COUNT(*) FROM sys.dm_exec_sessions WHERE is_user_process = 1 AND status = 'sleeping'))
            FROM sys.dm_os_process_memory;
            SELECT CONCAT('  ', DB_NAME(r.database_id), ' #', r.session_id, ' ', r.status, ' ', r.command, ' for ', r.total_elapsed_time,
                ' ms, wait=', ISNULL(r.wait_type, '-'), ' ', r.wait_time, ' ms, blocked by ', r.blocking_session_id, ': ',
                REPLACE(REPLACE(LEFT(t.text, 100), CHAR(13), ' '), CHAR(10), ' '))
            FROM sys.dm_exec_requests r JOIN sys.dm_exec_sessions s ON s.session_id = r.session_id
            OUTER APPLY sys.dm_exec_sql_text(r.sql_handle) t
            WHERE s.is_user_process = 1 AND r.session_id <> @@SPID;"
        take_sample() {
            echo "--- $(date -u +%H:%M:%S)"
            if [[ -r /proc/pressure/memory ]]; then
                awk '/^(MemAvailable|SwapFree):/ { printf "%s %d MB  ", $1, $2 / 1024 } END { print "" }' /proc/meminfo
                echo "stalled: memory $(sed -n 's/^some //p' /proc/pressure/memory), cpu $(sed -n 's/^some //p' /proc/pressure/cpu)"
                ps -eo rss=,args= --sort=-rss | head -n 6 | awk '{ name = ""
                    for (i = 2; i <= NF; i++) if ($i ~ /\.dll$|VBCSCompiler|sqlservr/) { n = split($i, parts, "/"); name = parts[n]; break }
                    if (name == "") { n = split($2, parts, "/"); name = parts[n] }
                    printf "  %d MB %s\n", $1 / 1024, name }'
            fi
            # Stock macOS has no timeout; sqlcmd's own limits then bound the query.
            local limit=() code=0
            if command -v timeout > /dev/null; then limit=(timeout 20); fi
            "${limit[@]}" docker exec "$container" /opt/mssql-tools18/bin/sqlcmd -C -S localhost -U sa -P "$password" \
                -h -1 -W -l 15 -t 15 -Q "$sample_query" 2>&1 || code=$?
            if [[ $code -eq 124 ]]; then
                echo "sql: no answer within 20s"
            elif [[ $code -ne 0 ]]; then
                echo "sql: sampling failed (exit code $code)"
            fi
        }
        samples="$(mktemp)"
        sampler=""
        start_sampling() {
            (
                set +e
                # Ends with the script even when that was killed without running its EXIT trap.
                while kill -0 $$ 2>/dev/null; do
                    take_sample
                    sleep "${SAMPLE_INTERVAL_SECONDS:-15}"
                done
            ) > "$samples" 2>&1 &
            sampler=$!
        }
        stop_sampling() {
            [[ -z "$sampler" ]] || kill "$sampler" 2>/dev/null || true
            sampler=""
        }
        print_samples() {
            echo "Machine and SQL Server during the run (last 600 lines):" >&2
            tail -n 600 "$samples" >&2
            if [[ "${CI:-}" == "true" ]]; then
                echo "Processes the kernel killed for memory:" >&2
                local kernel_log
                if kernel_log="$(sudo -n dmesg 2>/dev/null)"; then
                    grep -iE 'out of memory|oom-kill' <<< "$kernel_log" >&2 || echo "  none found" >&2
                else
                    echo "  could not read the kernel log" >&2
                fi
            fi
        }
        trap 'stop_sampling; rm -f "$samples"; remove_container' EXIT

        # Git Bash rewrites an argument that looks like a POSIX path into a Windows one, which would send docker
        # exec a sqlcmd path that does not exist in the container.
        export MSYS_NO_PATHCONV=1

        # The engine has crashed during start-up in CI, dumping core before accepting a login. Nothing has been
        # written to it then, so a fresh container is started in its place.
        ready=false
        outcome=""
        for attempt in 1 2 3; do
            echo "Starting SQL Server ($container, attempt $attempt)"
            docker run --detach --name "$container" \
                --env ACCEPT_EULA=Y \
                --env MSSQL_SA_PASSWORD="$password" \
                --env MSSQL_MEMORY_LIMIT_MB="${SQLSERVER_MEMORY_LIMIT_MB:-6144}" \
                --publish 127.0.0.1::1433 \
                "$image" > /dev/null

            # Waits on a real sa login, not the port or the "ready for client connections" line: the engine
            # prints that while it is still upgrading, and a login then fails with "An error occurred while
            # evaluating the password".
            deadline=$((SECONDS + startup_timeout))
            outcome="timed out"
            while (( SECONDS < deadline )); do
                # Only a definite "false" is a crash; a failed inspect is retried on the next pass rather than
                # taken for one.
                if [[ "$(docker inspect --format '{{.State.Running}}' "$container" 2>/dev/null || true)" == "false" ]]; then
                    outcome="stopped"
                    break
                fi
                if docker exec "$container" /opt/mssql-tools18/bin/sqlcmd -C -S localhost -U sa -P "$password" \
                    -Q "SET NOCOUNT ON; SELECT 1;" > /dev/null 2>&1; then
                    ready=true
                    break
                fi
                sleep 2
            done

            [[ "$ready" == "true" ]] && break
            print_log
            remove_container
            # A slow engine is not a crashed one; only a container that stopped is worth starting again.
            [[ "$outcome" == "stopped" ]] || break
        done

        if [[ "$ready" != "true" ]]; then
            if [[ "$outcome" == "stopped" ]]; then
                echo "SQL Server stopped during start-up on all three attempts; its log is above." >&2
            else
                echo "SQL Server did not accept an sa login within ${startup_timeout}s; its log is above." >&2
            fi
            exit 1
        fi

        # `docker port` prints one line per address family; the loopback publish gives exactly one.
        port="$(docker port "$container" 1433/tcp | head -n 1 | sed 's/.*://')"
        if [[ ! "$port" =~ ^[0-9]+$ ]]; then
            echo "Could not read the port Docker published for SQL Server (got '$port')." >&2
            exit 1
        fi
        export WAYD_TEST_SQLSERVER="Server=127.0.0.1,$port;User Id=sa;Password=$password;TrustServerCertificate=True;Encrypt=True"
        start_sampling
        echo "SQL Server ready on 127.0.0.1:$port after ${SECONDS}s of the run"
    else
        echo "Using the SQL Server in WAYD_TEST_SQLSERVER"
    fi

    # With no engines booting beside each other, the cap is about the test processes themselves sharing the
    # runner's cores and the one engine.
    parallel_args=(--max-parallel-test-modules "${INTEGRATION_TEST_PARALLELISM:-4}")
    echo "Running at most ${INTEGRATION_TEST_PARALLELISM:-4} integration project(s) at a time"
fi

coverage_args=()
if [[ "$collect_coverage" == "true" ]]; then
    # Every module writes TestResults/coverage.cobertura.<timestamp>.xml at the repo root; each CI job
    # uploads its own files and coverage-report merges them all, so the published number spans unit AND
    # integration runs.
    #
    # The unit half clears the previous run's files first -- the names are unique per module AND per run,
    # so on a developer's machine they accumulate, and a merge over the directory would then count a stale
    # copy of a module beside its current one. Only here: the integration half must add to what the unit
    # half just wrote. CI starts from an empty checkout, so this is a no-op there.
    if [[ "$mode" == "unit" ]]; then
        rm -f TestResults/coverage.cobertura.*.xml
    fi
    coverage_args=(--coverlet)
    echo "Collecting coverage (testconfig.json)"
fi

# The build servers outlive the build, and the C# compiler's holds several GB, which the suites and SQL Server need on a hosted
# runner. Only in CI: on a developer's machine the same servers are working for other checkouts and the IDE.
build_args=()
if [[ "$mode" == "integration" && "${CI:-}" == "true" ]]; then
    dotnet build "$filter" -c Release
    dotnet build-server shutdown || echo "Could not stop the build servers; continuing." >&2
    build_args=(--no-build)
fi

# --hangdump aborts with a dump, and lists the tests still running, instead of burning the job's full
# time budget, which is how a container that never becomes ready would otherwise present. The timeout leaves room for
# TestMigrations to report a stalled engine itself (see its CommandTimeout).
#
# TEST_RUN_TIMEOUT (a duration for timeout(1), such as 18m) ends a stall that outlasts even the hang dump, so the
# diagnostics below are still printed; a job that reaches its own time limit is stopped without them.
limit_args=()
if [[ -n "${TEST_RUN_TIMEOUT:-}" ]]; then
    limit_args=(timeout --kill-after=30s "$TEST_RUN_TIMEOUT")
fi
status=0
"${limit_args[@]}" dotnet test --solution "$filter" \
    -c Release \
    "${build_args[@]}" \
    --results-directory TestResults \
    --hangdump --hangdump-timeout 10m \
    "${parallel_args[@]}" \
    "${coverage_args[@]}" || status=$?

if [[ ${#limit_args[@]} -gt 0 && ( $status -eq 124 || $status -eq 137 ) ]]; then
    echo "The test run was stopped after $TEST_RUN_TIMEOUT." >&2
fi

# A failure that came from the engine shows up in its log, not the tests' output.
if [[ $status -ne 0 && -n "${container:-}" ]]; then
    stop_sampling
    print_samples
    print_log
fi
exit $status
