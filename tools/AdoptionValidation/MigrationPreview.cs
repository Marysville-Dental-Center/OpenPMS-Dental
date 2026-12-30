// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.ForkMigrations;
using OpenPmsDentalBusiness.ForkMigrations.Features;
using OpenPmsDentalBusiness.ForkMigrations.FeatureSteps;
using SyntheticData.Infrastructure;
using Db=SyntheticData.Infrastructure.Db;

namespace AdoptionValidation {
	///<summary>What the fork migration that Adoption.Run runs will change in the rows of an Open Dental 25.3.48 database, worked out before adoption
	///and read-only ("AdoptionValidation migration-preview", runbook step 0.2). On such a database the 25.3 schema steps find nothing to change, and
	///the 25.3 seed and XConnect steps run only on a database from 24.3. These steps change it:
	///- the report rows step (ReportRows25_3Step) renames the displayreport row of Production by Procedure, Procedures (individual) or Insurance
	///  Pending Supplementals that Open Dental wrote under an internal name this program does not know. The plan is ReportRows25_3.PlanRenames, the
	///  matching the step itself uses;
	///- the Open Dental 25.4 and 26.1 steps bring the schema to 26.1.70 (the schema verifier then confirms the exact match), insert their
	///  preferences and split the blockout permission (Migration26_1Plan);
	///- the DXC Patient Credit Score step (DxcCreditScoreRemovedStep, B-SHELL) disables that discontinued program link and deletes its toolbar
	///  buttons, on every database (DxcCreditScorePlan); the Trojan Express Collect step (TrojanExpressCollectRemovedStep, P262-LINKS) does the same
	///  for that discontinued link (TrojanExpressCollectPlan);
	///- the program property description step (ProgramPropertyDescRenameStep, UI-BRAND-2) renames Dental Studio's and Podium's property
	///  descriptions that named Open Dental, PropertyDesc only (ProgramPropertyDescPlan);
	///- the UDS+ report row step (ReportRowUdsPlusStep, M2-UDS) adds the row of the 25.4 UDS+ report after the FQHC Dental Sealant Measure, moves the
	///  later Public Health rows down one place and copies the sealant measure's report permissions to it (UdsPlusRowPlan);
	///- the Insurance History step (InsHistCodeGroupsStep, M2-HIST) marks the code groups of the InsHist*Codes preferences Show In History, adds
	///  their codes and creates a group for a category without one (InsHistCodeGroupPlan);
	///- the Image Adjust Presets grant step (ImageAdjustPresetGrantStep) gives every user group with Setup that permission, the rows it lacks
	///  (ImageAdjustGrantPlan). The Imaging adjust tables are created empty.
	///- the routine maintenance grant step (MaintPermissionGrantStep) gives every user group with Security Admin Maintenance Setup and Maintenance
	///  Record Completion, the rows it lacks (MaintenanceGrantPlan). The routine maintenance tables are created empty.
	///- the OpenPMS API permission grant step (the SQL step 2026112801, API-PERMS) gives CommContacts to every user group with Commlog Create or
	///  Commlog Edit, WorkflowSetup to every user group with eServices Setup and AnalyticsDrillDown to every user group with User Query, the rows
	///  they lack (ApiPermissionGrantPlan); step 2026120520 gives CallRecordingListen to every user group with Security Admin, step 2026120701
	///  PatientServicesSetup to every user group with Setup and step 2026122701 EmailMessageDelete to every user group, the rows they lack (the same plan).
	///- the OpenPMS API clearinghouse step (the SQL step 2026121401, CH-API follow-up) adds the clearinghouse "OpenPMS API" where there is none
	///  and makes it the dental and eligibility default (OpenPmsApiClearinghousePlan).
	///- the audit trail step (the SQL step 2026122220, AUDIT-SSN) removes the Social Security numbers that importing a form wrote into audit trail
	///  entries, and deletes those entries' old hashes (AuditSsnPlan; counts only).
	///- the card token step (the SQL step 2026122310, ANS-LEDGER) removes saved cards' tokens from audit trail entries, with those entries' old hashes, and
	///  the whole card from the notes of X-Web answers, and a deleted card's token from their Alias (CardTokenPlan; counts only).
	///- the step for card data in stored notes (the SQL step 2026122420, MA-ROUTE-LEDGER) removes saved cards' tokens and masks whole card numbers in the notes of payments, insurance payments and
	///  saved cards, and in the audit trail entries of saved cards, with those entries' old hashes (CardNotePlan; counts only);
	///- the step for settings of clinics that were stored without a clinic (the SQL step 2026122510) deletes those clinicpref rows and names each in the audit trail (ClinicSettingPlan).
	///adopt's row check (AdoptionRowCheck) holds the adopted copy to the same plans, made from the original. Two lines are about settings
	///(docs/port-notes/SWMAP.md): the settings this program reads under Open Dental's own names, with what it will show (adoption keeps those rows
	///as they are; runbook step 7.1 checks them), and the rows of release v0.0 the settings step (OdSettingNamesStep) would move, which an Open
	///Dental 25.3.48 database never has. The last line lists the program rows that name a plug-in DLL, which adoption does not change but which stop
	///loading in this program (GetPluginLine). Reads the displayreport table, the preferences, grouppermission, whether claimpayment notes are NULL,
	///program, toolbutitem, codegroup and the procedure codes. One line counts the grants of reserved Open Dental HQ permissions, which adoption keeps
	///and the program ignores (HQPERMS; GetReservedGrantsLine).</summary>
	public static class MigrationPreview {
		public class Result {
			public string Database;
			public string DataBaseVersion;
			public string ProgramVersion;
			///<summary>What Adoption.Preflight will say of the version preferences (and, for a pair on ForkVersions.ListAdoptableLabels such as
			///25.3.47.0 with 25.3.54.0, of the schema, when Run was given the schema verifier). Null for a database with an adoption record.</summary>
			public AdoptionPreflight PreflightVersions;
			///<summary>True when the database comes from 24.3: then the steps also convert the schema and add rows, which this preview does not list.
			///</summary>
			public bool IsFrom24_3;
			public int CountRows;
			///<summary>The patient portal column patient._portal_active_email and its unique key portal_active_email_uniq, as the database has them (null when it
			///has none). Adoption keeps both (owner decision of 2026-11-25).</summary>
			public string PortalEmailColumnDefinition;
			public string PortalEmailIndexDefinition;
			///<summary>The charts whose e-mail address another chart has too. Adoption does not begin while there are any.</summary>
			public List<long> ListPatNumsSharedEmail=new List<long>();
			public List<ReportRows25_3.ReportTargetPlan> ListPlans=new List<ReportRows25_3.ReportTargetPlan>();
			///<summary>What the Open Dental 25.4 and 26.1 steps change.</summary>
			public Migration26_1Plan.Plan Plan26_1=new Migration26_1Plan.Plan();
			///<summary>What the DXC Patient Credit Score step changes.</summary>
			public DxcCreditScorePlan.Plan PlanDxc=new DxcCreditScorePlan.Plan();
			///<summary>What the Trojan Express Collect step changes.</summary>
			public TrojanExpressCollectPlan.Plan PlanTrojan=new TrojanExpressCollectPlan.Plan();
			///<summary>What the program property description step changes.</summary>
			public ProgramPropertyDescPlan.Plan PlanPropertyDescs=new ProgramPropertyDescPlan.Plan();
			///<summary>What the OpenPMS API clearinghouse step changes.</summary>
			public OpenPmsApiClearinghousePlan.Plan PlanApiClearinghouse=new OpenPmsApiClearinghousePlan.Plan();
			///<summary>What the audit trail's Social Security number step changes.</summary>
			public AuditSsnPlan.Plan PlanAuditSsn=new AuditSsnPlan.Plan();
			///<summary>What the card token step changes.</summary>
			public CardTokenPlan.Plan PlanCardToken=new CardTokenPlan.Plan();
			///<summary>What the step for card data in stored notes changes.</summary>
			public CardNotePlan.Plan PlanCardNote=new CardNotePlan.Plan();
			///<summary>What the step for settings of clinics stored without a clinic changes.</summary>
			public ClinicSettingPlan.Plan PlanClinicSetting=new ClinicSettingPlan.Plan();
			///<summary>What the UDS+ report row step changes.</summary>
			public UdsPlusRowPlan.Plan PlanUdsPlus=new UdsPlusRowPlan.Plan();
			///<summary>What the Insurance History step changes.</summary>
			public InsHistCodeGroupPlan.Plan PlanInsHist=new InsHistCodeGroupPlan.Plan();
			///<summary>What the routine maintenance grant step changes.</summary>
			public MaintenanceGrantPlan.Plan PlanMaintGrants=new MaintenanceGrantPlan.Plan();
			///<summary>What the Image Adjust Presets grant step changes.</summary>
			public ImageAdjustGrantPlan.Plan PlanImageAdjustGrants=new ImageAdjustGrantPlan.Plan();
			///<summary>What the OpenPMS API permission grant step changes.</summary>
			public ApiPermissionGrantPlan.Plan PlanApiPermGrants=new ApiPermissionGrantPlan.Plan();
			///<summary>What the inventory tracking steps change (the opening balance rows of the new stock ledger).</summary>
			public InventoryPlan.Plan PlanInventory=new InventoryPlan.Plan();
			///<summary>The program rows that name a plug-in DLL (PluginDllName), in ProgramNum order. Adoption changes none of them; it is listed so
			///that an office sees, before it switches, which plug-ins will stop loading.</summary>
			public List<PluginRow> ListPluginRows=new List<PluginRow>();
			///<summary>The settings this program reads under Open Dental's own names, one line each (OdSettingNames.DescribeReads).</summary>
			public List<string> ListSettingReads=new List<string>();
			///<summary>The release v0.0 setting rows the settings step moves (OdSettingNames.Plan). Empty on an Open Dental 25.3.48 database.</summary>
			public List<OdSettingRowChange> ListSettingMoves=new List<OdSettingRowChange>();
			///<summary>The grouppermission rows of reserved Open Dental HQ permissions (GroupPermissions.IsReserved; HQPERMS), counted per PermType in
			///PermType order. Adoption keeps them as they are; the program ignores them.</summary>
			public List<ReservedGrantCount> ListReservedGrants=new List<ReservedGrantCount>();

