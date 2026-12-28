#!/usr/bin/env bash
# Runs every replay script under every policy that decides something on it, and the trips report, twice:
# once with the harness built from a base ref and once with the harness built from the working tree.
# Then it diffs each pair of reports.
#
# The scripts of unfinished/ are the ones that launch: their policies fly miners all game. The trips report
# (TripReport.cs) flies every shipped field site by itself, fights included, and writes down how. Without the
# two, a change to how a bot flies, cuts or fights would come out identical.
#
# This is the check a refactor is held to: the same content and scripts, two builds of the code,
# and identical reports, final-state hash included. Nothing is pinned. The base is whatever you
# name, so the logic stays free to change in commits that say they change it, and a refactor is
# compared only with the commit it starts from.
#
# By default both builds read the working tree's content and scripts. Changing those is a change
# to the inputs, not to the code, so a refactor should leave them alone.
#
# --base-content makes the base build read the base's own content and its own copy of each script
# instead. It exists for a commit that adds a required content or script field: the loader refuses
# a field it does not know, so without it every base run fails and the check says nothing. The cost
# is that a difference may then come from the content as well as the code, and the report cannot
# say which, so it is for "did adding this field change behaviour", never for a refactor. A script
# the base does not have is listed as new and compared with nothing. It is a switch and never a
# fallback taken on a failed run, because a load failure that quietly changes the comparison is how
# a real failure hides. A base from before the trips report has none to compare, and is told the same way.
#
# --ignore-hash drops the "Final state SHA-256" line from both reports before they are compared. It
# exists for a commit that changes the save format: a new save version moves the hash of every
# final state while every metric stays put, and the metrics are what the check is for (unfinished
# vessel spec, "How we know it works"). Every other line is still compared, so a run that differs in
# any number still differs. Without the switch the hash is compared as always.
#
# usage: tools/replay-diff.sh [--base-content] [--ignore-hash] [base-ref]     (default: master)
# exit:  0 every report identical, 1 a report differs or a replay failed, 2 the base or a build failed

set -euo pipefail

base_content=0
ignore_hash=0
base_ref=""
for arg in "$@"; do
    case "$arg" in
        --base-content) base_content=1 ;;
        --ignore-hash) ignore_hash=1 ;;
        -*) echo "unknown option '$arg'" >&2; exit 2 ;;
        *)
            if [ -n "$base_ref" ]; then
                echo "only one base ref may be given" >&2
                exit 2
            fi
            base_ref="$arg"
            ;;
    esac
done
base_ref="${base_ref:-master}"
repo="$(git rev-parse --show-toplevel)"
work="$(mktemp -d)"
trap 'git -C "$repo" worktree remove --force "$work/base" >/dev/null 2>&1 || true; rm -rf "$work"' EXIT

if ! git -C "$repo" worktree add --detach "$work/base" "$base_ref" >/dev/null 2>&1; then
    echo "cannot check out '$base_ref' as the base" >&2
    exit 2
fi

build() {
    if ! dotnet build "$1/tools/Dimenship.Replay" -c Release -o "$2" -nologo -v quiet >"$2.log" 2>&1; then
        echo "build failed for $3; see below" >&2
        tail -20 "$2.log" >&2
        exit 2
    fi
}

# Both are waited for before either's failure ends the check, which deletes the folder they write to.
build "$work/base" "$work/bin-base" "$base_ref" &
base_build=$!
build "$repo" "$work/bin-head" "the working tree" &
head_build=$!
built=1
wait "$base_build" || built=0
wait "$head_build" || built=0
[ "$built" -eq 1 ] || exit 2

content="$repo/dimenship/content"
base_content_dir="$content"
if [ "$base_content" -eq 1 ]; then
    base_content_dir="$work/base/dimenship/content"
fi
# Six replays at a time. Each keeps one core busy and holds up to 300 MB, and a machine that is also running an editor and the
# game has no room for one a core.
at_once=6
same=0
differ=0
failed=0
new=0

