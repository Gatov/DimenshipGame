#!/usr/bin/env bash
# Runs every replay script under every policy twice, once with the harness built from a base ref
# and once with the harness built from the working tree, and diffs the two reports.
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
# a real failure hides.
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

build "$work/base" "$work/bin-base" "$base_ref"
build "$repo" "$work/bin-head" "the working tree"

content="$repo/dimenship/content"
base_content_dir="$content"
if [ "$base_content" -eq 1 ]; then
    base_content_dir="$work/base/dimenship/content"
fi
# The improved controller went with priority levels and the old plans (room programs plan, Task 9),
# so a base older than that compares only these two. The unfinished vessel's attentive and relaxed
# are left out with the unfinished/ folder: they decide nothing on any script without a build order.
policies=(queue-order replenishment)
same=0
differ=0
failed=0
new=0

for script in "$repo"/tools/Dimenship.Replay/scripts/*.json; do
    name="$(basename "$script" .json)"
    base_script="$script"
    if [ "$base_content" -eq 1 ]; then
        base_script="$work/base/tools/Dimenship.Replay/scripts/$name.json"
        if [ ! -f "$base_script" ]; then
            new=$((new + 1))
            echo "NEW      $name: not on $base_ref, compared with nothing"
            continue
        fi
    fi
    for policy in "${policies[@]}"; do
        base_status=0
        head_status=0
        dotnet "$work/bin-base/Dimenship.Replay.dll" "$base_content_dir" "$base_script" "$policy" >"$work/$name.$policy.base" 2>&1 || base_status=$?
        dotnet "$work/bin-head/Dimenship.Replay.dll" "$content" "$script" "$policy" >"$work/$name.$policy.head" 2>&1 || head_status=$?

        # Two runs that fail the same way would compare equal and prove nothing.
        if [ "$base_status" -ne 0 ] || [ "$head_status" -ne 0 ]; then
            failed=$((failed + 1))
            echo "FAILED   $name ($policy): exit $base_status on $base_ref, $head_status on the working tree"
            if [ "$base_status" -ne 0 ]; then
                tail -5 "$work/$name.$policy.base"
            fi
            if [ "$head_status" -ne 0 ]; then
                tail -5 "$work/$name.$policy.head"
            fi
            continue
        fi

        if [ "$ignore_hash" -eq 1 ]; then
            for side in base head; do
                grep -v '^Final state SHA-256: ' "$work/$name.$policy.$side" >"$work/$name.$policy.$side.nohash" || true
                mv "$work/$name.$policy.$side.nohash" "$work/$name.$policy.$side"
            done
        fi

        if cmp -s "$work/$name.$policy.base" "$work/$name.$policy.head"; then
            same=$((same + 1))
        else
            differ=$((differ + 1))
            echo "DIFFERS  $name ($policy)"
            diff -u --label "$base_ref" --label "working tree" \
                "$work/$name.$policy.base" "$work/$name.$policy.head" | head -40 || true
        fi
    done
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
