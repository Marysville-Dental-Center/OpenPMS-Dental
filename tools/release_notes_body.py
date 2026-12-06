#!/usr/bin/env python3
# Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
"""Writes the body of a GitHub release from its release notes (docs/release-notes/v<version>.md).

The notes link other documents relatively (../how-to/..., v0.2.1.md, ../../db/README.md), which works in the repository but not on the
release page, where a relative link resolves against /releases/tag/. This script rewrites every relative Markdown link to the file at the
release's tag on GitHub (https://github.com/<repository>/blob/<tag>/...), keeping its #fragment; web addresses, mailto: and #fragment-only
links stay as they are. Code spans and fenced code are left alone.

    python -I tools/release_notes_body.py v0.3 > body.md
    gh release create v0.3 --title "Open PMS - Dental 0.3" --notes-file body.md ...
    gh release edit v0.3 --notes-file body.md        (an existing release)

The notes are read from the tag (git show <tag>:docs/release-notes/<tag>.md), so every link names a file as it was in that release;
--notes FILE reads another file instead; the repository is the origin remote's on GitHub unless --repository OWNER/NAME names one.
"""
import argparse
import posixpath
import re
import subprocess
import sys
from pathlib import Path

NOTES_FOLDER = "docs/release-notes"
LINK = re.compile(r"(!?\[[^\]]*\])\(([^)\s]+)\)")
CODE = re.compile(r"(`+)(?:(?!\1).)+\1")


def origin_repository():
	"""OWNER/NAME of the origin remote on GitHub, or None."""
	try:
		url = subprocess.run(["git", "remote", "get-url", "origin"], capture_output=True, check=True, text=True).stdout.strip()
	except (OSError, subprocess.CalledProcessError):
		return None
	match = re.match(r"^(?:https://github\.com/|git@github\.com:)([^/]+/[^/]+?)(?:\.git)?/?$", url)
	return match.group(1) if match else None


def rewrite_link(target: str, base: str, tag: str, repository: str) -> str:
	if re.match(r"^[a-zA-Z][a-zA-Z0-9+.-]*:", target) or target.startswith("#") or target.startswith("/"):
		return target
	path, hash_, fragment = target.partition("#")
	resolved = posixpath.normpath(posixpath.join(base, path))
	if resolved.startswith(".."):
		raise ValueError("link leaves the repository: " + target)
	return "https://github.com/" + repository + "/blob/" + tag + "/" + resolved + (hash_ + fragment)


def rewrite_line(line: str, base: str, tag: str, repository: str) -> str:
	# Split off code spans so that links shown as code are not touched.
	parts = []
	last = 0
	for match in CODE.finditer(line):
		parts.append((False, line[last:match.start()]))
		parts.append((True, match.group(0)))
		last = match.end()
	parts.append((False, line[last:]))
	out = []
	for is_code, text in parts:
		if not is_code:
			text = LINK.sub(lambda m: m.group(1) + "(" + rewrite_link(m.group(2), base, tag, repository) + ")", text)
		out.append(text)
	return "".join(out)


def make_body(text: str, base: str, tag: str, repository: str) -> str:
	lines = text.replace("\r\n", "\n").split("\n")
	out = []
	in_fence = False
	for line in lines:
		if line.lstrip().startswith("```"):
			in_fence = not in_fence
			out.append(line)
			continue
		out.append(line if in_fence else rewrite_line(line, base, tag, repository))
	return "\n".join(out)


def main() -> int:
	parser = argparse.ArgumentParser(description=__doc__.splitlines()[0])
	parser.add_argument("tag", help="the release's tag, for example v0.3")
	parser.add_argument("--notes", help="the release notes (default docs/release-notes/<tag>.md)")
	parser.add_argument("--repository", help="OWNER/NAME on GitHub (default: the origin remote's)")
	args = parser.parse_args()
	if not re.fullmatch(r"v\d+(\.\d+){1,2}", args.tag):
		print("not a release tag: " + args.tag, file=sys.stderr)
		return 2
	repository = args.repository or origin_repository()
	if not repository:
		print("no GitHub origin remote: name the repository with --repository OWNER/NAME", file=sys.stderr)
		return 2
	if args.notes:
		text = Path(args.notes).read_text(encoding="utf-8-sig")
	else:
		# The notes as they are at the tag, so that every link names a file of that tag (documents moved between releases).
		shown = subprocess.run(["git", "show", args.tag + ":" + NOTES_FOLDER + "/" + args.tag + ".md"], capture_output=True)
		if shown.returncode != 0:
			print("no release notes at the tag: " + shown.stderr.decode("utf-8", "replace").strip(), file=sys.stderr)
			return 1
		text = shown.stdout.decode("utf-8-sig")
	base = NOTES_FOLDER
	try:
		body = make_body(text, base, args.tag, repository)
	except ValueError as error:
		print(str(error), file=sys.stderr)
		return 1
	sys.stdout.reconfigure(encoding="utf-8", newline="\n")
	sys.stdout.write(body)
	return 0


if __name__ == "__main__":
	sys.exit(main())
