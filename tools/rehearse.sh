#!/usr/bin/env bash
# Rehearses the demo on the exported build and, with --movie, records it as the fallback video.
#
# Usage: tools/rehearse.sh OUT_DIR [--movie] [--talk]
#
# It runs build/windows/Dimenship.console.exe, so what is timed is the build the meeting runs and
# not the editor (run tools/export-demo.sh first). The build's `--rehearse` switch plays the demo
# through with an autopilot and writes OUT_DIR/report.md: each beat's time against its target, and
# anything that would embarrass the presenter. The script prints the report's path and exits with
# the build's code: 0 clean, 1 the run finished with findings, 2 it could not finish.
#
# --movie also records the run through Godot's movie writer to OUT_DIR/dimenship-demo.avi at 30
# fps, the video to fall back on if the laptop will not play the demo live. A movie run takes its
# own wall time, which can be longer than the demo itself, because every frame is 1/30 s of game
# time however long it took to draw. The report's times are frame time, so they match a live run.
#
# --talk plays it at the pace it is presented at and writes the presenter's words, each as it is
# said, to OUT_DIR/subtitles.srt; tools/subtitle-video.py burns them into the recording.
#
# The window is 1920x1080 and the autopilot honours that itself: the game's settings applier
# overwrites the window size at startup, so `--resolution` alone would not hold. Everything after
# the bare `--` is the game's, not the engine's. Use the console exe: the GUI Dimenship.exe returns
# at once in PowerShell or cmd with no output and no exit code. Output goes under build/, which is
# gitignored, and is never committed.
set -euo pipefail

movie=0
talk=0
out=""
for arg in "$@"; do
    case "$arg" in
        --movie) movie=1 ;;
        --talk) talk=1 ;;
        -*) echo "usage: tools/rehearse.sh OUT_DIR [--movie] [--talk]" >&2; exit 2 ;;
        *)
            if [[ -n "$out" ]]; then
                echo "usage: tools/rehearse.sh OUT_DIR [--movie] [--talk]" >&2
                exit 2
            fi
            out="$arg"
            ;;
    esac
done
if [[ -z "$out" ]]; then
    echo "usage: tools/rehearse.sh OUT_DIR [--movie] [--talk]" >&2
    exit 2
fi

root="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
exe="$root/build/windows/Dimenship.console.exe"
if [[ ! -x "$exe" ]]; then
    echo "run tools/export-demo.sh first" >&2
    exit 2
fi

# OUT_DIR is relative to where the script is called from; the build is handed an absolute Windows
# path because it is a Windows process and does not resolve a Git Bash one.
mkdir -p "$out"
out="$(cd "$out" && pwd -W)"

args=(--resolution 1920x1080)
if [[ $movie -eq 1 ]]; then
    args+=(--write-movie "$out/dimenship-demo.avi" --fixed-fps 30)
fi

game=(--rehearse --rehearse-out "$out")
if [[ $talk -eq 1 ]]; then
    game+=(--rehearse-pace talk)
fi

cd "$root"
status=0
"$exe" "${args[@]}" -- "${game[@]}" || status=$?

echo "report: $out/report.md"
if [[ $movie -eq 1 ]]; then
    echo "video:  $out/dimenship-demo.avi"
fi
if [[ $talk -eq 1 ]]; then
    echo "words:  $out/subtitles.srt"
fi
exit "$status"
