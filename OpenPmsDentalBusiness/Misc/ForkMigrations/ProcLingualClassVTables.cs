// A lingual Class V surface (docs/specs/lingual-class-v.md; package LINGUAL-V): the fork-only table proclingualclassv, one row per procedure
// whose lingual surface (L in procedurelog.Surf) is a Class V, an annex of Open Dental's procedurelog. The SQL step
// db/migrations/2026122201_proc_lingual_class_v.sql creates it, level 2026122201 of this feature's range 2026122201 to 2026122209; its one
// statement is CREATE TABLE IF NOT EXISTS followed by this declaration (a test holds the two together). Enter Treatment and Edit Procedure
// write the rows; no step does.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;

namespace OpenPmsDentalBusiness.ForkMigrations.FeatureSteps {
	///<summary>The lingual Class V table, exactly as SHOW CREATE TABLE prints it on MariaDB 10.11. Not Open Dental schema: the schema verifier
	///allows it as an extra table and ForkTables.VerifyDatabase checks it. The SQL step creates it empty, and the adoption tools hold it to
	///empty.</summary>
	public class ProcLingualClassVTables:ForkTableSet {
		public const string TABLE_PROC_LINGUAL_CLASS_V="proclingualclassv";
		///<summary>The level of the SQL step that creates the table.</summary>
		public const int LEVEL=2026122201;
		///<summary>The SQL step's file under db/migrations.</summary>
		public const string SQL_FILE_NAME="2026122201_proc_lingual_class_v.sql";

		///<summary>One row per marked procedure: the primary key on ProcNum marks a procedure at most once.</summary>
		public const string CREATE_PROC_LINGUAL_CLASS_V=@"CREATE TABLE `proclingualclassv` (
  `ProcNum` bigint(20) NOT NULL,
  PRIMARY KEY (`ProcNum`)
) ENGINE=MyISAM DEFAULT CHARSET=utf8mb3 COLLATE=utf8mb3_general_ci";

		public override string Feature {
			get { return "Lingual Class V"; }
		}

		public override string Levels {
			get { return "2026122201"; }
		}

		public override string[] ArrayCreateTables {
			get { return new[] { CREATE_PROC_LINGUAL_CLASS_V }; }
		}
	}
}
