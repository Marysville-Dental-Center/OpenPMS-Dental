#!/usr/bin/env python3
# Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
"""Applies the fork's SQL migration steps (db/migrations/<level>_<name>.sql) to a database with the MariaDB client, on any system.

The program's ForkMigrationRunner applies the same steps on Windows (docs/specs/cross-platform-database.md). Both record a step the
same way, in the preference table: ForkMigrationInProgress holds the step's level while it runs, then ForkMigrationsApplied gains the
level (all levels, ascending, comma separated) and ForkSchemaLevel becomes the highest. A step left in progress stops every later run,
as the program's runner does: the database may be partly changed.

A step file holds plain statements, each ending with ";" at the end of a line; no DELIMITER, no procedures, no client commands. Each
statement is safe to run again where it can be (MyISAM rolls nothing back). It is split as the program's runner splits it: a statement
ends at a line whose trimmed end is ";", whole-line comments (-- and #) are dropped, and each statement runs as
SET STATEMENT sql_mode='', time_zone='+00:00' FOR <statement>. A file the two could read differently is refused: a ";" that is not
the last character of its line (outside quotes), a line ending ";" inside a quoted string, or text after the last ";".

Connection: the MariaDB client's own settings (option files, the local socket), or OPMS_DB_HOST, OPMS_DB_PORT, OPMS_DB_SOCKET,
OPMS_DB_USER and MYSQL_PWD. The client is `mariadb` (or OPMS_DB_CLIENT).

  python3 tools/sql_steps.py --database opms_dev            # apply what is pending
  python3 tools/sql_steps.py --database opms_dev --list     # show pending steps only
"""

import argparse
import os
import re
import subprocess
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
STEPS_DIR = ROOT / "db" / "migrations"
CSHARP_DIR = ROOT / "OpenPmsDentalBusiness" / "Misc" / "ForkMigrations"
# A C# step class: [ForkMigration(2026112801,"...")]. The one attribute with a constant marks an abstract base, which the runner skips.
CSHARP_STEP = re.compile(r"\[ForkMigration\((\d{10}),")
STEP_NAME = re.compile(r"^(\d{10})_[a-z0-9_]+\.sql$")
PREF_APPLIED = "ForkMigrationsApplied"
PREF_LEVEL = "ForkSchemaLevel"
PREF_IN_PROGRESS = "ForkMigrationInProgress"


class Db:
    """One database through the MariaDB command-line client. Every session runs with time_zone +00:00, so TIMESTAMP values load and read
    back as the same text, and with an empty sql_mode, as new-database.sql sets for itself and as Open Dental's databases run, whatever
    the server's default."""

    def __init__(self, database=None):
        self.database = database

    def _args(self, database):
        args = [os.environ.get("OPMS_DB_CLIENT", "mariadb"), "--batch", "--skip-column-names", "--default-character-set=utf8mb4",
                "--init-command=SET time_zone='+00:00', sql_mode=''"]
        for env, flag in (("OPMS_DB_HOST", "--host"), ("OPMS_DB_PORT", "--port"), ("OPMS_DB_SOCKET", "--socket"),
                          ("OPMS_DB_USER", "--user")):
            if os.environ.get(env):
                args.append(f"{flag}={os.environ[env]}")
        if database:
            args.append(database)
        return args

    def run(self, sql, database=...):
        """Runs `sql`; returns the result rows (tab-separated fields; NULL as None). Raises on any error."""
        db = self.database if database is ... else database
        p = subprocess.run(self._args(db), input=sql.encode("utf-8"), capture_output=True)
        if p.returncode != 0:
            raise RuntimeError(p.stderr.decode("utf-8", "replace").strip() or f"mariadb exited with {p.returncode}")
        out = p.stdout.decode("utf-8")
        if out == "":
            return []
        # One line per row; a row whose one value is empty is an empty line, so only the final line end is dropped.
        lines = out[:-1].split("\n") if out.endswith("\n") else out.split("\n")
        return [[None if f == "NULL" else f for f in line.split("\t")] for line in lines]

    def raw(self, sql):
        """Runs one query with the client's escaping off (--raw) and returns its output as it is."""
        p = subprocess.run(self._args(self.database)[:1] + ["--raw"] + self._args(self.database)[1:], input=sql.encode("utf-8"),
                           capture_output=True)
        if p.returncode != 0:
            raise RuntimeError(p.stderr.decode("utf-8", "replace").strip())
        return p.stdout.decode("utf-8")

    def load(self, path):
        """Loads a whole SQL file (new-database.sql) into the database."""
        with open(path, "rb") as f:
            p = subprocess.run(self._args(self.database), stdin=f, capture_output=True)
        if p.returncode != 0:
            raise RuntimeError(p.stderr.decode("utf-8", "replace").strip())

    def scalar(self, sql):
        rows = self.run(sql)
        return rows[0][0] if rows else None


