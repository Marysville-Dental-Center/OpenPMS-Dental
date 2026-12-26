#!/usr/bin/env python3
# Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
"""Makes db/init/new-database.sql with MariaDB alone, on any system (docs/specs/cross-platform-database.md, section 3).

  python3 tools/initsql.py build   # load the committed file, apply the pending SQL steps, write it back
  python3 tools/initsql.py check   # load the committed file and write it back: it must come out byte for byte
  python3 tools/initsql.py write --database NAME --out FILE   # write any database in the format

The format is tools/DevDbTool/InitSqlWriter.cs's, exactly: a header, the session settings, then for every table in name order its
SHOW CREATE TABLE without the AUTO_INCREMENT counter and its rows in primary key order as multi-row INSERTs, values as the server prints
them, LF line ends. `check` proves this writer still agrees with the committed file; on Windows the program's own regeneration test
(tests/ForkMigrationTests, InitSqlRegenerationTests) proves the committed file agrees with a full rebuild from the seed dump.

A scratch database `opms_initsql_<random>` is made and dropped. Connection settings: tools/sql_steps.py.
"""

import argparse
import os
import re
import secrets
import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))  # works under python -I too
import sql_steps  # noqa: E402

ROOT = sql_steps.ROOT
INIT_SQL = ROOT / "db" / "init" / "new-database.sql"
MAX_STATEMENT_CHARS = 1000000
NUMERIC = {"tinyint", "smallint", "mediumint", "int", "bigint", "decimal", "float", "double"}
DATES = {"date", "datetime", "timestamp", "time", "year"}
TEXT = {"char", "varchar", "tinytext", "text", "mediumtext", "longtext", "enum", "set"}
BINARY = {"binary", "varbinary", "tinyblob", "blob", "mediumblob", "longblob"}
ESCAPES = {"\\": "\\\\", "'": "\\'", '"': '\\"', "\0": "\\0", "\n": "\\n", "\r": "\\r", "\x1a": "\\Z"}


def header(count_tables, level, od_schema):
    return (
        "/*\n"
        "Open PMS - Dental: a new database.\n"
        "\n"
        f"Creates the {count_tables} tables of a database at fork schema level {level} (the Open Dental {od_schema} schema and the\n"
        "fork's), with the rows the program needs to start: preferences, definitions, user groups and permissions, the user Admin,\n"
        "program links (all off) and procedure codes (named by their code only). No patients and no office data. Admin has a blank\n"
        "password, which the program asks to set at the first logon. No third-party copyrighted content: no CDT descriptors, no\n"
        "medical code system titles (ICD, CPT, SNOMED CT, LOINC and the others) and no vendor logos.\n"
        "\n"
        "Load it into a new, empty database created with CHARACTER SET utf8mb3 (db/README.md). Nothing is dropped: in a database\n"
        "that already has tables, loading stops at the first CREATE TABLE.\n"
        "\n"
        "Generated from UnitTests/Resources/dump.txt by tools/New-InitSql.ps1 (DevDbTool --export-init-sql). Do not edit it by hand:\n"
        "regenerate it after every new fork migration step.\n"
        "\n"
        "Part of Open PMS - Dental, a fork of Open Dental. Licensed under the GNU General Public License, version 2.\n"
        "See LICENSE and NOTICE in the repository root.\n"
        "*/\n\n"
        "/*!40101 SET NAMES utf8 */;\n\n"
        "/*!40101 SET SQL_MODE=''*/;\n\n"
        "/*!40014 SET @OLD_UNIQUE_CHECKS=@@UNIQUE_CHECKS, UNIQUE_CHECKS=0 */;\n"
        "/*!40014 SET @OLD_FOREIGN_KEY_CHECKS=@@FOREIGN_KEY_CHECKS, FOREIGN_KEY_CHECKS=0 */;\n"
        "/*!40101 SET @OLD_SQL_MODE=@@SQL_MODE, SQL_MODE='NO_AUTO_VALUE_ON_ZERO' */;\n"
        "/*!40111 SET @OLD_SQL_NOTES=@@SQL_NOTES, SQL_NOTES=0 */;\n\n"
    )


FOOTER = (
    "/*!40101 SET SQL_MODE=@OLD_SQL_MODE */;\n"
    "/*!40014 SET FOREIGN_KEY_CHECKS=@OLD_FOREIGN_KEY_CHECKS */;\n"
    "/*!40014 SET UNIQUE_CHECKS=@OLD_UNIQUE_CHECKS */;\n"
    "/*!40111 SET SQL_NOTES=@OLD_SQL_NOTES */;\n"
)