			///<summary>The plans that rename a row.</summary>
			public List<ReportRows25_3.ReportTargetPlan> ListRenames {
				get { return ListPlans.Where(x => x.RowRenamed!=null).ToList(); }
			}

			///<summary>What the command prints.</summary>
			public List<string> Lines() {
				List<string> listLines=new List<string>();
				listLines.Add("Fork migration preview of "+Database+" (DataBaseVersion "+(DataBaseVersion??"missing")+", ProgramVersion "
					+(ProgramVersion??"missing")+"): "+CountRows+" displayreport rows read. Step "+StepReportRows+" (report rows) on the reports this program "
					+"names itself:");
				if(PreflightVersions!=null) {
					listLines.Insert(0,"Versions: "+(PreflightVersions.CanAdopt ? "adoptable. " : (PreflightVersions.IsSchemaCheckPending ? "" : "NOT adoptable. "))
						+PreflightVersions.Message);
				}
				foreach(ReportRows25_3.ReportTargetPlan plan in ListPlans) {
					listLines.Add("  "+plan.Describe());
				}
				List<ReportRows25_3.ReportTargetPlan> listRenames=ListRenames;
				if(listRenames.Count==0) {
					listLines.Add("Adoption's fork migration will rename no displayreport row.");
				}
				else {
					listLines.Add("Adoption's fork migration will rename "+listRenames.Count+" displayreport row(s), changing only their InternalName: "
						+string.Join("; ",listRenames.Select(x => x.RowRenamed.InternalName+" to "+x.Target.InternalName+" (DisplayReportNum "+x.RowRenamed.DisplayReportNum+")"))
						+". Write them on the checklist (runbook step 0.2); adopt's row check must show exactly these (step 4).");
				}
				if(IsFrom24_3) {
					listLines.Add("This database comes from 24.3: the fork migration also converts the schema to 25.3.48 and adds rows and permissions, which this "
						+"preview does not list. The office runbook adopts only an Open Dental 25.3.48 database.");
				}
				else {
					listLines.Add("The Open Dental 24.4 to 25.3 steps change no row of an Open Dental 25.3.48 database: their schema steps find the 25.3.48 "
						+"schema, and their seed and XConnect steps run only on a database from 24.3.");
				}
				listLines.Add(GetPortalEmailLine(PortalEmailColumnDefinition,PortalEmailIndexDefinition));
				listLines.Add(GetSharedEmailLine(ListPatNumsSharedEmail));
				listLines.AddRange(Plan26_1.Lines());
				listLines.AddRange(PlanDxc.Lines());
				listLines.AddRange(PlanUdsPlus.Lines());
				listLines.AddRange(PlanInsHist.Lines());
				listLines.AddRange(PlanMaintGrants.Lines());
				listLines.AddRange(PlanImageAdjustGrants.Lines());
				listLines.AddRange(PlanApiPermGrants.Lines());
				listLines.AddRange(PlanInventory.Lines());
				listLines.Add(GetSettingsReadLine(ListSettingReads));
				listLines.Add(GetSettingsMoveLine(ListSettingMoves));
				listLines.AddRange(PlanTrojan.Lines());
				listLines.AddRange(PlanPropertyDescs.Lines());
				listLines.AddRange(PlanApiClearinghouse.Lines());
				listLines.AddRange(PlanAuditSsn.Lines());
				listLines.AddRange(PlanCardToken.Lines());
				listLines.AddRange(PlanCardNote.Lines());
				listLines.AddRange(PlanClinicSetting.Lines());
				listLines.Add(GetReservedGrantsLine(ListReservedGrants));
				listLines.Add(GetPluginLine(ListPluginRows));
				return listLines;
			}
		}

