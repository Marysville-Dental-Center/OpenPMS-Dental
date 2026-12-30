#!/usr/bin/env python3
# Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
"""Tests of tools/sql_steps.py and tools/initsql.py against a MariaDB server (connection: tools/sql_steps.py). Each test makes its own
scratch database (opms_sqltest_*) and drops it.

  python3 -I tools/test_sql_tools.py
"""

import secrets
import sys
import tempfile
import unittest
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))
import initsql  # noqa: E402
import sql_steps  # noqa: E402

PREFS = """CREATE TABLE preference (PrefNum BIGINT NOT NULL AUTO_INCREMENT PRIMARY KEY, PrefName VARCHAR(255) NOT NULL DEFAULT '',
  ValueString TEXT NOT NULL) ENGINE=MyISAM DEFAULT CHARSET=utf8mb3;
INSERT INTO preference (PrefName,ValueString) VALUES ('ForkMigrationsApplied','2026112451'),('ForkSchemaLevel','2026112451');
"""


# A folder with no C# steps: the step tests use made-up levels, not the program's.
NO_CSHARP = Path(tempfile.mkdtemp(prefix="opms_nocs_"))


class Scratch:
    def __enter__(self):
        self.name = "opms_sqltest_" + secrets.token_hex(6)
        sql_steps.Db(None).run(f"CREATE DATABASE `{self.name}` CHARACTER SET utf8mb3 COLLATE utf8mb3_general_ci", database=None)
        self.db = sql_steps.Db(self.name)
        return self.db

    def __exit__(self, *exc):
        sql_steps.Db(None).run(f"DROP DATABASE IF EXISTS `{self.name}`", database=None)


def step_dir(files):
    d = Path(tempfile.mkdtemp(prefix="opms_steps_"))
    for name, text in files.items():
        (d / name).write_text(text, encoding="utf-8")
    return d