def unhex(h):
    return None if h is None else bytes.fromhex(h).decode("utf-8")


def select_expression(column, data_type, table):
    """Every value comes back as hex, so neither the client's escaping nor its NULL marker can change it: numbers and dates as the server
    prints them (CAST AS CHAR), text in UTF-8, binary as its own hex (written 0x...)."""
    name = f"`{column}`"
    if data_type in NUMERIC or data_type in DATES:
        return f"HEX(CAST({name} AS CHAR))"
    if data_type in TEXT:
        return f"HEX(CONVERT({name} USING utf8mb4))"
    if data_type in BINARY:
        return f"HEX({name})"
    raise SystemExit(f"column {table}.{column} has type {data_type}, which the writer does not handle yet")


def literal(data_type, value):
    if value is None:
        return "NULL"
    if data_type in BINARY:
        return "0x" + value if value else "''"
    text = unhex(value)
    if data_type in NUMERIC:
        return text
    return "'" + "".join(ESCAPES.get(c, c) for c in text) + "'"


def write(db):
    """The database as the C# writer writes it."""
    tables = db.run("SELECT TABLE_NAME, TABLE_TYPE FROM information_schema.TABLES WHERE TABLE_SCHEMA=DATABASE()")
    for name, kind in tables:
        if kind != "BASE TABLE":
            raise SystemExit(f"only tables can be written; {name} is a {kind}")
    # Ordinal, as StringComparer.Ordinal (table names are ASCII).
    names = sorted(name for name, _ in tables)
    columns = {}
    for table, column, data_type, position in db.run(
            "SELECT TABLE_NAME, COLUMN_NAME, DATA_TYPE, ORDINAL_POSITION FROM information_schema.COLUMNS WHERE TABLE_SCHEMA=DATABASE()"):
        columns.setdefault(table, []).append((int(position), column, data_type.lower()))
    keys = {}
    for table, column, seq in db.run("SELECT TABLE_NAME, COLUMN_NAME, SEQ_IN_INDEX FROM information_schema.STATISTICS "
                                     "WHERE TABLE_SCHEMA=DATABASE() AND INDEX_NAME='PRIMARY'"):
        keys.setdefault(table, []).append((int(seq), column))
    out = [header(len(names), sql_steps.get_pref(db, sql_steps.PREF_LEVEL) or "",
                  sql_steps.get_pref(db, "OdSchemaCompat") or "")]
    for table in names:
        cols = [(c, t) for _, c, t in sorted(columns[table])]
        key = [c for _, c in sorted(keys.get(table, []))] or [c for c, _ in cols]
        out.append(f"/*Table structure for table `{table}` */\n\n")
        create = show_create(db, table)
        out.append(create + ";\n\n")
        out.append(rows(db, table, cols, key))
    out.append(FOOTER)
    return "".join(out)


def show_create(db, table):
    """SHOW CREATE TABLE without the AUTO_INCREMENT counter, LF line ends. Read raw (the client's batch escaping off): one row, the
    table's name, a tab, then the statement as the server prints it."""
    raw = db.raw(f"SHOW CREATE TABLE `{table}`")
    if raw.endswith("\n"):
        raw = raw[:-1]
    name, _, text = raw.partition("\t")
    if name != table or not text.startswith("CREATE TABLE"):
        raise SystemExit(f"unexpected SHOW CREATE TABLE output for {table}")
    text = text.replace("\r\n", "\n")
    return re.sub(r" AUTO_INCREMENT=\d+", "", text)


def rows(db, table, cols, key):
    select = ("SELECT " + ",".join(select_expression(c, t, table) for c, t in cols) + f" FROM `{table}` ORDER BY "
              + ",".join(f"`{k}`" for k in key))
    data = db.run(select)
    if not data:
        return ""
    insert = f"INSERT INTO `{table}` (" + ",".join(f"`{c}`" for c, _ in cols) + ") VALUES\n"
    parts = [f"/*Data for the table `{table}` */\n\n"]
    statement = None  # characters written since the statement's INSERT, as the C# writer counts them
    for i, row in enumerate(data):
        piece = []
        if statement is None:
            statement = 0
            piece.append(insert)
        piece.append("(" + ",".join(literal(t, v) for (_, t), v in zip(cols, row)) + ")")
        text = "".join(piece)
        statement += utf16_len(text)
        last = i == len(data) - 1
        if last or statement >= MAX_STATEMENT_CHARS:
            text += ";\n"
            statement = None
        else:
            text += ",\n"
            statement += 2
        parts.append(text)
    parts.append("\n")
    return "".join(parts)