def quote(text):
    """A string literal for SQL sent by this tool (sql_mode without NO_BACKSLASH_ESCAPES)."""
    return "'" + text.replace("\\", "\\\\").replace("'", "\\'") + "'"


def get_pref(db, name):
    """A preference's value, or None without a row (read as hex, so no character is lost to the client's escaping)."""
    h = db.scalar(f"SELECT HEX(ValueString) FROM preference WHERE PrefName={quote(name)}")
    return None if h is None else bytes.fromhex(h).decode("utf-8")


def set_pref(db, name, value):
    """As ForkMigrationRunner.SetPrefRaw: update the row, or insert it when missing."""
    if db.scalar(f"SELECT COUNT(*) FROM preference WHERE PrefName={quote(name)}") == "0":
        db.run(f"INSERT INTO preference (PrefName,ValueString) VALUES ({quote(name)},{quote(value)})")
    else:
        db.run(f"UPDATE preference SET ValueString={quote(value)} WHERE PrefName={quote(name)}")


def statements(text, name="step"):
    """The statements of a step file (statements_with_logs without the log lines)."""
    return [statement for statement, _ in statements_with_logs(text, name)]


def statements_with_logs(text, name="step"):
    """The statements of a step file, split exactly as ForkMigrationRunner splits them (SQL-2), refusing what the two could
    read differently. Lines are split on LF, a trailing CR removed. Quote state (' " `) carries across lines; inside ' or " a
    backslash skips the next character, inside ` it does not. Outside a quote, a ";" ends the statement and must be the last
    non-blank character of its line; a line whose trimmed text starts with "-- ", is "--", or starts with "#" is a comment and
    dropped; a DELIMITER line is refused. The statement is its lines joined with LF, without the final ";", trimmed; an
    empty one is skipped.

    A comment line `-- log: <text>` gives the statement that ends next its log line, as the program logs it: <text> with
    {rows} replaced by the rows changed, only when any changed. Refused, as by the program: two for one statement, an
    empty one, and one with no statement after it. Returns (statement, log line or None) pairs."""
    out, current, quote, log = [], [], None, None
    for number, line in enumerate(text.split("\n"), 1):
        if line.endswith("\r"):
            line = line[:-1]
        trimmed = line.strip()
        if quote is None:
            if trimmed.startswith("-- log:"):
                if log is not None:
                    raise SystemExit(f"{name}, line {number}: two \"-- log:\" lines for one statement")
                log = trimmed[len("-- log:"):].strip()
                if not log:
                    raise SystemExit(f"{name}, line {number}: an empty \"-- log:\" line")
                continue
            if trimmed.startswith("-- ") or trimmed == "--" or trimmed.startswith("#"):
                continue
            if trimmed.upper().startswith("DELIMITER"):
                raise SystemExit(f"{name}, line {number}: DELIMITER is a client command; a step holds plain statements")
        ended = False
        i = 0
        while i < len(line):
            c = line[i]
            if quote is not None:
                if c == "\\" and quote != "`":
                    i += 2
                    continue
                if c == quote:
                    quote = None
            elif c in "'\"`":
                quote = c
            elif c == ";":
                if line[i + 1:].strip():
                    raise SystemExit(f"{name}, line {number}: a \";\" must end its line (one statement per line, nothing after it)")
                ended = True
                line = line[:i]
                break
            i += 1
        if not ended and quote is not None and trimmed.endswith(";"):
            raise SystemExit(f"{name}, line {number}: the line ends with \";\" inside a quoted string; the program would refuse it")
        current.append(line)
        if ended:
            statement = "\n".join(current).strip()
            if statement:  # a lone ";", or one after comments only: nothing to run, as the program skips it
                out.append((statement, log))
                log = None
            current = []
    if quote is not None or "".join(current).strip():
        raise SystemExit(f"{name}: text after the last \";\" (every statement ends with \";\" at the end of a line)")
    if log is not None:
        raise SystemExit(f"{name}: a \"-- log:\" line with no statement after it")
    return out