class StepsTests(unittest.TestCase):
    def test_pending_steps_run_in_level_order_and_are_recorded_as_the_program_records_them(self):
        d = step_dir({
            "2026120102_second.sql": "INSERT INTO t (n) VALUES (2);\n",
            "2026120101_first.sql": "-- Makes t.\nCREATE TABLE IF NOT EXISTS t (n INT) ENGINE=MyISAM;\nINSERT INTO t (n) VALUES (1);\n",
        })
        with Scratch() as db:
            db.run(PREFS)
            self.assertEqual([p.name for _, p in sql_steps.pending(db, d)], ["2026120101_first.sql", "2026120102_second.sql"])
            self.assertEqual(sql_steps.apply_pending(db, d, log=lambda m: None, csharp_dir=NO_CSHARP), [2026120101, 2026120102])
            self.assertEqual(db.run("SELECT n FROM t ORDER BY n"), [["1"], ["2"]])
            self.assertEqual(sql_steps.get_pref(db, "ForkMigrationsApplied"), "2026112451,2026120101,2026120102")
            self.assertEqual(sql_steps.get_pref(db, "ForkSchemaLevel"), "2026120102")
            self.assertEqual(sql_steps.get_pref(db, "ForkMigrationInProgress"), "")
            self.assertEqual(sql_steps.apply_pending(db, d, log=lambda m: None, csharp_dir=NO_CSHARP), [], "nothing runs twice")

    def test_a_failed_step_stays_in_progress_and_stops_the_next_run(self):
        d = step_dir({"2026120101_broken.sql": "INSERT INTO missing_table VALUES (1);\n"})
        with Scratch() as db:
            db.run(PREFS)
            with self.assertRaises(RuntimeError):
                sql_steps.apply_pending(db, d, log=lambda m: None, csharp_dir=NO_CSHARP)
            self.assertEqual(sql_steps.get_pref(db, "ForkMigrationInProgress"), "2026120101")
            self.assertEqual(sql_steps.get_pref(db, "ForkMigrationsApplied"), "2026112451", "not recorded as applied")
            with self.assertRaises(SystemExit) as e:
                sql_steps.apply_pending(db, d, log=lambda m: None, csharp_dir=NO_CSHARP)
            self.assertIn("interrupted", str(e.exception))

    def test_a_missing_csharp_step_below_a_sql_step_stops_the_run(self):
        cs = step_dir({"Steps.cs": '[ForkMigration(2026120105,"a C# step")]\npublic class X:ForkMigrationStep {}\n'})
        d = step_dir({"2026120110_after.sql": "CREATE TABLE IF NOT EXISTS t (n INT);\n"})
        with Scratch() as db:
            db.run(PREFS)
            with self.assertRaises(SystemExit) as e:
                sql_steps.apply_pending(db, d, log=lambda m: None, csharp_dir=cs)
            self.assertIn("2026120105", str(e.exception))
            self.assertEqual(db.run("SHOW TABLES LIKE 't'"), [], "nothing ran")
            sql_steps.set_pref(db, "ForkMigrationsApplied", "2026112451,2026120105")
            self.assertEqual(sql_steps.apply_pending(db, d, log=lambda m: None, csharp_dir=cs), [2026120110])
        with Scratch() as db:
            db.run(PREFS)
            with self.assertRaises(SystemExit):
                sql_steps.apply_pending(db, step_dir({"2026120105_same.sql": ""}), log=lambda m: None, csharp_dir=cs)

    def test_the_programs_csharp_and_sql_steps_are_found(self):
        levels = sql_steps.csharp_levels()
        self.assertIn(2026112312, levels)
        self.assertNotIn(2026112801, levels, "a SQL step since SQL-3")
        self.assertGreaterEqual(len(levels), 38)
        self.assertIn(2026112801, [level for level, _ in sql_steps.steps()])

    def test_statements_split_as_the_programs_runner_splits_them(self):
        text = "-- Why.\nCREATE TABLE t (n INT);\n# note\nINSERT INTO t VALUES (1),\n  (2);\nINSERT INTO t VALUES ('a;b');\n"
        self.assertEqual(sql_steps.statements(text),
                         ["CREATE TABLE t (n INT)", "INSERT INTO t VALUES (1),\n  (2)", "INSERT INTO t VALUES ('a;b')"])
        # Comment lines are dropped inside a statement too; CRLF reads as LF; a backslash does not escape in backticks.
        self.assertEqual(sql_steps.statements("UPDATE t\r\n-- why\r\nSET n = 2;\r\nSELECT `a\\`;\n"),
                         ["UPDATE t\nSET n = 2", "SELECT `a\\`"])
        self.assertEqual(sql_steps.statements(""), [], "an empty step is allowed")
        self.assertEqual(sql_steps.statements(";\n-- x\n;\nSELECT 1;\n"), ["SELECT 1"], "empty statements are skipped")
        for bad in ("SELECT 1; SELECT 2;\n", "SELECT 1; -- after\n", "INSERT INTO t VALUES ('a;\nb');\n", "SELECT 1\n",
                    "DELIMITER //\n", "SELECT 'open;\n"):
            with self.assertRaises(SystemExit, msg=repr(bad)):
                sql_steps.statements(bad)

    def test_log_lines_belong_to_the_next_statement_and_are_checked_as_the_program_checks_them(self):
        text = "-- log: Granted {rows} row(s)\nINSERT INTO t VALUES (1);\nSELECT 1;\n"
        self.assertEqual(sql_steps.statements_with_logs(text),
                         [("INSERT INTO t VALUES (1)", "Granted {rows} row(s)"), ("SELECT 1", None)])
        for bad in ("-- log: a\n-- log: b\nSELECT 1;\n", "-- log:\nSELECT 1;\n", "SELECT 1;\n-- log: after\n"):
            with self.assertRaises(SystemExit, msg=repr(bad)):
                sql_steps.statements(bad)
        with Scratch() as db:
            db.run("CREATE TABLE t (n INT) ENGINE=MyISAM;")
            said = []
            sql_steps.run_statements(db, "-- log: Added {rows}\nINSERT INTO t VALUES (1),(2);\n-- log: Never\n"
                                         "DELETE FROM t WHERE n = 9;\n", log=said.append)
            self.assertEqual(said, ["  Added 2"], "a log line only when rows changed")

    def test_a_check_with_rows_refuses_the_whole_step_before_it_is_marked_in_progress(self):
        d = step_dir({"2026120101_checked.sql": "-- Needs no duplicates.\n-- check: SELECT n FROM t WHERE n>1 ORDER BY n\n"
                      "CREATE TABLE IF NOT EXISTS u (n INT) ENGINE=MyISAM;\n"})
        with Scratch() as db:
            db.run(PREFS + "CREATE TABLE t (n INT) ENGINE=MyISAM; INSERT INTO t VALUES (1),(5),(7);")
            with self.assertRaises(SystemExit) as e:
                sql_steps.apply_pending(db, d, log=lambda m: None, csharp_dir=NO_CSHARP)
            self.assertIn("2 row(s) that must be corrected first, so nothing was changed: 5, 7.", str(e.exception))
            self.assertEqual(sql_steps.get_pref(db, "ForkMigrationInProgress") or "", "", "not left in progress")
            self.assertEqual(db.run("SHOW TABLES LIKE 'u'"), [], "no statement ran")
            db.run("DELETE FROM t WHERE n>1")
            self.assertEqual(sql_steps.apply_pending(db, d, log=lambda m: None, csharp_dir=NO_CSHARP), [2026120101])

    def test_all_checks_are_asked_before_the_first_step_and_name_everything_in_the_way(self):
        d = step_dir({
            "2026120101_first.sql": "CREATE TABLE IF NOT EXISTS u (n INT) ENGINE=MyISAM;\n",
            "2026120102_one.sql": "-- check: SELECT n FROM t WHERE n>1 ORDER BY n\nINSERT INTO u VALUES (1);\n",
            "2026120103_two.sql": "-- check: SELECT n FROM t WHERE n=1\n",
        })
        with Scratch() as db:
            db.run(PREFS + "CREATE TABLE t (n INT) ENGINE=MyISAM; INSERT INTO t VALUES (1),(5),(7);")
            with self.assertRaises(SystemExit) as e:
                sql_steps.apply_pending(db, d, log=lambda m: None, csharp_dir=NO_CSHARP)
            self.assertIn("2026120102_one.sql: its check found 2 row(s)", str(e.exception))
            self.assertIn("2026120103_two.sql: its check found 1 row(s)", str(e.exception))
            self.assertEqual(db.run("SHOW TABLES LIKE 'u'"), [], "not even the step before them ran")
            self.assertEqual(sql_steps.get_pref(db, "ForkMigrationsApplied"), "2026112451")
            db.run("DELETE FROM t")
            self.assertEqual(sql_steps.apply_pending(db, d, log=lambda m: None, csharp_dir=NO_CSHARP), [2026120101, 2026120102, 2026120103])

    def test_a_check_line_is_read_as_the_program_reads_it(self):
        self.assertIsNone(sql_steps.check_query("-- no check\nSELECT 1;\n"))
        self.assertEqual(sql_steps.check_query("-- check: SELECT a FROM b \r\nSELECT 1;\n"), "SELECT a FROM b")
        for text in ("-- check: SELECT 1\n-- check: SELECT 2\n", "SELECT 1;\n-- check: SELECT 2\n", "-- check: DELETE FROM t\n",
                     "-- check: SELECT 1; SELECT 2\n"):
            with self.assertRaises(SystemExit, msg=text):
                sql_steps.check_query(text)
        self.assertIsNone(sql_steps.check_problem([]))
        self.assertTrue(sql_steps.check_problem([str(i) for i in range(60)]).endswith("48, 49, ...."))

    def test_the_patient_email_step_waits_for_shared_addresses_then_gives_each_patient_a_different_one(self):
        # NonPatient (1), Archived (3) and Deleted (4) charts are exempt (owner, 2026-12-05): they may share an address.
        path = sql_steps.STEPS_DIR / "2026120501_patient_email_unique.sql"
        text = path.read_text(encoding="utf-8-sig")
        before = ("ALTER TABLE patient ADD COLUMN `_portal_active_email` varchar(100) GENERATED ALWAYS AS (case when `PatStatus` = 0 and "
                  "`Email` <> '' then `Email` else NULL end) VIRTUAL, ADD UNIQUE KEY `portal_active_email_uniq` (`_portal_active_email`);")
        with Scratch() as db:
            db.run("CREATE TABLE patient (PatNum BIGINT PRIMARY KEY, PatStatus TINYINT NOT NULL, Email VARCHAR(100) DEFAULT '') "
                   "ENGINE=MyISAM DEFAULT CHARSET=utf8mb3;" + before
                   + "INSERT INTO patient (PatNum,PatStatus,Email) VALUES (1,0,'a@example.com'),(2,2,'A@example.com '),(3,1,'b@example.com'),(4,0,''),(5,2,''),"
                   "(6,3,'a@example.com'),(7,4,'b@example.com');")
            with self.assertRaises(SystemExit) as e:
                sql_steps.run_check(db, text, path.name)
            self.assertIn("2 row(s) that must be corrected first, so nothing was changed: 1, 2.", str(e.exception))
            db.run("UPDATE patient SET Email='' WHERE PatNum=2")
            sql_steps.run_check(db, text, path.name)
            for _ in range(2):  # safe to run again
                sql_steps.run_statements(db, text, path.name, log=lambda m: None)
            self.assertIn("case when `Email` <> '' and `PatStatus` not in (1,3,4) then `Email` else NULL end",
                          db.run("SHOW CREATE TABLE patient")[0][1])
            self.assertEqual(db.run("SELECT PatNum FROM patient WHERE _portal_active_email IS NOT NULL ORDER BY PatNum"), [["1"]])
            with self.assertRaises(RuntimeError):  # a Prospective chart is covered
                db.run("INSERT INTO patient (PatNum,PatStatus,Email) VALUES (8,7,'a@example.com');")
            db.run("INSERT INTO patient (PatNum,PatStatus,Email) VALUES (9,3,'a@example.com');")  # an Archived one is not

    def test_the_fork_rows_steps_move_the_programs_grants_and_copy_the_release_and_run_again_safely(self):
        # FORK-ROWS (docs/specs/fork-rows.md): step A moves the grants of the program's own permissions (PermType 10000 and up) out of
        # grouppermission; step B copies the release rows (documentmisc types 100 to 103) and keeps them.
        grants = sql_steps.STEPS_DIR / "2026121241_fork_group_permissions.sql"
        release = sql_steps.STEPS_DIR / "2026121242_fork_release_parts.sql"
        with Scratch() as db:
            db.run("CREATE TABLE grouppermission (GroupPermNum BIGINT NOT NULL AUTO_INCREMENT PRIMARY KEY, NewerDate DATE NOT NULL DEFAULT '0001-01-01',"
                   " NewerDays INT NOT NULL, UserGroupNum BIGINT NOT NULL, PermType SMALLINT NOT NULL, FKey BIGINT NOT NULL) ENGINE=MyISAM DEFAULT CHARSET=utf8mb3;"
                   "INSERT INTO grouppermission (NewerDate,NewerDays,UserGroupNum,PermType,FKey) VALUES ('0001-01-01',0,1,24,0),"
                   "('2026-01-02',7,1,10000,0),('0001-01-01',0,2,10200,5),('0001-01-01',0,2,10200,5),('0001-01-01',0,3,13,0);"
                   "CREATE TABLE documentmisc (DocMiscNum BIGINT NOT NULL AUTO_INCREMENT PRIMARY KEY, DateCreated DATE NOT NULL DEFAULT '0001-01-01',"
                   " FileName VARCHAR(255) NOT NULL, DocMiscType TINYINT NOT NULL, RawBase64 LONGTEXT NOT NULL) ENGINE=MyISAM DEFAULT CHARSET=utf8mb3;"
                   "INSERT INTO documentmisc (DateCreated,FileName,DocMiscType,RawBase64) VALUES ('2026-12-01','ForkRelease.manifest',100,'TQ=='),"
                   "('2026-12-01','0001',101,'QQ=='),('2026-12-01','0002',101,'Qg=='),('2026-12-01','ForkRuntime.manifest',102,'Ug=='),"
                   "('2026-12-01','0001',103,'Uw=='),('2026-12-01','UpdateFiles.zip',0,'AAAA');")
            said = []
            for _ in range(2):  # safe to run again
                sql_steps.run_statements(db, grants.read_text(encoding="utf-8-sig"), grants.name, log=said.append)
                sql_steps.run_statements(db, release.read_text(encoding="utf-8-sig"), release.name, log=said.append)
            self.assertEqual(db.run("SELECT UserGroupNum,PermType FROM grouppermission ORDER BY GroupPermNum"), [["1", "24"], ["3", "13"]],
                             "only Open Dental's grants stay")
            self.assertEqual(db.run("SELECT NewerDate,NewerDays,UserGroupNum,PermType,FKey FROM forkgrouppermission ORDER BY ForkGroupPermNum"),
                             [["2026-01-02", "7", "1", "10000", "0"], ["0001-01-01", "0", "2", "10200", "5"], ["0001-01-01", "0", "2", "10200", "5"]],
                             "moved with their dates and FKeys; two equal rows stay two")
            self.assertEqual(db.run("SELECT PartType,FileName,RawBase64 FROM forkreleasepart ORDER BY PartType,FileName"),
                             [["0", "ForkRelease.manifest", "TQ=="], ["1", "0001", "QQ=="], ["1", "0002", "Qg=="], ["2", "ForkRuntime.manifest", "Ug=="],
                              ["3", "0001", "Uw=="]], "each release row once")
            self.assertEqual(db.run("SELECT COUNT(*) FROM documentmisc"), [["6"]], "documentmisc is kept")
            self.assertEqual(len([x for x in said if "Moved" in x]), 1, "the second run moves nothing")

    def test_a_level_used_twice_or_a_bad_name_is_refused(self):
        with self.assertRaises(SystemExit):
            sql_steps.steps(step_dir({"2026120101_a.sql": "", "2026120101_b.sql": ""}))
        with self.assertRaises(SystemExit):
            sql_steps.steps(step_dir({"20261201_short.sql": ""}))

    def test_a_database_without_preferences_is_not_touched(self):
        with Scratch() as db:
            with self.assertRaises(SystemExit):
                sql_steps.apply_pending(db, step_dir({"2026120101_a.sql": "CREATE TABLE x (n INT);\n"}), log=lambda m: None)
            self.assertEqual(db.run("SHOW TABLES"), [])


