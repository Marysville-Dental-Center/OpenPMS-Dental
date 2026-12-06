#!/usr/bin/env python3
# Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
"""Tests of tools/release_notes_body.py (no network, no database).

  python3 -I tools/test_release_notes_body.py
"""

import sys
import unittest
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))
import release_notes_body as body  # noqa: E402

REPO = "Example/Repo"
BASE = "docs/release-notes"


def make(text: str) -> str:
	return body.make_body(text, BASE, "v1.2", REPO)


class ReleaseNotesBodyTests(unittest.TestCase):
	def test_relative_links_point_at_the_tag(self):
		self.assertEqual(make("[how-to](../how-to/a.md#step-2)"),
			"[how-to](https://github.com/Example/Repo/blob/v1.2/docs/how-to/a.md#step-2)")
		self.assertEqual(make("[notes](v1.1.md)"), "[notes](https://github.com/Example/Repo/blob/v1.2/docs/release-notes/v1.1.md)")
		self.assertEqual(make("[db](../../db/README.md)"), "[db](https://github.com/Example/Repo/blob/v1.2/db/README.md)")
		self.assertEqual(make("![shot](../screenshots/x.png)"), "![shot](https://github.com/Example/Repo/blob/v1.2/docs/screenshots/x.png)")

	def test_other_links_stay(self):
		for text in ("[web](https://example.com/a)", "[mail](mailto:a@example.com)", "[here](#before-you-install)"):
			self.assertEqual(make(text), text)

	def test_code_is_left_alone(self):
		self.assertEqual(make("`[x](../a.md)` and [y](../b.md)"), "`[x](../a.md)` and [y](https://github.com/Example/Repo/blob/v1.2/docs/b.md)")
		self.assertEqual(make("```\n[x](../a.md)\n```"), "```\n[x](../a.md)\n```")

	def test_a_link_out_of_the_repository_is_refused(self):
		with self.assertRaises(ValueError):
			make("[x](../../../outside.md)")

	def test_line_endings_become_lf(self):
		self.assertEqual(make("a\r\n[b](c.md)\r\n"), "a\n[b](https://github.com/Example/Repo/blob/v1.2/docs/release-notes/c.md)\n")


if __name__ == "__main__":
	unittest.main()
