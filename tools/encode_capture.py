"""Encode a completed Unity capture and verify every decoded video frame.

Usage: python tools/encode_capture.py build/<work>/<capture> --output <video.mp4>
Requires imageio-ffmpeg; all subprocess arguments are passed without a shell.
"""
import argparse
import hashlib
import json
import pathlib
import re
import subprocess

import imageio_ffmpeg


def main():
    """Reject incomplete or repeated frames, then encode and decode the complete MP4."""
    parser = argparse.ArgumentParser()
    parser.add_argument("capture", type=pathlib.Path)
    parser.add_argument("--output", required=True, type=pathlib.Path)
    parser.add_argument("--credits", type=pathlib.Path)
    args = parser.parse_args()
    report = json.loads((args.capture / "capture.json").read_text(encoding="utf-8"))
    frames = sorted(args.capture.glob("*.png"))
    assert report["complete"] and report["cameraCallbacks"] >= report["frames"]
    assert [p.name for p in frames] == [f"{i:06d}.png" for i in range(report["frames"])]
    unique = len({hashlib.sha256(p.read_bytes()).digest() for p in frames})
    assert unique > len(frames) * 0.95, f"Unexpected frozen/duplicate frames: {unique}/{len(frames)}"
    ffmpeg = imageio_ffmpeg.get_ffmpeg_exe()
    command = [ffmpeg, "-hide_banner", "-n", "-framerate", str(report["encodedFps"]),
               "-i", str(args.capture / "%06d.png")]
    if args.credits:
        # The image sequence has no audio; only supplied visual assets receive attribution here.
        font = "C\\:/Windows/Fonts/msyh.ttc"
        text = str(args.credits.resolve()).replace("\\", "/").replace(":", "\\:")
        command += ["-vf", f"drawtext=fontfile='{font}':textfile='{text}':fontsize=17:fontcolor=white:box=1:boxcolor=black@0.55:boxborderw=7:x=18:y=h-th-14"]
    command += ["-c:v", "libx264", "-preset", "medium", "-crf", "18", "-pix_fmt", "yuv420p",
                "-movflags", "+faststart", str(args.output)]
    subprocess.run(command, check=True)
    decoded = subprocess.run([ffmpeg, "-hide_banner", "-v", "info", "-i", str(args.output),
                              "-map", "0:v:0", "-f", "null", "-"], capture_output=True, text=True, check=True)
    decoded_frames = int(re.findall(r"frame=\s*(\d+)", decoded.stderr)[-1])
    assert decoded_frames == len(frames), (decoded_frames, len(frames))
    summary = dict(report, uniqueFrames=unique, decodedFrames=decoded_frames,
                   durationSeconds=decoded_frames / report["encodedFps"], audio="none supplied",
                   video=str(args.output.resolve()), ffmpeg=imageio_ffmpeg.get_ffmpeg_version())
    args.output.with_suffix(".json").write_text(json.dumps(summary, indent=2), encoding="utf-8")
    print(json.dumps(summary, indent=2))


if __name__ == "__main__":
    main()