		///<summary>The preview's line about the settings Open Dental 24.4 to 25.3 added that this program reads under Open Dental's own names
		///(docs/port-notes/SWMAP.md): each with what this program will show and the stored rows. Adoption changes none of these rows.</summary>
		public static string GetSettingsReadLine(List<string> listSettingReads) {
			return "Settings read under Open Dental's names (adoption keeps these rows as they are; write the values on the checklist, runbook step 0.2, "
				+"and compare them in step 7.1): "+string.Join("; ",listSettingReads)+".";
		}

		///<summary>The preview's line about the release v0.0 setting rows the settings step moves to Open Dental's names. An Open Dental 25.3.48
		///database has none.</summary>
		public static string GetSettingsMoveLine(List<OdSettingRowChange> listSettingMoves) {
			if(listSettingMoves.Count==0) {
				return "Step "+StepSettings+" (settings under Open Dental's names) changes no preference row: the database has no setting row of release v0.0.";
			}
			return "Step "+StepSettings+" (settings under Open Dental's names) moves release v0.0 setting rows, "+listSettingMoves.Count+" change(s): "
				+string.Join("; ",listSettingMoves.Select(x => x.Describe()))+". The office runbook adopts only an Open Dental 25.3.48 database, which has none.";
		}

		///<summary>The level of the settings step, for messages.</summary>
		public static long StepSettings {
			get { return new OdSettingNamesStep().Level; }
		}

