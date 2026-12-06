using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;

namespace OpenPmsDentalBusiness.ForkMigrations {
	///<summary>Compares a database schema with the Open Dental schema it must match exactly. Three references are embedded in this assembly:
	///- Open Dental 26.2.0 (Reference/OdSchema-26.2.0.sql), the schema a migrated database must have now: the 26.1.70 reference plus the changes of
	///  Open Dental's published 26.2 database documents, with the NULL/NOT NULL, defaults and keys the documents do not publish marked INFERRED in
	///  the file. This is the default (ReferenceVersion, GetReference, VerifyDatabase).
	///- Open Dental 26.1.70 (Reference/OdSchema-26.1.70.sql): the 25.3.48 reference plus the changes of Open Dental's published 25.4 and 26.1
	///  database documents; what the 25.4 and 26.1 steps (OdParity26_1.cs) produce. The 26.2 step (OdParity26_2.cs) starts from it.
	///- Open Dental 25.3.48 (Reference/OdSchema-25.3.48.sql), built from a schema-only dump of an Open Dental 25.3.48 database: what the 25.3 steps
	///  (OdParity25_3.cs) produce and what an office database must have before it is adopted.
	///Tables, columns (type, NULL, default, extra, charset, position), keys, engine and charset must match, except for the documented exceptions,
	///each of which says why it is allowed. This program's own tables (ForkTableSet, for example the routine maintenance tables) are extra tables
	///of that kind; ForkTables.VerifyDatabase compares them with their own declarations.</summary>
	public static class SchemaVerifier {
		///<summary>The Open Dental version a migrated database must match: the version of the default reference. Written to OdSchemaCompat when a
		///database matches it.</summary>
		public const string ReferenceVersion=ReferenceVersion26_2_0;
		///<summary>Name of the default embedded reference snapshot (its LogicalName in OpenPmsDentalBusiness.csproj).</summary>
		public const string ReferenceResourceName=ReferenceResourceName26_2_0;
		///<summary>Open Dental 26.2.0: the target of the 26.2 migration (the version of Open Dental's published 26.2 database documents).</summary>
		public const string ReferenceVersion26_2_0="26.2.0";
		///<summary>Name of the embedded 26.2.0 reference.</summary>
		public const string ReferenceResourceName26_2_0="OdSchema-26.2.0.sql";
		///<summary>Open Dental 26.1.70: the target of the M2 migration, and the schema the 26.2 step starts from.</summary>
		public const string ReferenceVersion26_1_70="26.1.70";
		///<summary>Name of the embedded 26.1.70 reference.</summary>
		public const string ReferenceResourceName26_1_70="OdSchema-26.1.70.sql";
		///<summary>Open Dental 25.3.48: an office database before adoption, and the schema after the 25.3 steps.</summary>
		public const string ReferenceVersion25_3_48="25.3.48";
		///<summary>Name of the embedded 25.3.48 reference.</summary>
		public const string ReferenceResourceName25_3_48="OdSchema-25.3.48.sql";

