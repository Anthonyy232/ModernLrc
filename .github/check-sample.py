import subprocess
import sys
from pathlib import Path
from tempfile import TemporaryDirectory

(sample,) = Path("samples/ModernLrc.Samples.Console/bin/Release").glob("*/ModernLrc.Samples.Console.dll")


def run(command, path, *args, expected):
    result = subprocess.run(["dotnet", sample, command, path, *args], capture_output=True, text=True)
    if result.returncode != expected:
        sys.exit(f"{command} exited with {result.returncode}, expected {expected}. {result.stderr}")
    return result.stdout


with TemporaryDirectory() as directory:
    path = Path(directory) / "song.lrc"
    prefix = "[00:01.123]x\n" * 257
    last = "[00:02.00]<00:02.50>y\n"
    path.write_text(prefix + last, encoding="utf-8")
    summary = run("parse", path, expected=0)
    if "LRC0099" not in summary or "HasErrors:False" not in summary:
        sys.exit("A capped list of informational diagnostics must still validate.")
    if not run("shift", path, "1", expected=0).endswith("[00:02.001]<00:02.501>y\n"):
        sys.exit("Shifting must preserve line and word milliseconds.")

    path.write_text(prefix + "[00:72.00]invalid\n" + last, encoding="utf-8")
    summary = run("parse", path, expected=1)
    if "HasErrors:True" not in summary or "Lines: 258" not in " ".join(summary.split()):
        sys.exit("The summary must report the hidden error and count later valid lines.")
    if run("shift", path, "1", expected=1):
        sys.exit("Shifting invalid lyrics must leave stdout empty.")