		///<summary>Every preference value of the database by name (the first row by PrefNum when a name is there twice, as MariaDB compares names:
		///case ignored), read with plain SQL. Empty when there is no preference table.</summary>
		public static Dictionary<string,string> ReadPrefValues(Db db,string database) {
			LocalOnly.EnsureSafeIdentifier(database);
			Dictionary<string,string> dictValues=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
			if(db.ScalarLong("SELECT COUNT(*) FROM information_schema.TABLES WHERE TABLE_SCHEMA="+SqlLiteral.Quote(database)+" AND TABLE_NAME='preference'")==0) {
				return dictValues;
			}
			foreach(object[] row in db.Rows("SELECT PrefName,ValueString FROM `"+database+"`.preference ORDER BY PrefNum")) {
				string prefName=Convert.ToString(row[0],CultureInfo.InvariantCulture)??"";
				if(!dictValues.ContainsKey(prefName)) {
					dictValues[prefName]=Convert.ToString(row[1],CultureInfo.InvariantCulture)??"";
				}
			}
			return dictValues;
		}

		///<summary>A program row that names a plug-in DLL.</summary>
		public class PluginRow {
			public long ProgramNum;
			public string ProgName;
			public bool IsEnabled;
			public string PluginDllName;
		}

		///<summary>The grants of one reserved permission.</summary>
		public class ReservedGrantCount {
			public int PermType;
			public int CountRows;
		}