class WriterTests(unittest.TestCase):
    def test_values_are_written_as_the_csharp_writer_writes_them(self):
        with Scratch() as db:
            db.run(PREFS + """CREATE TABLE v (k INT NOT NULL PRIMARY KEY, s VARCHAR(50), b VARBINARY(4), d DATETIME, f DOUBLE)
                ENGINE=MyISAM DEFAULT CHARSET=utf8mb3;
                INSERT INTO v VALUES (2, 'a''b"c\\\\d\\ne\\rf', 0x0102, '2026-12-01 08:30:00', 1.5),
                                     (1, NULL, '', NULL, NULL), (3, 'é', NULL, '0001-01-01 00:00:00', -0.25);""")
            text = initsql.write(db)
            self.assertIn("INSERT INTO `v` (`k`,`s`,`b`,`d`,`f`) VALUES\n"
                          "(1,NULL,'',NULL,NULL),\n"
                          "(2,'a\\'b\\\"c\\\\d\\ne\\rf',0x0102,'2026-12-01 08:30:00',1.5),\n"
                          "(3,'é',NULL,'0001-01-01 00:00:00',-0.25);\n\n", text)
            self.assertIn("CREATE TABLE `v` (\n  `k` int(11) NOT NULL,", text)
            self.assertTrue(text.startswith("/*\nOpen PMS - Dental: a new database.\n\nCreates the 2 tables"))
            self.assertTrue(text.endswith("SET SQL_NOTES=@OLD_SQL_NOTES */;\n"))
            self.assertNotIn("AUTO_INCREMENT=", text)