		///<summary>The patient portal's generated column in patient that is not Open Dental schema. Adoption keeps it and its unique key (owner
		///decision of 2026-11-25); since fork step 2026120501 (UNIQUE-EMAIL, owner 2026-12-05) it is the non-empty e-mail address of every chart but
		///NonPatient, Archived and Deleted ones, so the key gives each of those patients a different one. The verifier allows them with exactly the expected definitions (PortalActiveEmailColumnDefinition,
		///PortalActiveEmailIndexDefinition), against every reference; the earlier definition only on a database the step has not run on.
		///</summary>
		public const string PortalActiveEmailColumn="_portal_active_email";
		///<summary>The unique key on patient._portal_active_email.</summary>
		public const string PortalActiveEmailIndex="portal_active_email_uniq";
		///<summary>The expected definition of patient._portal_active_email, as SHOW CREATE TABLE prints it after the column name (SchemaColumn.Definition).
		///Any other definition of a column of that name is a mismatch.</summary>
		public const string PortalActiveEmailColumnDefinition="varchar(100) GENERATED ALWAYS AS (case when `Email` <> '' and `PatStatus` not in (1,3,4) "
			+"then `Email` else NULL end) VIRTUAL";
		///<summary>The definition before fork step 2026120501 (active patients only), as a patient portal created it. Allowed only on a database that
		///step has not run on (ForkMigrationsApplied); the step redefines it.</summary>
		public const string PortalActiveEmailColumnDefinitionBeforeStep="varchar(100) GENERATED ALWAYS AS (case when `PatStatus` = 0 and `Email` <> '' "
			+"then `Email` else NULL end) VIRTUAL";
		///<summary>The fork step that redefines the column (db/migrations/2026120501_patient_email_unique.sql).</summary>
		public const long PortalActiveEmailStepLevel=2026120501;
		///<summary>The expected definition of the key portal_active_email_uniq (SchemaIndex.Definition). Any other definition is a mismatch.</summary>
		public const string PortalActiveEmailIndexDefinition="UNIQUE KEY (`_portal_active_email`)";
		///<summary>The column and key as DDL, for tests and the tools that add them to a scratch database.</summary>
		public const string PortalActiveEmailAddDdl="ADD COLUMN `"+PortalActiveEmailColumn+"` "+PortalActiveEmailColumnDefinition+", ADD UNIQUE KEY `"
			+PortalActiveEmailIndex+"` (`"+PortalActiveEmailColumn+"`)";

		///<summary>The 53 tables that our 24.3 code declares but that exist only in Open Dental's own HQ database. An office database never has them
		///and Open Dental 25.3 does not either (docs/specs/schema-changes-24.3-to-26.1.md, "HQ-internal tables"). A database made by the 24.3
		///convert scripts can have a few of them. The 54th of that document, ehrcode, is a fork-only table since EHR-2 (EhrTables in EhrSteps.cs):
		///it is excepted once, as this program's own table.</summary>
		public static readonly string[] ArrayHqOnlyTables=new string[] {
			"address","apibilling","bugsubmission","bugsubmissionhash","chatuser","child","childparent","childparentlink","childroom","childroomlog",
			"cloudbilling","commloghist","eservicebilling","eservicecodelink","faq","job","jobactivelink","jobcontrol","joblink","joblog",
			"jobnote","jobnotification","jobpermission","jobproject","jobquote","jobreview","jobsprint","jobsprintlink","jobteam","jobteamuser",
			"maparea","mapareacontainer","phone","phonecomp","phoneconf","phoneempdefault","phoneempsubgroup","phonegraph","phonemetric",
			"plannedappt","reseller","resellerservice","sitelink","smsbilling","tasktaken","triagemetric","voicemail","webchataiassistant",
			"webchatmessage","webchatnote","webchatpref","webchatsession","webchatsurvey",
		};

		///<summary>Tables from very old Open Dental versions that databases created long ago still carry (our development databases start from a
		///21.1 seed dump that has them). No code reads them, Open Dental 25.3.48 does not have them, and they are left alone because they may hold
		///data.</summary>
		public static readonly string[] ArrayLegacyTables=new string[] {
			"anestheticdata","anestheticrecord","anesthmedsgiven","anesthmedsintake","anesthmedsinventory","anesthmedsinventoryadj",
			"anesthmedsuppliers","anesthscore","anesthvsdata","files","instructor",
		};

		private static SchemaSnapshot _reference25_3_48;
		private static SchemaSnapshot _reference26_1_70;
		private static SchemaSnapshot _reference26_2_0;
		private static readonly object _lockReference=new object();

		///<summary>The documented differences that do not count as a mismatch against the default reference (Open Dental 26.2.0).</summary>
		public static List<SchemaException> DocumentedExceptions {
			get {
				return DocumentedExceptions26_2_0;
			}
		}

		///<summary>The documented differences that do not count as a mismatch against Open Dental 26.2.0. The same as for 25.3.48: 26.2 drops no
		///table, so the HQ-only and legacy tables are still extra, and the office customization is still not Open Dental schema.</summary>
		public static List<SchemaException> DocumentedExceptions26_2_0 {
			get {
				return DocumentedExceptions25_3_48;
			}
		}