		///<summary>The preview's line about the grants of reserved Open Dental HQ permissions (HQPERMS, docs/specs/reserved-hq-permissions.md): adoption
		///keeps the rows, and the program ignores them (every check of such a permission is refused, and it cannot be granted).</summary>
		public static string GetReservedGrantsLine(List<ReservedGrantCount> listReservedGrants) {
			if(listReservedGrants.Count==0) {
				return "grouppermission: no grant of a reserved Open Dental HQ permission.";
			}
			return "grouppermission: "+listReservedGrants.Sum(x => x.CountRows)+" grant(s) of reserved Open Dental HQ permissions, kept as they are and "
				+"ignored by the program (never granted, every check refused): "
				+string.Join(", ",listReservedGrants.Select(x => ((EnumPermType)x.PermType)+" ("+x.PermType.ToString(CultureInfo.InvariantCulture)+") x "
				+x.CountRows.ToString(CultureInfo.InvariantCulture)))+".";
		}

		///<summary>The grouppermission rows per PermType for the reserved values, read with plain SQL. Empty when there is no such table.</summary>
		public static List<ReservedGrantCount> ReadReservedGrants(Db db,string database,bool isFromBefore25_4) {
			LocalOnly.EnsureSafeIdentifier(database);
			if(!Migration26_1Plan.HasTable(db,database,"grouppermission")) {
				return new List<ReservedGrantCount>();
			}
			List<(int permType,int countRows)> listCounts=db.Rows("SELECT PermType,COUNT(*) FROM `"+database+"`.grouppermission GROUP BY PermType")
				.Select(x => (Convert.ToInt32(x[0],CultureInfo.InvariantCulture),Convert.ToInt32(x[1],CultureInfo.InvariantCulture))).ToList();
			return ToReservedGrants(listCounts,isFromBefore25_4);
		}

		///<summary>The reserved values among the rows per stored PermType. On a database from before 25.4 (isFromBefore25_4), 272 is Open Dental 25.3's
		///PhoneExtension, which Seed26_1 moves to 274 (reserved), not 25.4's BlockoutAdd; it is counted under PhoneExtension.</summary>
		public static List<ReservedGrantCount> ToReservedGrants(List<(int permType,int countRows)> listCounts,bool isFromBefore25_4) {
			return listCounts
				.Select(x => (permType: isFromBefore25_4 && x.permType==OpenPmsDentalBusiness.ForkMigrations.Seeds26_1.Seed26_1.PERM_PHONE_EXTENSION_25_3 ? (int)EnumPermType.PhoneExtension : x.permType,x.countRows))
				.Where(x => Enum.IsDefined(typeof(EnumPermType),x.permType) && GroupPermissions.IsReserved((EnumPermType)x.permType))
				.GroupBy(x => x.permType)
				.Select(x => new ReservedGrantCount { PermType=x.Key,CountRows=x.Sum(y => y.countRows) })
				.OrderBy(x => x.PermType)
				.ToList();
		}

