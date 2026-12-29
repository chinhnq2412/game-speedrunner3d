"""Writes or checks Handoff/manifest.sha256: every file of the game and its frozen design that Git would add.

    python3 -I -B /Volumes/PRO-G40/AI-Game/AI-Game-Projects/game-speedrunner3d/DevTools/handoff_manifest.py           write the list
    python3 -I -B /Volumes/PRO-G40/AI-Game/AI-Game-Projects/game-speedrunner3d/DevTools/handoff_manifest.py --check   compare the files with the list

The game has its own Git repository; its files are listed as projects/SpeedRunner3D/..., the name that the Factory uses.
The list leaves out itself and WA_HANDOFF.md. Generated folders are left out by .gitignore.
"""

import hashlib
import subprocess
import sys
from pathlib import Path

PROJECT = Path(__file__).resolve().parents[1]
FACTORY = PROJECT.parents[1] / "AI-Game-Factory"
MANIFEST = PROJECT / "Handoff" / "manifest.sha256"
NAME = "projects/SpeedRunner3D/"
DESIGN = "docs/designs/speed-runner"
LEFT_OUT = (f"{NAME}Handoff/manifest.sha256", f"{NAME}WA_HANDOFF.md")


def names() -> list[str]:
    """Return the tracked and the new files, without ignored ones, under the names that the Factory uses."""
    found = []
    for repository, folder, prefix in ((PROJECT, ".", NAME), (FACTORY, DESIGN, "")):
        listed = subprocess.run(["git", "--no-optional-locks", "-C", str(repository), "ls-files", "-z", "--cached", "--others", "--exclude-standard",
                                 "--", folder], capture_output=True, check=True).stdout.decode("utf-8")
        found += [prefix + name for name in listed.split("\0") if name]
    return sorted({name for name in found if name not in LEFT_OUT and place(name).is_file()})


def place(name: str) -> Path:
    return PROJECT / name.removeprefix(NAME) if name.startswith(NAME) else FACTORY / name


def digest(name: str) -> str:
    return hashlib.sha256(place(name).read_bytes()).hexdigest()


def main() -> int:
    now = {name: digest(name) for name in names()}
    if "--check" not in sys.argv[1:]:
        MANIFEST.write_text("".join(f"{value}  {name}\n" for name, value in now.items()), encoding="utf-8")
        print(f"written: {len(now)} files")
        return 0
    lines = MANIFEST.read_text(encoding="utf-8").splitlines()
    old = {line[66:]: line[:64] for line in lines if line}
    groups = {"changed": [name for name in old if name in now and now[name] != old[name]],
              "missing": [name for name in old if name not in now], "new": [name for name in now if name not in old]}
    for title, items in groups.items():
        for name in items[:20]:
            print(f"{title}: {name}")
    print(f"listed {len(old)}, " + ", ".join(f"{title} {len(items)}" for title, items in groups.items()))
    return 1 if any(groups.values()) else 0


if __name__ == "__main__":
    sys.exit(main())