		///<summary>The documented differences that do not count as a mismatch against Open Dental 26.1.70. The same as for 25.3.48: 26.1 drops no
		///table, so the HQ-only and legacy tables are still extra, and the office customization is still not Open Dental schema.</summary>
		public static List<SchemaException> DocumentedExceptions26_1_70 {
			get {
				return DocumentedExceptions25_3_48;
			}
		}

		///<summary>The documented differences that do not count as a mismatch against Open Dental 25.3.48.</summary>
		public static List<SchemaException> DocumentedExceptions25_3_48 {
			get {
				List<SchemaException> listExceptions=new List<SchemaException>();
				//Only as an extra column and key, and only with the expected definitions.
				listExceptions.Add(new SchemaException(SchemaDifferenceKind.ExtraColumn,"patient",PortalActiveEmailColumn,
					"A patient portal's customization, not Open Dental schema (a generated column): adoption keeps it (owner decision of "
					+"2026-11-25), and fork step 2026120501 makes it the e-mail address of every chart but Non-patient, Archived and Deleted ones (owner, "
					+"2026-12-05). Allowed with exactly the "
					+"expected definition.") { ActualDefinition=PortalActiveEmailColumnDefinition });
				listExceptions.Add(new SchemaException(SchemaDifferenceKind.ExtraIndex,"patient",PortalActiveEmailIndex,
					"Unique key on the patient portal column patient._portal_active_email (each patient a different e-mail address, Non-patient, Archived and Deleted charts exempt; the "
					+"one exception to Open Dental's tables); adoption keeps it with the column. Allowed with exactly the expected definition.")
					{ ActualDefinition=PortalActiveEmailIndexDefinition });
				foreach(string table in ArrayHqOnlyTables) {
					listExceptions.Add(new SchemaException(SchemaDifferenceKind.ExtraTable,table,null,
						"Open Dental HQ-only table declared by the 24.3 code. Never part of an office database; ignored when present."));
				}
				foreach(string table in ArrayLegacyTables) {
					listExceptions.Add(new SchemaException(SchemaDifferenceKind.ExtraTable,table,null,
						"Legacy table from old Open Dental versions that some long-lived databases still carry. No code uses it; left in place."));
				}
				//This program's own tables (ForkTableSet), which Open Dental does not have. ForkTables.VerifyDatabase checks their definitions.
				listExceptions.AddRange(ForkTables.GetSchemaExceptions());
				return listExceptions;
			}
		}

		///<summary>The default reference snapshot: Open Dental 26.2.0, the schema a migrated database must have. Cached.</summary>
		public static SchemaSnapshot GetReference() {
			return GetReference26_2_0();
		}

		///<summary>The Open Dental 26.2.0 reference snapshot embedded in this assembly. Cached.</summary>
		public static SchemaSnapshot GetReference26_2_0() {
			lock(_lockReference) {
				if(_reference26_2_0==null) {
					_reference26_2_0=SchemaSnapshot.Parse(ReadReferenceDdl(ReferenceResourceName26_2_0));
				}
				return _reference26_2_0;
			}
		}

		///<summary>The Open Dental 26.1.70 reference snapshot embedded in this assembly. Cached.</summary>
		public static SchemaSnapshot GetReference26_1_70() {
			lock(_lockReference) {
				if(_reference26_1_70==null) {
					_reference26_1_70=SchemaSnapshot.Parse(ReadReferenceDdl(ReferenceResourceName26_1_70));
				}
				return _reference26_1_70;
			}
		}

		///<summary>The Open Dental 25.3.48 reference snapshot embedded in this assembly. Cached.</summary>
		public static SchemaSnapshot GetReference25_3_48() {
			lock(_lockReference) {
				if(_reference25_3_48==null) {
					_reference25_3_48=SchemaSnapshot.Parse(ReadReferenceDdl(ReferenceResourceName25_3_48));
				}
				return _reference25_3_48;
			}
		}

		///<summary>The text of the default embedded reference snapshot (Open Dental 26.2.0).</summary>
		public static string ReadReferenceDdl() {
			return ReadReferenceDdl(ReferenceResourceName);
		}