		///<summary>The preview's one line about plug-ins: the program rows that name a PluginDllName. Plug-ins built against Open Dental's assemblies
		///(its exe and business layer dll) do not load in this program, whose assemblies and namespaces have other names (owner decision);
		///the program skips them without a message. Adoption changes none of these rows.</summary>
		public static string GetPluginLine(List<PluginRow> listPluginRows) {
			if(listPluginRows.Count==0) {
				return "Plug-ins: no program row names a plug-in DLL (PluginDllName), so no plug-in stops loading.";
			}
			return "Plug-ins: "+listPluginRows.Count+" program row(s) name a plug-in DLL (PluginDllName); a plug-in built for Open Dental does not load in "
				+"this program (adoption changes none of these rows): "
				+string.Join("; ",listPluginRows.Select(x => x.ProgName+" (ProgramNum "+x.ProgramNum+", "+(x.IsEnabled ? "enabled" : "disabled")+", "
				+x.PluginDllName+")"))+".";
		}

		///<summary>Every program row with a PluginDllName, read with plain SQL in ProgramNum order. Empty when there is no program table or column.
		///</summary>
		public static List<PluginRow> ReadPluginRows(Db db,string database) {
			LocalOnly.EnsureSafeIdentifier(database);
			bool hasColumn=db.ScalarLong("SELECT COUNT(*) FROM information_schema.COLUMNS WHERE TABLE_SCHEMA="+SqlLiteral.Quote(database)
				+" AND TABLE_NAME='program' AND COLUMN_NAME='PluginDllName'")>0;
			if(!hasColumn) {
				return new List<PluginRow>();
			}
			return db.Rows("SELECT ProgramNum,ProgName,Enabled,PluginDllName FROM `"+database+"`.program "
				+"WHERE COALESCE(TRIM(PluginDllName),'')<>'' ORDER BY ProgramNum")
				.Select(x => new PluginRow {
					ProgramNum=Convert.ToInt64(x[0],CultureInfo.InvariantCulture),
					ProgName=Convert.ToString(x[1],CultureInfo.InvariantCulture)??"",
					IsEnabled=Convert.ToInt64(x[2],CultureInfo.InvariantCulture)!=0,
					PluginDllName=Convert.ToString(x[3],CultureInfo.InvariantCulture)??"",
				}).ToList();
		}

		///<summary>The preview's line about the patient portal column patient._portal_active_email and its key: adoption keeps them as they are (owner decision of
		///2026-11-25); the schema check after adoption allows them only with the expected definitions.</summary>
		public static string GetPortalEmailLine(string definitionColumn,string definitionIndex) {
			if(definitionColumn==null && definitionIndex==null) {
				return "patient."+SchemaVerifier.PortalActiveEmailColumn+": not present; adoption adds nothing.";
			}
			bool isOffice=(definitionColumn==SchemaVerifier.PortalActiveEmailColumnDefinition
				|| definitionColumn==SchemaVerifier.PortalActiveEmailColumnDefinitionBeforeStep)
				&& definitionIndex==SchemaVerifier.PortalActiveEmailIndexDefinition;
			return "patient."+SchemaVerifier.PortalActiveEmailColumn+" and its unique key "+SchemaVerifier.PortalActiveEmailIndex
				+": adoption keeps them as they are, and fork step "+SchemaVerifier.PortalActiveEmailStepLevel+" makes the column the e-mail address of "
				+"every chart but Non-patient, Archived and Deleted ones (each a different one; the step waits while two of them share one). "
				+(isOffice ? "They have an expected definition, which the schema check allows."
				: "They differ from the expected definitions (column "+(definitionColumn??"missing")+"; key "+(definitionIndex??"missing")
				+"), so the schema check after adoption will fail. Stop and ask before adopting.");
		}

		///<summary>The preview's line about charts that share an e-mail address, which has to be corrected in Open Dental before the day (runbook step 0.2.1).</summary>
		public static string GetSharedEmailLine(List<long> listPatNums) {
			if(listPatNums.Count==0) {
				return "E-mail addresses: no two patients share one.";
			}
			return "E-mail addresses: "+listPatNums.Count+" patient(s) have an address that another patient has too (PatNum "+string.Join(", ",listPatNums.Take(200))+(listPatNums.Count>200 ? ", ..." : "")
				+"). Adoption does not begin until each has a different one, or none: correct them in Open Dental before the day (runbook step 0.2.1).";
		}