def utf16_len(text):
    """The C# writer measures in UTF-16 units (StringBuilder.Length)."""
    return len(text) + sum(1 for c in text if ord(c) > 0xFFFF)


def scratch():
    name = "opms_initsql_" + secrets.token_hex(6)
    server = sql_steps.Db(None)
    server.run(f"CREATE DATABASE `{name}` CHARACTER SET utf8mb3 COLLATE utf8mb3_general_ci", database=None)
    return server, name


def with_committed_file(action, source=INIT_SQL):
    server, name = scratch()
    try:
        db = sql_steps.Db(name)
        db.load(source)
        return action(db)
    finally:
        server.run(f"DROP DATABASE IF EXISTS `{name}`", database=None)


def main():
    ap = argparse.ArgumentParser(description=__doc__.split("\n\n")[0])
    sub = ap.add_subparsers(dest="command", required=True)
    sub.add_parser("check", help="the committed file must write back byte for byte")
    sub.add_parser("build", help="apply the pending SQL steps to the committed file")
    w = sub.add_parser("write", help="write a database in the format")
    w.add_argument("--database", required=True)
    w.add_argument("--out", required=True)
    a = ap.parse_args()

    if a.command == "write":
        Path(a.out).write_bytes(write(sql_steps.Db(a.database)).encode("utf-8"))
        return 0
    if a.command == "check":
        committed = INIT_SQL.read_bytes()
        got = with_committed_file(write).encode("utf-8")
        if got == committed:
            print(f"ok: {INIT_SQL.relative_to(ROOT)} writes back byte for byte")
            return 0
        a_lines, b_lines = committed.split(b"\n"), got.split(b"\n")
        for n, (x, y) in enumerate(zip(a_lines, b_lines), 1):
            if x != y:
                print(f"line {n} differs:\n  committed: {x[:200]!r}\n  written:   {y[:200]!r}")
                break
        else:
            print(f"lengths differ: committed {len(committed)} bytes, written {len(got)}")
        return 1

    ran = build()
    print(f"applied {len(ran)} step(s); wrote {INIT_SQL.relative_to(ROOT)}" if ran
          else "nothing pending: the file already has every SQL step")
    return 0


def set_adopted_level(db):
    """The file's own adoption record (ForkAdoptedFrom, "new=1;source=...;level=N;adopted=...") names the level it was made at: as the
    C# generator writes it (DevDbTool's InitSqlScrub), its level= becomes ForkSchemaLevel once the steps ran. Any other record is left alone."""
    adopted = sql_steps.get_pref(db, "ForkAdoptedFrom")
    level = sql_steps.get_pref(db, sql_steps.PREF_LEVEL)
    if adopted and level and adopted.startswith("new=1;"):
        updated = re.sub(r"(?<=;level=)[0-9]+(?=;)", level, adopted, count=1)
        if updated != adopted:
            sql_steps.set_pref(db, "ForkAdoptedFrom", updated)


def set_fixed_values(db, ran):
    """A step that writes its own time would change the file at each generation: a new database has a fixed time instead, the same that
    DevDbTool's InitSqlScrub sets (FixedDateTime)."""
    if any(str(level) == "2026122520" for level in ran):
        db.run("UPDATE forksetting SET SettingValue='2026-01-01 00:00:00' WHERE SettingKey='RepeatChargeQuarterlyThreeMonths'")


def build(source=INIT_SQL, out=INIT_SQL, steps_dir=sql_steps.STEPS_DIR, csharp_dir=sql_steps.CSHARP_DIR):
    """Loads `source`, applies the SQL steps it lacks and, when any ran, writes the database to `out`. Returns the levels applied. Refused
    while the file lacks a C# step below a pending SQL step: the file is then regenerated on Windows first (db/README.md)."""
    def run(db):
        ran = sql_steps.apply_pending(db, steps_dir, log=lambda m: None, csharp_dir=csharp_dir)
        if ran:
            set_adopted_level(db)
            set_fixed_values(db, ran)
        return ran, (write(db) if ran else None)
    ran, text = with_committed_file(run, source)
    if ran:
        Path(out).write_bytes(text.encode("utf-8"))
    return ran


if __name__ == "__main__":
    sys.exit(main())