		///<summary>The text of an embedded reference snapshot, by its resource name (ReferenceResourceName26_2_0, ReferenceResourceName26_1_70 or
		///ReferenceResourceName25_3_48).</summary>
		public static string ReadReferenceDdl(string resourceName) {
			Assembly assembly=typeof(SchemaVerifier).Assembly;
			using(Stream stream=assembly.GetManifestResourceStream(resourceName)) {
				if(stream==null) {
					throw new ApplicationException("The reference schema "+resourceName+" is not embedded in "+assembly.GetName().Name+".");
				}
				using(StreamReader reader=new StreamReader(stream,Encoding.UTF8)) {
					return reader.ReadToEnd();
				}
			}
		}

		///<summary>Builds the reference snapshot from the schema-only dump of an Open Dental 25.3.48 office database (not in the repository). Removes what is
		///not Open Dental schema (patient._portal_active_email and its key) and writes the result with a header. This is how
		///Reference/OdSchema-25.3.48.sql was made; a test checks that the committed file still equals this output when the dump is available.</summary>
		public static string BuildReferenceDdlFromDump(string dumpText) {
			SchemaSnapshot snapshot=SchemaSnapshot.Parse(dumpText);
			SchemaTable tablePatient=snapshot.GetTable("patient");
			if(tablePatient!=null) {
				tablePatient.Columns.RemoveAll(x => x.Name==PortalActiveEmailColumn);
				tablePatient.Indexes.RemoveAll(x => x.Name==PortalActiveEmailIndex);
				for(int i=0;i<tablePatient.Columns.Count;i++) {
					tablePatient.Columns[i].Position=i+1;
				}
			}
			string header="Open Dental "+ReferenceVersion25_3_48+" database schema: the reference for SchemaVerifier (Open PMS - Dental fork).\n"
				+"Generated by SchemaVerifier.BuildReferenceDdlFromDump from a schema-only dump of an Open Dental "+ReferenceVersion25_3_48+" database\n"
				+"(no rows). Normalized: one CREATE TABLE per table, sorted by name, AUTO_INCREMENT values removed. Removed because it is not Open\n"
				+"Dental schema: the patient portal column patient."+PortalActiveEmailColumn+" and its key "+PortalActiveEmailIndex+".\n"
				+"Do not edit by hand; regenerate it.";
			return snapshot.ToDdl(header);
		}

		///<summary>Compares the database (default: the connected one) with the default reference, Open Dental 26.2.0, allowing the documented
		///exceptions.</summary>
		public static SchemaVerifyResult VerifyDatabase(string databaseName=null) {
			return Compare(GetReference(),SchemaSnapshot.FromDatabase(databaseName),WithBeforeStep(DocumentedExceptions,databaseName));
		}

		///<summary>The exceptions, plus the earlier definition of patient._portal_active_email when the database has not run step 2026120501.</summary>
		public static List<SchemaException> WithBeforeStep(List<SchemaException> listExceptions,string databaseName) {
			return IsPortalEmailStepApplied(databaseName) ? listExceptions : WithBeforeStep(listExceptions);
		}

		///<summary>The exceptions, plus the earlier definition of patient._portal_active_email (a database before step 2026120501).</summary>
		public static List<SchemaException> WithBeforeStep(List<SchemaException> listExceptions) {
			List<SchemaException> listWith=listExceptions.ToList();
			listWith.Add(new SchemaException(SchemaDifferenceKind.ExtraColumn,"patient",PortalActiveEmailColumn,
				"The patient portal column's definition before fork step "+PortalActiveEmailStepLevel+", which redefines it (active patients only). "
				+"Allowed only before that step.") { ActualDefinition=PortalActiveEmailColumnDefinitionBeforeStep });
			return listWith;
		}

		///<summary>Whether a difference is the one recorded exception to Open Dental's tables: the patient portal column or its unique key (an extra
		///column or key on patient; owner, 2026-12-05). Every database the steps bring up has both since step 2026120501.</summary>
		public static bool IsPortalEmailDifference(SchemaDifference difference) {
			return difference.Table=="patient" && ((difference.Kind==SchemaDifferenceKind.ExtraColumn && difference.Item==PortalActiveEmailColumn)
				|| (difference.Kind==SchemaDifferenceKind.ExtraIndex && difference.Item==PortalActiveEmailIndex));
		}