		///<summary>The charts that keep fork step 2026120501 from running, as its own check has them: every status but Non-patient, Archived and Deleted. Only reads. Empty without a patient table.</summary>
		public static List<long> ReadSharedEmails(Db db,string database) {
			LocalOnly.EnsureSafeIdentifier(database);
			if(db.ScalarLong("SELECT COUNT(*) FROM information_schema.TABLES WHERE TABLE_SCHEMA="+SqlLiteral.Quote(database)+" AND TABLE_NAME='patient'")==0) {
				return new List<long>();
			}
			string patient="`"+database+"`.patient";
			return db.Rows("SELECT p.PatNum FROM "+patient+" p INNER JOIN (SELECT Email FROM "+patient+" WHERE Email<>'' AND PatStatus NOT IN (1,3,4) GROUP BY Email HAVING COUNT(*)>1) d ON p.Email=d.Email "
				+"WHERE p.PatStatus NOT IN (1,3,4) ORDER BY p.PatNum").Select(x => Convert.ToInt64(x[0],CultureInfo.InvariantCulture)).ToList();
		}

		///<summary>The level of the report rows step, for messages.</summary>
		public static long StepReportRows {
			get { return new ReportRows25_3Step().Level; }
		}

		///<summary>verifySchema, given the database name and the schema version of the labels, compares it with that version's reference
		///(SchemaVerifier.VerifyDatabaseAs over a business layer connection to the same server). It is called only for a pair on
		///ForkVersions.ListAdoptableLabels or ListAdoptableLines; without it the preview says the schema has not been checked.</summary>
		public static Result Run(Db db,string database,Func<string,Version,SchemaVerifyResult> verifySchema=null) {
			LocalOnly.EnsureSafeIdentifier(database);
			if(!db.DatabaseExists(database)) {
				throw new RefusedException("Database "+database+" does not exist on this server.");
			}
			Result result=new Result { Database=database };
			ForkDbState state=HeadlessAdoption.ReadState(db,database);
			result.DataBaseVersion=state.DataBaseVersion;
			result.ProgramVersion=state.ProgramVersion;
			if(state.ForkAdoptedFrom==null && !state.IsForkMarked) {
				result.PreflightVersions=Adoption.Preflight(state);
				if(result.PreflightVersions.IsSchemaCheckPending && verifySchema!=null) {
					result.PreflightVersions=Adoption.Preflight(state,verifySchema(database,result.PreflightVersions.Labels.SchemaVersion));
				}
			}
			result.IsFrom24_3=state.ForkAdoptedFrom==null && Seed25_3.IsVersionFrom24_3(state.DataBaseVersion);
			List<ReportRows25_3.DisplayReportRow> listRows=ReadRows(db,database);
			result.CountRows=listRows.Count;
			ReadPortalEmail(db,database,out result.PortalEmailColumnDefinition,out result.PortalEmailIndexDefinition);
			result.ListPatNumsSharedEmail=ReadSharedEmails(db,database);
			result.ListPlans=ReportRows25_3.PlanRenames(listRows);
			result.Plan26_1=Migration26_1Plan.Make(db,database);
			result.PlanDxc=DxcCreditScorePlan.Make(db,database);
			result.PlanUdsPlus=UdsPlusRowPlan.Make(db,database,listRows,result.ListPlans,result.Plan26_1.IsFromBefore25_4);
			result.PlanInsHist=InsHistCodeGroupPlan.Make(db,database,result.Plan26_1.IsFromBefore25_4);
			result.PlanMaintGrants=MaintenanceGrantPlan.Make(db,database);
			result.PlanImageAdjustGrants=ImageAdjustGrantPlan.Make(db,database);
			result.PlanApiPermGrants=ApiPermissionGrantPlan.Make(db,database);
			result.PlanInventory=InventoryPlan.Make(db,database);
			Dictionary<string,string> dictPrefValues=ReadPrefValues(db,database);
			Func<string,string> funcGetRaw=x => dictPrefValues.TryGetValue(x,out string value) ? value : null;
			result.ListSettingReads=OdSettingNames.DescribeReads(funcGetRaw);
			result.ListSettingMoves=OdSettingNames.Plan(funcGetRaw);
			result.PlanTrojan=TrojanExpressCollectPlan.Make(db,database);
			result.PlanPropertyDescs=ProgramPropertyDescPlan.Make(db,database);
			result.PlanApiClearinghouse=OpenPmsApiClearinghousePlan.Make(db,database);
			result.PlanAuditSsn=AuditSsnPlan.Make(db,database);
			result.PlanCardToken=CardTokenPlan.Make(db,database);
			result.PlanCardNote=CardNotePlan.Make(db,database);
			result.PlanClinicSetting=ClinicSettingPlan.Make(db,database);
			result.ListReservedGrants=ReadReservedGrants(db,database,result.Plan26_1.IsFromBefore25_4);
			result.ListPluginRows=ReadPluginRows(db,database);
			return result;
		}