# start <report> <harness> <argument>...: the report, and its exit status beside it, once there is a place.
start() {
    local report="$1"
    shift
    while [ "$(jobs -rp | wc -l)" -ge "$at_once" ]; do
        wait -n || true
    done
    {
        status=0
        dotnet "$@" >"$report" 2>&1 || status=$?
        echo "$status" >"$report.status"
    } &
}

# Each pair of reports by the name of its files, in the order they are told whatever order they end in.
pairs=()

replay() {
    local script="$1" policy="$2" name base_script
    name="$(basename "$script" .json)"
    base_script="$script"
    if [ "$base_content" -eq 1 ]; then
        base_script="$work/base/${script#"$repo"/}"
        if [ ! -f "$base_script" ]; then
            new=$((new + 1))
            echo "NEW      $name ($policy): not on $base_ref, compared with nothing"
            return
        fi
    fi
    pairs+=("$name ($policy)")
    start "$work/$name ($policy).base" "$work/bin-base/Dimenship.Replay.dll" "$base_content_dir" "$base_script" "$policy"
    start "$work/$name ($policy).head" "$work/bin-head/Dimenship.Replay.dll" "$content" "$script" "$policy"
}

# The improved controller went with priority levels and the old plans (room programs plan, Task 9),
# so a base older than that compares only these two. The unfinished vessel's own two decide nothing on a
# script without a build order, and only the unfinished/ scripts have one. Those take ten times as long as the
# others, so they start first and the short ones fill in beside them.
for script in "$repo"/tools/Dimenship.Replay/scripts/unfinished/*.json; do
    replay "$script" attentive
    replay "$script" relaxed
done
for script in "$repo"/tools/Dimenship.Replay/scripts/*.json; do
    replay "$script" queue-order
    replay "$script" replenishment
done

if [ -f "$work/base/tools/Dimenship.Replay/TripReport.cs" ]; then
    pairs+=("trips")
    start "$work/trips.base" "$work/bin-base/Dimenship.Replay.dll" trips "$base_content_dir"
    start "$work/trips.head" "$work/bin-head/Dimenship.Replay.dll" trips "$content"
else
    new=$((new + 1))
    echo "NEW      trips: not on $base_ref, compared with nothing"
fi
wait

for pair in "${pairs[@]}"; do
    base_status="$(cat "$work/$pair.base.status")"
    head_status="$(cat "$work/$pair.head.status")"

    # Two runs that fail the same way would compare equal and prove nothing.
    if [ "$base_status" -ne 0 ] || [ "$head_status" -ne 0 ]; then
        failed=$((failed + 1))
        echo "FAILED   $pair: exit $base_status on $base_ref, $head_status on the working tree"
        if [ "$base_status" -ne 0 ]; then
            tail -5 "$work/$pair.base"
        fi
        if [ "$head_status" -ne 0 ]; then
            tail -5 "$work/$pair.head"
        fi
        continue
    fi

    if [ "$ignore_hash" -eq 1 ]; then
        for side in base head; do
            grep -v '^Final state SHA-256: ' "$work/$pair.$side" >"$work/$pair.$side.nohash" || true
            mv "$work/$pair.$side.nohash" "$work/$pair.$side"
        done
    fi

    if cmp -s "$work/$pair.base" "$work/$pair.head"; then
        same=$((same + 1))
    else
        differ=$((differ + 1))
        echo "DIFFERS  $pair"
        diff -u --label "$base_ref" --label "working tree" "$work/$pair.base" "$work/$pair.head" | head -40 || true
    fi
done

inputs="the working tree's content"
if [ "$base_content" -eq 1 ]; then
    inputs="each build's own content"
fi
if [ "$ignore_hash" -eq 1 ]; then
    inputs="$inputs, final-state hashes ignored"
fi
echo "replay-diff against $base_ref, on $inputs: $same identical, $differ differ, $failed failed to run, $new new"
[ "$differ" -eq 0 ] && [ "$failed" -eq 0 ]