		///<summary>Whether the database's ForkMigrationsApplied holds step 2026120501. False without a preference table or the preference.</summary>
		public static bool IsPortalEmailStepApplied(string databaseName=null) {
			if(string.IsNullOrEmpty(databaseName)) {
				databaseName=Db.GetScalar("SELECT DATABASE()");
			}
			string schema="'"+POut.String(databaseName)+"'";
			if(Db.GetScalar("SELECT COUNT(*) FROM information_schema.TABLES WHERE TABLE_SCHEMA="+schema+" AND TABLE_NAME='preference'")=="0") {
				return false;
			}
			string applied=Db.GetScalar("SELECT ValueString FROM `"+databaseName.Replace("`","``")+"`.preference WHERE PrefName='ForkMigrationsApplied'");
			return (applied??"").Split(',').Any(x => x.Trim()==PortalActiveEmailStepLevel.ToString(System.Globalization.CultureInfo.InvariantCulture));
		}

		///<summary>Compares the database (default: the connected one) with the Open Dental 26.1.70 reference, allowing the documented exceptions. For
		///the result of the 25.4 and 26.1 steps alone (a database before the 26.2 step).</summary>
		public static SchemaVerifyResult VerifyDatabase26_1_70(string databaseName=null) {
			return Compare(GetReference26_1_70(),SchemaSnapshot.FromDatabase(databaseName),WithBeforeStep(DocumentedExceptions26_1_70,databaseName));
		}

		///<summary>Compares the database (default: the connected one) with the Open Dental 25.3.48 reference, allowing the documented exceptions.
		///For an office database before adoption, and for the result of the 25.3 steps alone.</summary>
		public static SchemaVerifyResult VerifyDatabase25_3_48(string databaseName=null) {
			return Compare(GetReference25_3_48(),SchemaSnapshot.FromDatabase(databaseName),WithBeforeStep(DocumentedExceptions25_3_48,databaseName));
		}

		///<summary>Compares the database (default: the connected one) with the reference of the given Open Dental schema version: 25.3.48, 26.1.70 or
		///26.2.0. Throws for a version that has no reference.</summary>
		public static SchemaVerifyResult VerifyDatabaseAs(Version versionSchema,string databaseName=null) {
			if(versionSchema==new Version(25,3,48,0)) {
				return VerifyDatabase25_3_48(databaseName);
			}
			if(versionSchema==new Version(26,1,70,0)) {
				return VerifyDatabase26_1_70(databaseName);
			}
			if(versionSchema==new Version(26,2,0,0)) {
				return VerifyDatabase(databaseName);
			}
			throw new ApplicationException("There is no reference schema to verify an Open Dental "+(versionSchema?.ToString(3)??"(unknown)")
				+" database against.");
		}

		///<summary>Lists every difference between expected and actual. A difference that matches an exception is kept in the result with the reason,
		///but does not make IsMatch false.</summary>
		public static SchemaVerifyResult Compare(SchemaSnapshot expected,SchemaSnapshot actual,IEnumerable<SchemaException> exceptions=null) {
			List<SchemaException> listExceptions=(exceptions??new List<SchemaException>()).ToList();
			SchemaVerifyResult result=new SchemaVerifyResult();
			foreach(SchemaTable tableExpected in expected.Tables) {
				SchemaTable tableActual=actual.GetTable(tableExpected.Name);
				if(tableActual==null) {
					result.Add(SchemaDifferenceKind.MissingTable,tableExpected.Name,null,"table exists","missing",listExceptions);
					continue;
				}
				CompareTables(tableExpected,tableActual,result,listExceptions);
			}
			foreach(SchemaTable tableActual in actual.Tables) {
				if(!expected.HasTable(tableActual.Name)) {
					result.Add(SchemaDifferenceKind.ExtraTable,tableActual.Name,null,"no table","table exists",listExceptions);
				}
			}
			result.CountTablesExpected=expected.Tables.Count;
			result.CountTablesActual=actual.Tables.Count;
			return result;
		}

