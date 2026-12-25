#!/usr/bin/env python3
# Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
"""Writes OpenPmsDentalBusiness/Misc/TextLengths/column-widths.txt from db/init/new-database.sql (docs/specs/text-lengths.md, section 2):
the text columns of every table with what each holds, a line per width:

  <table>
  <TAB><width><unit> <column> <column> ...      unit c: characters (varchar, char); b: bytes in UTF-8 (tinytext, text, mediumtext, longtext)

  python3 tools/column_widths.py           # write it
  python3 tools/column_widths.py --check   # exit code 1 when it is not what the SQL file gives

Run it after db/init/new-database.sql was regenerated for a new migration step. tests/FormatParityTests (ColumnWidthsTests) checks it too.
"""

import re
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
SQL = ROOT / "db" / "init" / "new-database.sql"
OUT = ROOT / "OpenPmsDentalBusiness" / "Misc" / "TextLengths" / "column-widths.txt"
BYTES = {"tinytext": 255, "text": 65535, "mediumtext": 16777215, "longtext": 4294967295}


def make(sql):
    lines = []
    for table in re.finditer(r"^CREATE TABLE `(\w+)` \(\n(.*?)\n\)", sql, re.S | re.M):
        widths = {}
        for column in re.finditer(r"^  `(\w+)` (\w+)(?:\((\d+)\))?", table[2], re.M):
            name, kind, length = column[1], column[2].lower(), column[3]
            if kind in ("varchar", "char"):
                widths.setdefault((int(length), "c"), []).append(name)
            elif kind in BYTES:
                widths.setdefault((BYTES[kind], "b"), []).append(name)
        if widths:
            lines.append(table[1])
            lines += ["\t%d%s %s" % (width, unit, " ".join(names)) for (width, unit), names in sorted(widths.items())]
    return "\n".join(lines) + "\n"


def main():
    text = make(SQL.read_text(encoding="utf-8"))
    if "--check" in sys.argv[1:]:
        have = OUT.read_text(encoding="utf-8").replace("\r\n", "\n") if OUT.exists() else ""
        if have != text:
            sys.exit("column-widths.txt is not what db/init/new-database.sql gives: run python3 tools/column_widths.py")
        print("column-widths.txt is current")
        return
    OUT.parent.mkdir(parents=True, exist_ok=True)
    OUT.write_text(text, encoding="utf-8", newline="\n")
    print("written: %d tables" % sum(1 for line in text.splitlines() if not line.startswith("\t")))


if __name__ == "__main__":
    main()