CHECK_PREFIX = "-- check:"
CHECK_MAX_IDS_SHOWN = 50


def check_query(text, name="step"):
    """The step's `-- check:` SELECT, or None, as the program reads it (SqlForkMigrationStep.GetCheckQuery): at most one such line, before
    the first statement, holding one SELECT without ";". Every row it returns blocks the whole step."""
    query = None
    has_statement = False
    for number, line in enumerate(text.split("\n"), 1):
        trimmed = line.rstrip("\r").strip()
        if not trimmed.startswith(CHECK_PREFIX):
            if trimmed and not trimmed.startswith("--") and not trimmed.startswith("#"):
                has_statement = True
            continue
        if query is not None:
            raise SystemExit(f"{name}, line {number}: a second \"-- check:\" line; a step has one")
        if has_statement:
            raise SystemExit(f"{name}, line {number}: the \"-- check:\" line comes before the first statement")
        query = trimmed[len(CHECK_PREFIX):].strip()
        if not query.upper().startswith("SELECT ") or ";" in query:
            raise SystemExit(f"{name}, line {number}: a \"-- check:\" line holds one SELECT, without \";\"")
    return query


def check_problem(ids):
    """The refusal for a check that returned these first-column values, or None: the count and at most 50 identifiers, nothing else."""
    if not ids:
        return None
    shown = ", ".join(ids[:CHECK_MAX_IDS_SHOWN]) + (", ..." if len(ids) > CHECK_MAX_IDS_SHOWN else "")
    return f"its check found {len(ids)} row(s) that must be corrected first, so nothing was changed: {shown}."


def run_check(db, text, name="step"):
    """Refuses the step, before it is marked in progress, when its check returns a row."""
    query = check_query(text, name)
    if query is None:
        return
    rows = db.run("SET STATEMENT sql_mode='', time_zone='+00:00' FOR " + query + ";")
    problem = check_problem([str(r[0]) for r in rows or []])
    if problem:
        raise SystemExit(f"{name}: {problem}")


def check_all(db, todo):
    """Asks the checks of all pending steps before the first one runs, as the program does, and names everything that is in the way: a refusal
    half way would leave a database that neither the program nor the one before opens. Each step asks its own again (run_check)."""
    problems = []
    for _, path in todo:
        try:
            run_check(db, path.read_text(encoding="utf-8-sig"), path.name)
        except SystemExit as e:
            problems.append(str(e))
    if problems:
        raise SystemExit("\n".join(problems))


def run_statements(db, text, name="step", log=print):
    """Runs a step's statements one by one, each as the program runs it, and logs what the program logs: a statement's
    `-- log:` line when it changed rows, else the statement and its row count."""
    for statement, line in statements_with_logs(text, name):
        rows = db.run("SET STATEMENT sql_mode='', time_zone='+00:00' FOR " + statement + ";\nSELECT ROW_COUNT();")
        changed = int(rows[-1][0]) if rows and rows[-1][0] not in (None, "") else 0
        if line is not None:
            if changed > 0:
                log("  " + line.replace("{rows}", str(changed)))
        else:
            log(f"  {statement.splitlines()[0][:100]} ({max(changed, 0)} row(s))")