		private static void CompareTables(SchemaTable expected,SchemaTable actual,SchemaVerifyResult result,List<SchemaException> listExceptions) {
			string table=expected.Name;
			if(!string.Equals(expected.Engine,actual.Engine,StringComparison.OrdinalIgnoreCase)) {
				result.Add(SchemaDifferenceKind.TableOptions,table,"ENGINE",expected.Engine,actual.Engine,listExceptions);
			}
			if(expected.Charset!=actual.Charset) {
				result.Add(SchemaDifferenceKind.TableOptions,table,"CHARSET",expected.Charset,actual.Charset,listExceptions);
			}
			if(expected.Collation!=actual.Collation) {
				result.Add(SchemaDifferenceKind.TableOptions,table,"COLLATE",expected.Collation,actual.Collation,listExceptions);
			}
			if(expected.OtherOptions!=actual.OtherOptions) {
				result.Add(SchemaDifferenceKind.TableOptions,table,"options",expected.OtherOptions,actual.OtherOptions,listExceptions);
			}
			//Columns
			foreach(SchemaColumn columnExpected in expected.Columns) {
				SchemaColumn columnActual=actual.GetColumn(columnExpected.Name);
				if(columnActual==null) {
					result.Add(SchemaDifferenceKind.MissingColumn,table,columnExpected.Name,columnExpected.Definition,"missing",listExceptions);
					continue;
				}
				if(columnActual.Name!=columnExpected.Name) {
					result.Add(SchemaDifferenceKind.ColumnDefinition,table,columnExpected.Name,"name "+columnExpected.Name,"name "+columnActual.Name,
						listExceptions);
				}
				if(columnActual.Definition!=columnExpected.Definition) {
					result.Add(SchemaDifferenceKind.ColumnDefinition,table,columnExpected.Name,columnExpected.Definition,columnActual.Definition,
						listExceptions);
				}
			}
			foreach(SchemaColumn columnActual in actual.Columns) {
				if(expected.GetColumn(columnActual.Name)==null) {
					result.Add(SchemaDifferenceKind.ExtraColumn,table,columnActual.Name,"no column",columnActual.Definition,listExceptions);
				}
			}
			//Column order, over the columns both sides have, so a missing or extra column is reported once and not again as an order difference.
			List<string> listOrderExpected=expected.Columns.Where(x => actual.GetColumn(x.Name)!=null).Select(x => x.Name.ToLowerInvariant()).ToList();
			List<string> listOrderActual=actual.Columns.Where(x => expected.GetColumn(x.Name)!=null).Select(x => x.Name.ToLowerInvariant()).ToList();
			if(!listOrderExpected.SequenceEqual(listOrderActual)) {
				result.Add(SchemaDifferenceKind.ColumnOrder,table,null,string.Join(",",listOrderExpected),string.Join(",",listOrderActual),
					listExceptions);
			}
			//Keys
			foreach(SchemaIndex indexExpected in expected.Indexes) {
				SchemaIndex indexActual=actual.GetIndex(indexExpected.Name);
				if(indexActual==null) {
					result.Add(SchemaDifferenceKind.MissingIndex,table,indexExpected.Name,indexExpected.Definition,"missing",listExceptions);
					continue;
				}
				if(indexActual.Name!=indexExpected.Name || indexActual.Definition!=indexExpected.Definition) {
					result.Add(SchemaDifferenceKind.IndexDefinition,table,indexExpected.Name,indexExpected.ToDdl(),indexActual.ToDdl(),listExceptions);
				}
			}
			foreach(SchemaIndex indexActual in actual.Indexes) {
				if(expected.GetIndex(indexActual.Name)==null) {
					result.Add(SchemaDifferenceKind.ExtraIndex,table,indexActual.Name,"no key",indexActual.Definition,listExceptions);
				}
			}
			string otherExpected=string.Join("\n",expected.OtherDefinitions.OrderBy(x => x,StringComparer.Ordinal));
			string otherActual=string.Join("\n",actual.OtherDefinitions.OrderBy(x => x,StringComparer.Ordinal));
			if(otherExpected!=otherActual) {
				result.Add(SchemaDifferenceKind.TableOptions,table,"constraints",otherExpected,otherActual,listExceptions);
			}
		}
	}

