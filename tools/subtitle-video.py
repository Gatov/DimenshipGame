"""Burns the presenter's words into a rehearsal's video.

Usage: python tools/subtitle-video.py RUN_DIR

RUN_DIR is what `tools/rehearse.sh RUN_DIR --movie --talk` wrote. It reads dimenship-demo.avi and
subtitles.srt there and writes dimenship-demo-subtitled.mp4 beside them, with the words on a strip
under the picture: on it they would cover the trip, the replay and the report they are about. The .srt can be edited and
burned in again: the recording is not made anew for a change of words.

It needs `pip install imageio_ffmpeg`, which brings its own ffmpeg. Exit 2 names what is missing.
"""
import pathlib
import subprocess
import sys

VIDEO, WORDS, OUT = "dimenship-demo.avi", "subtitles.srt", "dimenship-demo-subtitled.mp4"

# The strip's height as a share of the picture's: 120 rows under 1080, which makes the video 16:10.
STRIP = "pad=iw:ih+trunc(ih/18)*2"

# The type is sized against libass's own 288-row page, so it is the same share of the picture at any resolution.
STYLE = "FontName=Segoe UI,FontSize=11,PrimaryColour=&H00FFFFFF,BorderStyle=1,Outline=0,Shadow=0,MarginV=3,Alignment=2"


def main() -> int:
    if len(sys.argv) != 2:
        print("usage: python tools/subtitle-video.py RUN_DIR", file=sys.stderr)
        return 2

    run = pathlib.Path(sys.argv[1])
    for name in (VIDEO, WORDS):
        if not (run / name).is_file():
            print(f"{run / name} is missing: tools/rehearse.sh {run} --movie --talk makes it", file=sys.stderr)
            return 2

    try:
        import imageio_ffmpeg
    except ImportError:
        print("imageio_ffmpeg is missing: pip install imageio_ffmpeg", file=sys.stderr)
        return 2

    # Run inside the folder with bare names: the subtitles filter reads the colon of a drive letter as the end of its file's name.
    return subprocess.run(
        [
            imageio_ffmpeg.get_ffmpeg_exe(), "-hide_banner", "-loglevel", "warning", "-stats", "-y",
            "-i", VIDEO, "-vf", f"{STRIP},subtitles={WORDS}:force_style='{STYLE}'",
            "-c:v", "libx264", "-crf", "20", "-preset", "medium", "-pix_fmt", "yuv420p",
            "-c:a", "aac", "-b:a", "160k", "-movflags", "+faststart", OUT,
        ],
        cwd=run,
    ).returncode


if __name__ == "__main__":
    sys.exit(main())