		///<summary>Every displayreport row of the database, read with plain SQL in the order the step reads them. Empty when there is no such table.
		///</summary>
		public static List<ReportRows25_3.DisplayReportRow> ReadRows(Db db,string database) {
			LocalOnly.EnsureSafeIdentifier(database);
			if(!HasTable(db,database)) {
				return new List<ReportRows25_3.DisplayReportRow>();
			}
			return db.Rows("SELECT DisplayReportNum,InternalName,ItemOrder,Description,Category,IsHidden FROM `"+database+"`.displayreport "
				+"ORDER BY Category,ItemOrder,DisplayReportNum")
				.Select(x => new ReportRows25_3.DisplayReportRow {
					DisplayReportNum=Convert.ToInt64(x[0],CultureInfo.InvariantCulture),
					InternalName=Convert.ToString(x[1],CultureInfo.InvariantCulture)??"",
					ItemOrder=Convert.ToInt32(x[2],CultureInfo.InvariantCulture),
					Description=Convert.ToString(x[3],CultureInfo.InvariantCulture)??"",
					Category=(DisplayReportCategory)Convert.ToInt32(x[4],CultureInfo.InvariantCulture),
					IsHidden=Convert.ToInt32(x[5],CultureInfo.InvariantCulture)!=0,
				}).ToList();
		}

		///<summary>The definitions of patient._portal_active_email and its key as SchemaSnapshot prints them (from SHOW CREATE TABLE), or null.
		///</summary>
		public static void ReadPortalEmail(Db db,string database,out string definitionColumn,out string definitionIndex) {
			LocalOnly.EnsureSafeIdentifier(database);
			definitionColumn=null;
			definitionIndex=null;
			if(db.ScalarLong("SELECT COUNT(*) FROM information_schema.TABLES WHERE TABLE_SCHEMA="+SqlLiteral.Quote(database)+" AND TABLE_NAME='patient'")==0) {
				return;
			}
			object[] row=db.Rows("SHOW CREATE TABLE `"+database+"`.patient").FirstOrDefault();
			if(row==null) {
				return;
			}
			SchemaTable table=SchemaSnapshot.Parse(Convert.ToString(row[1],CultureInfo.InvariantCulture)).GetTable("patient");
			definitionColumn=table?.GetColumn(SchemaVerifier.PortalActiveEmailColumn)?.Definition;
			definitionIndex=table?.GetIndex(SchemaVerifier.PortalActiveEmailIndex)?.Definition;
		}

		public static bool HasTable(Db db,string database) {
			return db.ScalarLong("SELECT COUNT(*) FROM information_schema.TABLES WHERE TABLE_SCHEMA="+SqlLiteral.Quote(database)+" AND TABLE_NAME='displayreport'")>0;
		}
	}
}