	public enum SchemaDifferenceKind {
		MissingTable,
		ExtraTable,
		TableOptions,
		MissingColumn,
		ExtraColumn,
		ColumnDefinition,
		ColumnOrder,
		MissingIndex,
		ExtraIndex,
		IndexDefinition,
	}

	///<summary>A documented, allowed difference. Matches differences on Table (and Item, a column or key name, when given) of the given kind, or of any
	///kind when Kind is null.</summary>
	public class SchemaException {
		public SchemaDifferenceKind? Kind;
		public string Table;
		public string Item;
		public string Reason;
		///<summary>When set, the exception matches only a difference whose Actual is exactly this (an extra column's or key's definition). Null
		///matches any.</summary>
		public string ActualDefinition;

		public SchemaException(SchemaDifferenceKind? kind,string table,string item,string reason) {
			Kind=kind;
			Table=table;
			Item=item;
			Reason=reason;
		}

		public bool Matches(SchemaDifference difference) {
			if(Kind!=null && Kind.Value!=difference.Kind) {
				return false;
			}
			if(!string.Equals(Table,difference.Table,StringComparison.OrdinalIgnoreCase)) {
				return false;
			}
			if(ActualDefinition!=null && difference.Actual!=ActualDefinition) {
				return false;
			}
			if(Item==null) {
				return true;
			}
			return string.Equals(Item,difference.Item,StringComparison.OrdinalIgnoreCase);
		}
	}

	///<summary>One difference between the expected and the actual schema.</summary>
	public class SchemaDifference {
		public SchemaDifferenceKind Kind;
		public string Table;
		///<summary>Column or key name, or the table option. Null for table-level differences.</summary>
		public string Item;
		public string Expected;
		public string Actual;
		///<summary>Set when a documented exception allows this difference.</summary>
		public string ExceptionReason;

		public bool IsExcepted {
			get {
				return ExceptionReason!=null;
			}
		}

		public override string ToString() {
			string text=Kind+" "+Table+(Item==null ? "" : "."+Item)+": expected ["+Expected+"], actual ["+Actual+"]";
			if(IsExcepted) {
				text+=" (allowed: "+ExceptionReason+")";
			}
			return text;
		}
	}

	///<summary>The outcome of SchemaVerifier.Compare.</summary>
	public class SchemaVerifyResult {
		public List<SchemaDifference> ListDifferences=new List<SchemaDifference>();
		public int CountTablesExpected;
		public int CountTablesActual;

		///<summary>True when every difference is a documented exception.</summary>
		public bool IsMatch {
			get {
				return ListDifferences.All(x => x.IsExcepted);
			}
		}

		public List<SchemaDifference> ListMismatches {
			get {
				return ListDifferences.Where(x => !x.IsExcepted).ToList();
			}
		}

		public List<SchemaDifference> ListAllowed {
			get {
				return ListDifferences.Where(x => x.IsExcepted).ToList();
			}
		}

		internal void Add(SchemaDifferenceKind kind,string table,string item,string expected,string actual,List<SchemaException> listExceptions) {
			SchemaDifference difference=new SchemaDifference {
				Kind=kind,
				Table=table,
				Item=item,
				Expected=expected,
				Actual=actual,
			};
			SchemaException exception=listExceptions.FirstOrDefault(x => x.Matches(difference));
			if(exception!=null) {
				difference.ExceptionReason=exception.Reason;
			}
			ListDifferences.Add(difference);
		}

		///<summary>A readable report: mismatches first, then allowed differences.</summary>
		public string GetReport() {
			StringBuilder stringBuilder=new StringBuilder();
			List<SchemaDifference> listMismatches=ListMismatches;
			stringBuilder.AppendLine(IsMatch ? "Schema matches." : "Schema does not match: "+listMismatches.Count+" difference(s).");
			foreach(SchemaDifference difference in listMismatches) {
				stringBuilder.AppendLine("  "+difference.ToString());
			}
			List<SchemaDifference> listAllowed=ListAllowed;
			if(listAllowed.Count>0) {
				stringBuilder.AppendLine("Allowed differences: "+listAllowed.Count);
				foreach(SchemaDifference difference in listAllowed) {
					stringBuilder.AppendLine("  "+difference.ToString());
				}
			}
			return stringBuilder.ToString();
		}
	}
}