def steps(steps_dir=STEPS_DIR):
    """The SQL steps, by level. Refuses a badly named file or a level used twice."""
    found = {}
    if not steps_dir.is_dir():
        return []
    for p in sorted(steps_dir.iterdir()):
        if p.suffix != ".sql":
            continue
        m = STEP_NAME.match(p.name)
        if not m:
            raise SystemExit(f"{p.name}: a step is named <level>_<name>.sql, the level being yyyyMMddNN")
        level = int(m.group(1))
        if level in found:
            raise SystemExit(f"level {level} is used by {found[level].name} and {p.name}")
        found[level] = p
    return sorted(found.items())


def csharp_levels(source_dir=CSHARP_DIR):
    """The levels of the program's C# steps, read from their attributes."""
    levels = set()
    for p in sorted(source_dir.glob("*.cs")) if source_dir.is_dir() else []:
        levels.update(int(m) for m in CSHARP_STEP.findall(p.read_text(encoding="utf-8-sig")))
    return levels


def applied_levels(db):
    text = get_pref(db, PREF_APPLIED) or ""
    return {int(s) for s in text.split(",") if s.strip().isdigit()}


def pending(db, steps_dir=STEPS_DIR):
    done = applied_levels(db)
    return [(level, path) for level, path in steps(steps_dir) if level not in done]


def apply_pending(db, steps_dir=STEPS_DIR, log=print, csharp_dir=CSHARP_DIR):
    """Applies every pending step in level order, recording each as the program's runner does. Returns the levels applied.

    The program runs C# and SQL steps in one level order. This tool runs only the SQL ones, so it refuses while a C# step below a pending
    SQL step has not run: the program must upgrade the database first (on a database made from new-database.sql none is missing)."""
    if db.scalar("SELECT COUNT(*) FROM information_schema.TABLES WHERE TABLE_SCHEMA=DATABASE() AND TABLE_NAME='preference'") == "0":
        raise SystemExit("the database has no preference table; it is not an Open PMS - Dental database")
    interrupted = get_pref(db, PREF_IN_PROGRESS)
    if interrupted:
        raise SystemExit(f"fork migration step {interrupted} was interrupted on this database; it may be partly changed. "
                         "Restore the backup taken before the migration.")
    done = applied_levels(db)
    cs = csharp_levels(csharp_dir)
    todo = pending(db, steps_dir)
    clash = sorted(cs & {level for level, _ in steps(steps_dir)})
    if clash:
        raise SystemExit(f"level(s) {clash} are both a C# step and a SQL step; a level belongs to one step")
    if todo:
        missing = sorted(level for level in cs - done if level < todo[-1][0])
        if missing:
            raise SystemExit(f"the database lacks the program's C# step(s) {missing}, which run before the pending SQL steps: "
                             "upgrade it with the program first")
    check_all(db, todo)
    ran = []
    for level, path in todo:
        log(f"applying {path.name}")
        text = path.read_text(encoding="utf-8-sig")
        run_check(db, text, path.name)
        set_pref(db, PREF_IN_PROGRESS, str(level))
        run_statements(db, text, path.name, log)
        done.add(level)
        set_pref(db, PREF_APPLIED, ",".join(str(x) for x in sorted(done)))
        set_pref(db, PREF_LEVEL, str(max(done)))
        set_pref(db, PREF_IN_PROGRESS, "")
        ran.append(level)
    return ran


def main():
    ap = argparse.ArgumentParser(description=__doc__.split("\n\n")[0])
    ap.add_argument("--database", required=True)
    ap.add_argument("--list", action="store_true", help="show the pending steps without applying them")
    a = ap.parse_args()
    db = Db(a.database)
    if a.list:
        for level, path in pending(db):
            print(path.name)
        return 0
    ran = apply_pending(db)
    print(f"{len(ran)} step(s) applied" if ran else "nothing pending")
    return 0


if __name__ == "__main__":
    sys.exit(main())