class InitSqlTests(unittest.TestCase):
    def test_the_committed_file_writes_back_byte_for_byte(self):
        self.assertEqual(initsql.with_committed_file(initsql.write).encode("utf-8"), initsql.INIT_SQL.read_bytes())

    def test_a_build_applies_new_steps_on_top_of_the_committed_file(self):
        d = step_dir({"2099010101_example.sql": "CREATE TABLE IF NOT EXISTS forkexample (ForkExampleNum BIGINT NOT NULL "
                                                 "AUTO_INCREMENT PRIMARY KEY) ENGINE=MyISAM DEFAULT CHARSET=utf8mb3;\n"})
        out = Path(tempfile.mkdtemp(prefix="opms_initsql_")) / "new-database.sql"
        self.assertEqual(initsql.build(out=out, steps_dir=d, csharp_dir=NO_CSHARP), [2099010101])
        text = out.read_text(encoding="utf-8")
        self.assertIn("/*Table structure for table `forkexample` */", text)
        self.assertIn("at fork schema level 2099010101", text)
        self.assertIn("2099010101", text.split("INSERT INTO `preference`")[1].split(";\n")[0], "the step is recorded")
        self.assertRegex(text, r"\('ForkAdoptedFrom','new=1;source=[0-9.]+;level=2099010101;adopted=db/init/new-database.sql'",
                         "the file's adoption record names the level it is now at, as the C# generator writes it")


if __name__ == "__main__":
    unittest.main()
