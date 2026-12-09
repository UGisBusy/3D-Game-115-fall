"""Count lines of C# code contributed by each team member.

Uses `git blame` on every tracked .cs file under Assets/Scripts, so the count
reflects who wrote each line that exists in the current code (not lines that
were added and later deleted). Blank lines are ignored.

Usage (from anywhere inside the repo):
    python Tool/count_line.py
    python Tool/count_line.py --rev main   # count at another branch/commit
"""

import argparse
import os
import subprocess
import sys
from collections import defaultdict

# Only scripts inside this directory (relative to repo root) are counted.
SCRIPT_DIR = "Assets/Scripts/"

# Git identities that belong to the same person -> display name.
# Matched case-insensitively against author email first, then author name.
ALIASES = {
    "justintjitra@gmail.com": "Justin",
    "153004171+jtntjtra04@users.noreply.github.com": "Justin",
    "kuropika04": "Justin",
    "ug00257793@gmail.com": "UG",
    "91419313+ugisbusy@users.noreply.github.com": "UG",
}


def git(*args):
    result = subprocess.run(
        ["git", *args],
        capture_output=True,
        text=True,
        encoding="utf-8",
        errors="replace",
    )
    if result.returncode != 0:
        sys.exit(f"git {' '.join(args)} failed:\n{result.stderr}")
    return result.stdout


def resolve_member(name, email):
    email = email.strip("<>").lower()
    return ALIASES.get(email) or ALIASES.get(name.lower()) or name


def blame_file(path, rev):
    """Return {member: line_count} for one file."""
    counts = defaultdict(int)
    out = git("blame", "--line-porcelain", "-w", rev, "--", path)
    name = email = ""
    for line in out.splitlines():
        if line.startswith("author "):
            name = line[len("author ") :]
        elif line.startswith("author-mail "):
            email = line[len("author-mail ") :]
        elif line.startswith("\t"):
            # The actual source line; skip blank lines.
            if line[1:].strip():
                counts[resolve_member(name, email)] += 1
    return counts


def display_name(path):
    """Assets/Scripts/Camera/OrbitCamera.cs -> Camera/OrbitCamera"""
    return path[len(SCRIPT_DIR) : -len(".cs")]


def main():
    parser = argparse.ArgumentParser(description=__doc__.splitlines()[0])
    parser.add_argument("--rev", default="HEAD", help="commit/branch to count (default HEAD)")
    args = parser.parse_args()

    os.chdir(git("rev-parse", "--show-toplevel").strip())

    files = [
        f
        for f in git("ls-tree", "-r", "--name-only", args.rev, "--", SCRIPT_DIR).splitlines()
        if f.endswith(".cs")
    ]

    # member -> {file: lines}
    by_member = defaultdict(dict)
    for f in files:
        for member, n in blame_file(f, args.rev).items():
            by_member[member][f] = n

    totals = {m: sum(fs.values()) for m, fs in by_member.items()}
    grand = sum(totals.values())

    print(f"Counted {len(files)} .cs files in {SCRIPT_DIR} at {args.rev} (non-blank lines)\n")

    # Width of the name column, shared by member headers and file rows.
    width = max(
        [len(m) for m in totals]
        + [len("  - " + display_name(f)) for fs in by_member.values() for f in fs]
        + [len("Total")]
    )

    def row(label, lines, share=None):
        pct = f"{share:6.1f}%" if share is not None else ""
        return f"{label:<{width}}  {lines:>6}  {pct}".rstrip()

    for member, total in sorted(totals.items(), key=lambda x: -x[1]):
        print(row(member, total, total / grand * 100 if grand else 0))
        for f, n in sorted(by_member[member].items(), key=lambda x: x[0].lower()):
            # print(row(f"  - {display_name(f)}", n, n / total * 100)) # show % of file from that member
            print(row(f"  - {display_name(f)}", n))
        print()

    print(row("Total", grand))


if __name__ == "__main__":
    main()
