// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.ForkMigrations;
using OpenPmsDentalBusiness.ForkMigrations.Features;
using OpenPmsDentalBusiness.ForkMigrations.FeatureSteps;
using OpenPmsDentalBusiness.ForkMigrations.Seeds26_1;
using SyntheticData.Infrastructure;
using Db=SyntheticData.Infrastructure.Db;

namespace AdoptionValidation {
	///<summary>Checks, row by row against the original it was copied from, the tables and columns where the report comparison
	///(allowed-differences.adoption.json) can only allow whole-table or whole-column changes: preference, documentmisc, securitylog,
	///displayreport, grouppermission, codegroup, toolbutitem, securityloghash and updatehistory, program (whose Enabled column the DXC Patient Credit
	///Score step changes), the columns whose values the Open Dental 25.4 and 26.1 steps change, and the tables and columns those steps add. Adoption
	///may only:
	///- preference: add its markers and the fork migration's, add the 25.4 and 26.1 preferences the original lacks with their defaults (what
	///  migration-preview lists), set DataBaseVersion and ProgramVersion to the sentinel, and blank preferences that held an address of Open Dental's
	///  servers; no other row may change, and no row may go;
	///- documentmisc: delete Open Dental's UpdateFiles and UpdateFilesSegment rows, and nothing else;
	///- securitylog: add adoption's entry, and one for each note that step 2026122420 could not read; an existing entry of an imported form that holds a Social Security number has exactly the text fork step
	///  2026122220 makes of the original's (AuditSsnPlan), and one of a credit card that holds a card token exactly the text step 2026122310 makes of it
	///  (CardTokenPlan), and one of a saved card that holds a whole card number exactly the text step 2026122420 makes of it (CardNotePlan), their other columns as they were; no other row may
	///  change, and none may go;
	///- payment, creditcard and payconnectresponseweb: only the notes and receipts that hold a card's token or a whole card number change, to what step 2026122420 makes of them (CardNotePlan);
	///- xwebresponse: only the note (PayNote) and the token (Alias) of the X-Web answers that deleted a card change, to what step 2026122310 makes of them (CardTokenPlan), and the notes with a whole card number, to what step
	///  2026122420 makes of them (CardNotePlan);
	///- securityloghash: exactly the hashes of those entries are gone; no other row may change, be added or go (the program no longer writes the
	///  security log's hash, SECLOGHASH);
	///- displayreport: rename the rows that the fork migration's report rows step renames (ReportRows25_3.PlanRenames on the original's rows, what
	///  migration-preview lists), InternalName only and only to this program's name for that report; and what the UDS+ report row step plans
	///  (UdsPlusRowPlan): add the UDS+ row with the planned values and move the later Public Health rows down one place (ItemOrder only), or rename
	///  the one row under another name with a UDS+ description (InternalName only); no other row or column may change, no other row may be added, and
	///  no row may go;
	///- grouppermission: the 25.4 blockout permission split that migration-preview lists (Migration26_1Plan): the Open Dental 25.3 PhoneExtension
	///  grants move from 272 to 274 (PermType only), and each planned BlockoutAdd and BlockoutDelete grant is added as a copy of its Blockouts grant;
	///  and the UDS+ step's report permissions: one Reports grant for the added row (FKey its DisplayReportNum, no date limit) per planned user group;
	///  no other row may change, be added or go, and no grant of the program's own permissions (PermType 10000 and up) may be left there;
	///- forkgrouppermission, the program's permission grants (FORK-ROWS; a table of this program, ForkPermissionTables), the second table of this
	///  program adoption writes rows into: exactly the rows the program's grant steps plan, which step 2026121241 moves there out of grouppermission:
	///  the Image Adjust Presets grant step's rows (ImageAdjustGrantPlan), the routine maintenance grant step's rows (MaintenanceGrantPlan):
	///  Maintenance Setup and Maintenance Record Completion (FKey 0, no date limit) for each planned user group with Security Admin; the OpenPMS API
	///  permission grant step's rows (ApiPermissionGrantPlan: CommContacts, WorkflowSetup and AnalyticsDrillDown, FKey 0, no date limit, for the
	///  planned user groups), step 2026120520's CallRecordingListen rows (FKey 0, no date limit) for the planned user groups with Security Admin,
	///  step 2026120701's PatientServicesSetup rows (FKey 0, no date limit) for the planned user groups with Setup, and step 2026122701's
	///  EmailMessageDelete rows (FKey 0, no date limit) for every user group, which that step writes there itself; no other row;
	///- codegroup: what the Insurance History step plans (InsHistCodeGroupPlan): each planned new group (since 2026-11-07 the step only adds groups used
	///  for Insurance History) is one added row with the planned values; a planned update (none since then) may change only ProcCodes and the three
	///  26.1 history columns; no other row or column may change, no other row may be added, and no row may go;
	///- program and toolbutitem: what the DXC Patient Credit Score step plans (DxcCreditScorePlan) and what the Trojan Express Collect step plans
	///  (TrojanExpressCollectPlan): each planned row of those discontinued links changes only Enabled, to 0, and each of their planned toolbar
	///  buttons is deleted; no other program row or column may change, no other toolbutitem row may go, and no row may be added to either;
	///- programproperty: what the program property description step plans (ProgramPropertyDescPlan): each planned row changes only PropertyDesc, to
	///  the planned text; no other row or column may change, and no row may be added or go;
	///- clearinghouse: what the OpenPMS API clearinghouse step plans (OpenPmsApiClearinghousePlan): one row added, with the step's values, when the
	///  original has no clearinghouse of the API's connection, none otherwise; no row changes or goes. The preferences ClearinghouseDefaultDent and
	///  ClearinghouseDefaultEligibility then name the practice's row of that connection;
	///- claimpayment.Note: only NULL notes become empty strings, as many as migration-preview counts, and those with a card's token or number what step 2026122420 makes of them; insverify and insverifyhist.DateLastAssigned: every
	///  value is the original date at midnight;
	///- supplyledger, the inventory stock ledger (a table of this program, InventoryTables), the one table of this program adoption writes rows into:
	///  exactly the opening balance rows the inventory step plans (InventoryPlan, what migration-preview lists), and no other row;
	///- the tables the 25.4, 26.1 and 26.2 steps add stay empty, and the columns they add hold the column's default in every row (the codegroup rows
	///  the Insurance History step writes aside; insbluebook.DateTStamp, a timestamp, holds the one time of the ALTER TABLE that added it); this
	///  program's own tables (ForkTables, for example routine maintenance) are created empty too;
	///- updatehistory: nothing;
	///- clinicpref: exactly the rows that step 2026122510 deletes are gone (ClinicSettingPlan), and securitylog has one more entry for each; no other row may change, be added or go;
	///- patient._portal_active_email, the patient portal column (a generated column; UNIQUE-EMAIL): fork step 2026120501 redefines it as the own
	///  non-empty address of every chart but Non-patient, Archived and Deleted ones, so its values change; every row must hold exactly that (NULL
	///  otherwise), with that definition, and as many addresses as the original's such charts have (Email itself is held unchanged by the column
	///  checksums).
	///Read-only; it names rows, preferences, permissions, columns and report names, never other values. The original must be the unchanged database the
	///copy was made from (runbook step 3.3 showed they were equal, and step 10.2 shows the original did not change).</summary>
	public static class AdoptionRowCheck {
		///<summary>Preferences adoption and the fork migration add.</summary>
		public static readonly string[] ArrayAddedPrefNames={ ForkVersions.PREF_FORK_ADOPTED_FROM,ForkVersions.PREF_OD_SCHEMA_COMPAT,
			ForkVersions.PREF_FORK_SCHEMA_LEVEL,ForkVersions.PREF_FORK_PROGRAM_VERSION,ForkMigrationRunner.PrefNameApplied,ForkMigrationRunner.PrefNameInProgress };
		///<summary>The tables allowed-differences.adoption.json may allow whole ("Kind": "*"): this check compares each row by row.
		///securityloghash is one of them since AUDIT-SSN: its step deletes the hashes of the entries it changes.</summary>
		public static readonly string[] ArrayWholeTables={ "preference","documentmisc","securitylog","displayreport","grouppermission",
			"securityloghash","codegroup",DxcCreditScorePlan.TABLE_TOOLBUTITEM,OpenPmsApiClearinghousePlan.TABLE_CLEARINGHOUSE,ClinicSettingPlan.TABLE_CLINICPREF };
		///<summary>Step 2026122210 sets it to 1 where Open Dental's one-time task routine never ran.</summary>
		private const string PREF_TASK_ROUTINE="TaskAncestorsAllSetInVersion55";
		///<summary>Step 2026122410 sets it to 1 where Public Health is on and patients have sites (THREE-SETTINGS).</summary>
		private const string PREF_SHOW_SITE="TitleBarShowSite";
		///<summary>The start of the security log entry adoption writes.</summary>
		public static readonly string[] ArrayLogTexts={ "Database adopted from Open Dental " };

		public class Result {
			public List<string> ListLines=new List<string>();
			public List<string> ListFailures=new List<string>();
			public List<string> ListPrefsAdded=new List<string>();
			///<summary>The 25.4 and 26.1 preferences the seed step added, each with its default, all of them planned.</summary>
			public List<string> ListPrefsSeeded=new List<string>();
			public List<string> ListPrefsSentinel=new List<string>();
			public List<string> ListPrefsBlanked=new List<string>();
			///<summary>The clearinghouse defaults the OpenPMS API clearinghouse step set to its row.</summary>
			public List<string> ListPrefsClearinghouse=new List<string>();
			public List<string> ListPrefsTaskRoutine=new List<string>();
			public List<string> ListPrefsShowSite=new List<string>();
			public long CountUpdateFileRowsDeleted;
			public long CountLogEntriesAdded;
			///<summary>The displayreport renames found, each "old name to new name (DisplayReportNum n)", all of them planned.</summary>
			public List<string> ListReportRenames=new List<string>();
			///<summary>The plan made from the original (what migration-preview lists for it).</summary>
			public Migration26_1Plan.Plan Plan26_1;
			///<summary>The UDS+ report row step's plan made from the original (what migration-preview lists for it).</summary>
			public UdsPlusRowPlan.Plan PlanUdsPlus;
			///<summary>The DisplayReportNum of the UDS+ row the step added, when it was planned and found with the planned values; 0 otherwise.</summary>
			public long DisplayReportNumAdded;
			///<summary>Public Health rows the UDS+ step moved down one place, all of them planned.</summary>
			public int CountReportRowsMoved;
			///<summary>Reports grants the UDS+ step added for its row, all of them planned.</summary>
			public int CountReportPermsCopied;
			///<summary>The Insurance History step's plan made from the original (what migration-preview lists for it).</summary>
			public InsHistCodeGroupPlan.Plan PlanInsHist;
			///<summary>The code groups the Insurance History step marked as planned, each "'name' (CodeGroupNum n)".</summary>
			public List<string> ListCodeGroupsMarked=new List<string>();
			///<summary>The CodeGroupNums of the code groups the Insurance History step added as planned.</summary>
			public List<long> ListCodeGroupNumsAdded=new List<long>();
			///<summary>The codegroup rows whose 26.1 columns CheckCodeGroup checks itself, against the plan instead of the defaults: the planned groups and
			///every added row.</summary>
			public HashSet<long> SetCodeGroupNumsPlanned=new HashSet<long>();
			///<summary>The DXC Patient Credit Score step's plan made from the original (what migration-preview lists for it).</summary>
			public DxcCreditScorePlan.Plan PlanDxc;
			///<summary>The program rows of the DXC link the step disabled as planned (Enabled only, now 0).</summary>
			public List<long> ListProgramNumsDisabled=new List<long>();
			///<summary>The toolbutitem rows of the DXC link the step deleted as planned.</summary>
			public List<long> ListToolButItemNumsDeleted=new List<long>();
			///<summary>The Trojan Express Collect step's plan made from the original (what migration-preview lists for it).</summary>
			public TrojanExpressCollectPlan.Plan PlanTrojan;
			///<summary>The program rows of the Trojan Express Collect link the step disabled as planned (Enabled only, now 0).</summary>
			public List<long> ListProgramNumsDisabledTrojan=new List<long>();
			///<summary>The toolbutitem rows of the Trojan Express Collect link the step deleted as planned.</summary>
			public List<long> ListToolButItemNumsDeletedTrojan=new List<long>();
			///<summary>The program property description step's plan made from the original (what migration-preview lists for it).</summary>
			public ProgramPropertyDescPlan.Plan PlanPropertyDescs;
			///<summary>What the OpenPMS API clearinghouse step plans for the original.</summary>
			public OpenPmsApiClearinghousePlan.Plan PlanApiClearinghouse;
			///<summary>The Social Security numbers the audit trail step removes, as migration-preview counts them in the original.</summary>
			public AuditSsnPlan.Plan PlanAuditSsn;
			public CardTokenPlan.Plan PlanCardToken;
			///<summary>What the step for card data in stored notes changes.</summary>
			public CardNotePlan.Plan PlanCardNote;
			///<summary>The settings of clinics that were stored without a clinic, which a step deletes.</summary>
			public ClinicSettingPlan.Plan PlanClinicSetting;
			///<summary>The programproperty rows the step renamed as planned (PropertyDesc only).</summary>
			public List<long> ListProgramPropertyNumsRenamed=new List<long>();
			///<summary>The inventory tracking steps' plan made from the original (what migration-preview lists for it).</summary>
			public InventoryPlan.Plan PlanInventory;
			///<summary>True when adoption added the stock ledger (supplyledger).</summary>
			public bool IsLedgerAdded;
			///<summary>The opening balance rows found in the added stock ledger, all of them planned.</summary>
			public int CountOpeningRows;
			///<summary>Open Dental 25.3 PhoneExtension grants moved from 272 to 274, all of them planned.</summary>
			public int CountPermsRenumbered;
			///<summary>Planned grants found, per permission ("BlockoutAdd" to the number of rows added).</summary>
			public SortedDictionary<string,int> DictPermsGranted=new SortedDictionary<string,int>(StringComparer.Ordinal);
			///<summary>The routine maintenance grant step's plan made from the original (what migration-preview lists for it).</summary>
			public MaintenanceGrantPlan.Plan PlanMaintGrants;
			///<summary>Routine maintenance grants the step added, all of them planned.</summary>
			public int CountMaintGrantsAdded;
			///<summary>The Image Adjust Presets grant step's plan made from the original (what migration-preview lists for it).</summary>
			public ImageAdjustGrantPlan.Plan PlanImageAdjustGrants;
			///<summary>Image Adjust Presets grants the step added, all of them planned.</summary>
			public int CountImageAdjustGrantsAdded;
			///<summary>The OpenPMS API permission grant step's plan made from the original (what migration-preview lists for it).</summary>
			public ApiPermissionGrantPlan.Plan PlanApiPermGrants;
			///<summary>OpenPMS API permission grants the step added, all of them planned.</summary>
			public int CountApiPermGrantsAdded;
			///<summary>Listen to Call Recordings grants step 2026120520 added, all of them planned (PlanApiPermGrants.ListListenGrants).</summary>
			public int CountListenGrantsAdded;
			///<summary>Patient Services Setup grants step 2026120701 added, all of them planned (PlanApiPermGrants.ListPatientServicesGrants).</summary>
			public int CountPatientServicesGrantsAdded;
			///<summary>Email Delete grants step 2026122701 added, all of them planned (PlanApiPermGrants.ListEmailDeleteGrants).</summary>
			public int CountEmailDeleteGrantsAdded;
			///<summary>True when adoption added the program's permission table (forkgrouppermission, FORK-ROWS), which holds the six grant steps'
			///rows (the Count*GrantsAdded above count them there).</summary>
			public bool IsProgramPermissionsAdded;
			///<summary>claimpayment notes that were NULL and are now empty.</summary>
			public long CountNotesBlanked;
			///<summary>The new columns checked (table.column), each holding its default in every row, or for the ones in ListColumnsAlterTime the one
			///time of the ALTER TABLE that added it.</summary>
			public List<string> ListColumnsAddedChecked=new List<string>();
			///<summary>The new timestamp columns with DEFAULT current_timestamp() checked (table.column), each holding one time in every row
			///(insbluebook.DateTStamp, Open Dental 26.2).</summary>
			public List<string> ListColumnsAlterTime=new List<string>();
			///<summary>The new tables of the Open Dental 25.4, 26.1 and 26.2 schema steps, each empty.</summary>
			public List<string> ListTablesAdded=new List<string>();
			///<summary>The new tables that are this program's own (ForkTables, for example routine maintenance), each empty.</summary>
			public List<string> ListForkTablesAdded=new List<string>();

			public bool Passed {
				get { return ListFailures.Count==0; }
			}
		}

		///<summary>The patient portal column after fork step 2026120501 (UNIQUE-EMAIL): its definition is the step's, each row holds its own non-empty
		///Email unless the chart is Non-patient, Archived or Deleted (else NULL), and it holds as many addresses as the original has such charts with an
		///address. Counts only, never an address.</summary>
		private static void CheckPortalEmail(Db db,string original,string adopted,Result result) {
			string column=SchemaVerifier.PortalActiveEmailColumn;
			MigrationPreview.ReadPortalEmail(db,adopted,out string definition,out string _);
			if(definition==null) {
				result.ListLines.Add("patient."+column+": not present (the original had no patient portal column).");
				return;
			}
			long countWrong=db.ScalarLong("SELECT COUNT(*) FROM `"+adopted+"`.patient WHERE NOT (`"+column+"` <=> (CASE WHEN Email<>'' AND PatStatus NOT IN (1,3,4) THEN Email ELSE NULL END))");
			long countAdopted=db.ScalarLong("SELECT COUNT(`"+column+"`) FROM `"+adopted+"`.patient");
			long countOriginal=db.ScalarLong("SELECT COUNT(*) FROM `"+original+"`.patient WHERE Email<>'' AND PatStatus NOT IN (1,3,4)");
			if(definition!=SchemaVerifier.PortalActiveEmailColumnDefinition) {
				result.ListFailures.Add("patient."+column+" is not defined as fork step "+PatientEmailRule.STEP_LEVEL+" defines it.");
			}
			if(countWrong>0 || countAdopted!=countOriginal) {
				result.ListFailures.Add("patient."+column+": "+countWrong+" row(s) do not hold the step's value (the chart's own e-mail address, NULL for Non-patient, Archived and Deleted); "+countAdopted+" address(es), the original has "
					+countOriginal+".");
				return;
			}
			result.ListLines.Add("patient."+column+": the e-mail address of every chart but Non-patient, Archived and Deleted ones ("+countAdopted+"), as fork step "+PatientEmailRule.STEP_LEVEL+" defines it.");
		}

		public static Result Run(Db db,string original,string adopted) {
			LocalOnly.EnsureSafeIdentifier(original);
			LocalOnly.EnsureSafeIdentifier(adopted);
			Result result=new Result();
			result.Plan26_1=Migration26_1Plan.Make(db,original);
			List<ReportRows25_3.DisplayReportRow> listRowsOriginal=MigrationPreview.ReadRows(db,original);
			result.PlanUdsPlus=UdsPlusRowPlan.Make(db,original,listRowsOriginal,ReportRows25_3.PlanRenames(listRowsOriginal),result.Plan26_1.IsFromBefore25_4);
			result.PlanInsHist=InsHistCodeGroupPlan.Make(db,original,result.Plan26_1.IsFromBefore25_4);
			result.PlanDxc=DxcCreditScorePlan.Make(db,original);
			result.PlanTrojan=TrojanExpressCollectPlan.Make(db,original);
			result.PlanPropertyDescs=ProgramPropertyDescPlan.Make(db,original);
			result.PlanApiClearinghouse=OpenPmsApiClearinghousePlan.Make(db,original);
			result.PlanAuditSsn=AuditSsnPlan.Make(db,original);
			result.PlanCardToken=CardTokenPlan.Make(db,original);
			result.PlanCardNote=CardNotePlan.Make(db,original);
			result.PlanClinicSetting=ClinicSettingPlan.Make(db,original);
			result.PlanMaintGrants=MaintenanceGrantPlan.Make(db,original);
			result.PlanImageAdjustGrants=ImageAdjustGrantPlan.Make(db,original);
			result.PlanApiPermGrants=ApiPermissionGrantPlan.Make(db,original);
			result.PlanInventory=InventoryPlan.Make(db,original);
			CheckPreferences(db,original,adopted,result);
			CheckDocumentMisc(db,original,adopted,result);
			CheckSecurityLog(db,original,adopted,result);
			CheckSecurityLogHash(db,original,adopted,result);
			CheckXWebResponse(db,original,adopted,result);
			CheckCardNotes(db,original,adopted,result);
			CheckClinicSettings(db,original,adopted,result);
			CheckDisplayReport(db,original,adopted,result);
			CheckGroupPermission(db,original,adopted,result);
			CheckProgramPermissions(db,original,adopted,result);
			CheckCodeGroup(db,original,adopted,result);
			CheckProgram(db,original,adopted,result);
			CheckToolButItem(db,original,adopted,result);
			CheckProgramProperty(db,original,adopted,result);
			CheckClearinghouse(db,original,adopted,result);
			CheckValueChangingColumns(db,original,adopted,result);
			CheckNewTablesAndColumns(db,original,adopted,result);
			CheckInventoryLedger(db,original,adopted,result);
			CheckPortalEmail(db,original,adopted,result);
			RowComparer.TableDiff diffHistory=RowComparer.Compare(db,original,adopted,"updatehistory");
			if(diffHistory.IsIdentical) {
				result.ListLines.Add("updatehistory: identical row by row.");
			}
			else {
				result.ListFailures.Add("updatehistory changed: "+diffHistory.Describe());
			}
			return result;
		}

		private static void CheckPreferences(Db db,string original,string adopted,Result result) {
			RowComparer.TableDiff diff=RowComparer.Compare(db,original,adopted,"preference");
			if(diff.ListColumnsInOneOnly.Count>0) {
				result.ListFailures.Add("preference columns differ: "+string.Join(", ",diff.ListColumnsInOneOnly));
			}
			if(diff.CountOnlyFirst>0) {
				result.ListFailures.Add(diff.CountOnlyFirst+" preference row(s) of "+original+" are missing (PrefNum "+string.Join(", ",diff.ListOnlyFirst.Take(20))+").");
			}
			if(diff.CountOnlySecond>MaxPrefRows || diff.CountChanged>MaxPrefRows) {
				result.ListFailures.Add("Too many preference rows added ("+diff.CountOnlySecond+") or changed ("+diff.CountChanged+").");
				return;
			}
			//The 25.4 and 26.1 preferences the original lacks, which the seed step inserts with their defaults (migration-preview lists them).
			Dictionary<string,string> dictSeedDefaults=Seed26_1.ListPrefDefaults
				.Where(x => result.Plan26_1.ListPrefsInserted.Contains(x.PrefName.ToString(),StringComparer.OrdinalIgnoreCase))
				.ToDictionary(x => x.PrefName.ToString(),x => x.ValueString,StringComparer.OrdinalIgnoreCase);
			foreach(long prefNum in diff.ListOnlySecond) {
				object[] rowAdded=db.Rows("SELECT PrefName,ValueString FROM `"+adopted+"`.preference WHERE PrefNum="+prefNum.ToString(CultureInfo.InvariantCulture))[0];
				string name=Convert.ToString(rowAdded[0]);
				if(ArrayAddedPrefNames.Contains(name,StringComparer.OrdinalIgnoreCase)) {
					result.ListPrefsAdded.Add(name);
				}
				else if(dictSeedDefaults.TryGetValue(name,out string valueDefault)) {
					if(string.Equals(Convert.ToString(rowAdded[1]),valueDefault,StringComparison.Ordinal)
						&& !result.ListPrefsSeeded.Contains(name,StringComparer.OrdinalIgnoreCase))
					{
						result.ListPrefsSeeded.Add(name);
					}
					else {
						result.ListFailures.Add("Preference "+name+" (PrefNum "+prefNum+") was added with a value other than its default, or twice; the fork migration's "
							+"seed step inserts it once, with its default.");
					}
				}
				else {
					result.ListFailures.Add("Preference "+name+" (PrefNum "+prefNum+") was added; adoption adds only "+string.Join(", ",ArrayAddedPrefNames)
						+" and the 25.4 and 26.1 preferences migration-preview lists for "+original+".");
				}
			}
			foreach(string name in dictSeedDefaults.Keys.Where(x => !result.ListPrefsSeeded.Contains(x,StringComparer.OrdinalIgnoreCase))) {
				result.ListFailures.Add("Preference "+name+" was not added, though migration-preview lists it for "+original+".");
			}
			foreach(RowComparer.ChangedRow changed in diff.ListChanged) {
				object[] rowOld=db.Rows("SELECT PrefName,ValueString FROM `"+original+"`.preference WHERE PrefNum="+changed.Key.ToString(CultureInfo.InvariantCulture))[0];
				object[] rowNew=db.Rows("SELECT PrefName,ValueString FROM `"+adopted+"`.preference WHERE PrefNum="+changed.Key.ToString(CultureInfo.InvariantCulture))[0];
				string name=Convert.ToString(rowOld[0]);
				string valueOld=Convert.ToString(rowOld[1]);
				string valueNew=Convert.ToString(rowNew[1]);
				if(changed.ListColumns.Count!=1 || !string.Equals(changed.ListColumns[0],"ValueString",StringComparison.OrdinalIgnoreCase)) {
					result.ListFailures.Add("Preference "+name+" (PrefNum "+changed.Key+"): "+string.Join(", ",changed.ListColumns)+" changed; adoption only changes ValueString.");
					continue;
				}
				if((name=="DataBaseVersion" || name=="ProgramVersion") && valueNew==ForkVersions.SentinelVersion.ToString(4)) {
					result.ListPrefsSentinel.Add(name);
					continue;
				}
				if(ArrayAddedPrefNames.Contains(name,StringComparer.OrdinalIgnoreCase)) {
					//A marker the original already had would have made adopt refuse it; listed rather than failed, so the check never hides it.
					result.ListPrefsAdded.Add(name+" (changed)");
					continue;
				}
				if(OpenPmsApiClearinghousePlan.ArrayPrefNames.Contains(name,StringComparer.OrdinalIgnoreCase)
					&& Migration26_1Plan.HasTable(db,adopted,OpenPmsApiClearinghousePlan.TABLE_CLEARINGHOUSE)
					&& valueNew==OpenPmsApiClearinghousePlan.GetApiClearinghouseNum(db,adopted).ToString(CultureInfo.InvariantCulture))
				{
					result.ListPrefsClearinghouse.Add(name);
					continue;
				}
				if(name==PREF_TASK_ROUTINE && valueNew=="1") {
					result.ListPrefsTaskRoutine.Add(name);
					continue;
				}
				if(name==PREF_SHOW_SITE && valueNew=="1") {
					result.ListPrefsShowSite.Add(name);
					continue;
				}
				bool isHqPref=Adoption.ListHqUrlPrefNames.Contains(name,StringComparer.OrdinalIgnoreCase) || Adoption.IsHqWebAddress(valueOld);
				if(valueNew=="" && isHqPref) {
					result.ListPrefsBlanked.Add(name);
					continue;
				}
				result.ListFailures.Add("Preference "+name+" (PrefNum "+changed.Key+") changed; adoption only sets the version sentinels, blanks addresses of "
					+"Open Dental's servers, marks the one-time task routine of Open Dental 5.5 done, ticks Show Site where sites are used and makes the OpenPMS API clearinghouse the dental and eligibility default.");
			}
			result.ListLines.Add("preference: "+result.ListPrefsAdded.Count+" added ("+string.Join(", ",result.ListPrefsAdded)+"); "
				+result.ListPrefsSeeded.Count+" of the "+dictSeedDefaults.Count+" 25.4 and 26.1 preference(s) migration-preview lists added with their defaults"
				+(result.ListPrefsSeeded.Count==0 ? "" : " ("+string.Join(", ",result.ListPrefsSeeded)+")")+"; "
				+result.ListPrefsSentinel.Count+" set to "+ForkVersions.SentinelVersion.ToString(4)+" ("+string.Join(", ",result.ListPrefsSentinel)+"); "
				+result.ListPrefsBlanked.Count+" blanked ("+string.Join(", ",result.ListPrefsBlanked)+"); "
				+result.ListPrefsClearinghouse.Count+" set to the OpenPMS API clearinghouse ("+string.Join(", ",result.ListPrefsClearinghouse)+"); "
				+(result.ListPrefsTaskRoutine.Count==0 ? "" : "the one-time task routine of Open Dental 5.5 marked done ("+PREF_TASK_ROUTINE+"); ")
				+(result.ListPrefsShowSite.Count==0 ? "" : "Show Site in the title bar ticked, since sites are used ("+PREF_SHOW_SITE+"); ")
				+"no other row changed or removed"
				+(diff.CountOnlyFirst>0 || result.ListFailures.Count>0 ? " (see the failures)" : "")+".");
		}

		///<summary>More added or changed preference rows than this is not an adoption: the check stops listing them.</summary>
		private const int MaxPrefRows=RowComparer.MaxListed;

		private static void CheckDocumentMisc(Db db,string original,string adopted,Result result) {
			RowComparer.TableDiff diff=RowComparer.Compare(db,original,adopted,"documentmisc");
			if(diff.CountChanged>0 || diff.CountOnlySecond>0 || diff.ListColumnsInOneOnly.Count>0) {
				result.ListFailures.Add("documentmisc rows were added or changed: "+diff.Describe());
			}
			string updateTypes=((int)DocumentMiscType.UpdateFiles).ToString(CultureInfo.InvariantCulture)+","
				+((int)DocumentMiscType.UpdateFilesSegment).ToString(CultureInfo.InvariantCulture);
			long countOtherDeleted=db.ScalarLong("SELECT COUNT(*) FROM `"+original+"`.documentmisc a LEFT JOIN `"+adopted+"`.documentmisc b ON a.DocMiscNum=b.DocMiscNum "
				+"WHERE b.DocMiscNum IS NULL AND a.DocMiscType NOT IN ("+updateTypes+")");
			long countUpdateLeft=db.ScalarLong("SELECT COUNT(*) FROM `"+adopted+"`.documentmisc WHERE DocMiscType IN ("+updateTypes+")");
			result.CountUpdateFileRowsDeleted=diff.CountOnlyFirst-countOtherDeleted;
			if(countOtherDeleted>0) {
				result.ListFailures.Add(countOtherDeleted+" documentmisc row(s) that are not Open Dental update files were deleted.");
			}
			if(countUpdateLeft>0) {
				result.ListFailures.Add(countUpdateLeft+" Open Dental update-file row(s) are still in documentmisc.");
			}
			result.ListLines.Add("documentmisc: "+result.CountUpdateFileRowsDeleted+" Open Dental update-file row(s) deleted, none left; "+countOtherDeleted
				+" other row(s) deleted; "+diff.CountOnlySecond+" added; "+diff.CountChanged+" changed.");
		}

		///<summary>Returns the SecurityLogNum of every row the copy has and the original does not.</summary>
		private static List<long> CheckSecurityLog(Db db,string original,string adopted,Result result) {
			RowComparer.TableDiff diff=RowComparer.Compare(db,original,adopted,"securitylog");
			long countCardNumbers=result.PlanCardNote.Get("securitylog","LogText");
			long countPlanned=result.PlanAuditSsn.CountEntries+result.PlanCardToken.CountEntries+countCardNumbers;
			//The rows that are not what the steps make of the original's: another column changed, or LogText is anything but the text it leaves.
			long countOther=0;
			if(diff.CountChanged>0 || countPlanned>0) {
				countOther=RowComparer.Compare(db,original,adopted,"securitylog",new[] { "LogText" }).CountChanged
					+CardNotePlan.CountOther(db,original,adopted,"securitylog","LogText");
			}
			if(diff.CountOnlyFirst>0 || countOther>0 || diff.ListColumnsInOneOnly.Count>0) {
				result.ListFailures.Add("Existing securitylog rows were removed or changed: "+diff.Describe()+(countPlanned==0 ? "" : "; fork step "
					+AuditSsnPlan.STEP_LEVEL+" changes the text of "+result.PlanAuditSsn.CountEntries+" of them, only to remove a Social Security number, and step "
					+CardTokenPlan.STEP_LEVEL+" of "+result.PlanCardToken.CountEntries+", only to remove a card token, and step "+CardNotePlan.STEP_LEVEL+" of "+countCardNumbers+", only to mask a card number"));
			}
			result.CountLogEntriesAdded=diff.CountOnlySecond;
			if(diff.CountOnlySecond>RowComparer.MaxListed) {
				result.ListFailures.Add(diff.CountOnlySecond+" securitylog rows were added; adoption adds one.");
				return diff.ListOnlySecond;
			}
			List<string> listKinds=new List<string>();
			foreach(long securityLogNum in diff.ListOnlySecond) {
				string logText=Convert.ToString(db.Scalar("SELECT LogText FROM `"+adopted+"`.securitylog WHERE SecurityLogNum="
					+securityLogNum.ToString(CultureInfo.InvariantCulture)))??"";
				string kind=logText.StartsWith(ArrayLogTexts[0],StringComparison.Ordinal) ? "adoption"
					: CardNotePlan.IsEntryOfANoteLeft(logText) ? "for a note that step "+CardNotePlan.STEP_LEVEL+" could not read: look at it"
					: ClinicSettingPlan.IsEntry(logText) ? KIND_CLINIC_SETTING : null;
				if(kind==null) {
					//The text is not printed: it could name a patient.
					result.ListFailures.Add("securitylog row "+securityLogNum+" was added and is not adoption's entry.");
					continue;
				}
				listKinds.Add(kind);
			}
			int countClinicSettings=listKinds.Count(x => x==KIND_CLINIC_SETTING);
			if(countClinicSettings!=result.PlanClinicSetting.CountRows) {
				result.ListFailures.Add("securitylog has "+countClinicSettings+" entries for settings of clinics that step "+ClinicSettingPlan.STEP_LEVEL+" removed; migration-preview counts "
					+result.PlanClinicSetting.CountRows+" such setting(s).");
			}
			result.ListLines.Add("securitylog: "+diff.CountOnlySecond+" entr"+(diff.CountOnlySecond==1 ? "y" : "ies")+" added ("
				+string.Join(", ",listKinds.GroupBy(x => x).Select(x => x.Count()+" "+x.Key))+"); "
				+(result.PlanAuditSsn.CountEntries==0 || countOther>0 ? "" : "the Social Security numbers removed from the "+result.PlanAuditSsn.CountEntries+" entr"
					+(result.PlanAuditSsn.CountEntries==1 ? "y" : "ies")+" migration-preview counts, nothing else in them changed; ")
				+(result.PlanCardToken.CountEntries==0 || countOther>0 ? "" : "the card tokens removed from the "+result.PlanCardToken.CountEntries+" entr"
					+(result.PlanCardToken.CountEntries==1 ? "y" : "ies")+" migration-preview counts, nothing else in them changed; ")
				+(countCardNumbers==0 || countOther>0 ? "" : "the card numbers masked in the "+countCardNumbers+" entr"+(countCardNumbers==1 ? "y" : "ies")+" migration-preview counts, nothing else in them changed; ")
				+"no "+(countPlanned==0 ? "" : "other ")+"existing row changed or removed.");
			return diff.ListOnlySecond;
		}

		///<summary>SECLOGHASH (docs/specs/remove-security-log-hash.md): the program no longer writes the security log's hash, so adoption leaves
		///securityloghash as it was: no row added or changed, and none removed but the hashes of the entries whose Social Security number, card token or card
		///number the audit trail steps remove (AuditSsnPlan, CardTokenPlan, CardNotePlan), which are all gone.</summary>
		private static void CheckSecurityLogHash(Db db,string original,string adopted,Result result) {
			RowComparer.TableDiff diff=RowComparer.Compare(db,original,adopted,"securityloghash");
			long countPlanned=result.PlanAuditSsn.CountHashes+result.PlanCardToken.CountHashes+result.PlanCardNote.CountHashes;
			if(countPlanned>0) {
				long countPlannedGone=db.ScalarLong("SELECT COUNT(*) FROM `"+original+"`.securityloghash h INNER JOIN `"+original+"`.securitylog a "
					+"ON a.SecurityLogNum=h.SecurityLogNum LEFT JOIN `"+adopted+"`.securityloghash b ON b.SecurityLogHashNum=h.SecurityLogHashNum "
					+"WHERE b.SecurityLogHashNum IS NULL AND ("+AuditSsnPlan.GetSqlIsChanged("a")+" OR "+CardTokenPlan.GetSqlIsChanged("a")
					+" OR a.SecurityLogNum IN (SELECT `Id` FROM ("+CardNotePlan.GetSqlChanges(db,original,"securitylog","LogText")+") `Changed`))");
				if(countPlannedGone==countPlanned && diff.CountOnlyFirst==countPlanned && diff.CountOnlySecond==0 && diff.CountChanged==0
					&& diff.ListColumnsInOneOnly.Count==0)
				{
					result.ListLines.Add("securityloghash: the "+countPlanned+" hash row(s) of those entries deleted, as migration-preview counts; every other row "
						+"identical (the program no longer writes it).");
					return;
				}
				result.ListFailures.Add("securityloghash changed; adoption writes no hash rows and deletes only the "+countPlanned+" of the entries fork steps "
					+AuditSsnPlan.STEP_LEVEL+", "+CardTokenPlan.STEP_LEVEL+" and "+CardNotePlan.STEP_LEVEL+" change ("+countPlannedGone+" of them are gone): "+diff.Describe());
				return;
			}
			if(!diff.IsIdentical) {
				result.ListFailures.Add("securityloghash changed; adoption writes no hash rows: "+diff.Describe());
				return;
			}
			result.ListLines.Add("securityloghash: identical row by row (the program no longer writes it).");
		}

		///<summary>Step 2026122310 leaves the card's number, and nothing else of the card, in the note of the X-Web answers that deleted one, and takes its token out of their Alias where the card
		///is gone. No other row or column changes.</summary>
		private static void CheckXWebResponse(Db db,string original,string adopted,Result result) {
			RowComparer.TableDiff diff=RowComparer.Compare(db,original,adopted,CardTokenPlan.TABLE_XWEBRESPONSE);
			long countPlanned=result.PlanCardToken.CountNotes;
			long countAliases=result.PlanCardToken.CountAliases;
			long countCardNumbers=result.PlanCardNote.Get(CardTokenPlan.TABLE_XWEBRESPONSE,CardTokenPlan.COLUMN_PAYNOTE);
			long countOther=RowComparer.Compare(db,original,adopted,CardTokenPlan.TABLE_XWEBRESPONSE,new[] { CardTokenPlan.COLUMN_PAYNOTE,CardTokenPlan.COLUMN_ALIAS }).CountChanged
				+db.ScalarLong("SELECT COUNT(*) FROM `"+original+"`."+CardTokenPlan.TABLE_XWEBRESPONSE+" a INNER JOIN `"+adopted+"`."+CardTokenPlan.TABLE_XWEBRESPONSE+" b "
					+"ON a.XWebResponseNum=b.XWebResponseNum WHERE NOT (BINARY b.Alias <=> BINARY "+CardTokenPlan.GetSqlAliasAfter("a",original)+")")
				+CardNotePlan.CountOther(db,original,adopted,CardTokenPlan.TABLE_XWEBRESPONSE,CardTokenPlan.COLUMN_PAYNOTE);
			if(diff.CountOnlyFirst>0 || diff.CountOnlySecond>0 || countOther>0 || diff.ListColumnsInOneOnly.Count>0) {
				result.ListFailures.Add("xwebresponse changed; fork step "+CardTokenPlan.STEP_LEVEL+" changes only the note of "+countPlanned+" X-Web answer(s) that deleted a card, and the "
					+"token (Alias) of "+countAliases+", and step "+CardNotePlan.STEP_LEVEL+" masks a card number in "+countCardNumbers+" note(s): "
					+diff.Describe());
				return;
			}
			result.ListLines.Add("xwebresponse: "+(countPlanned==0 && countAliases==0 && countCardNumbers==0 ? "identical row by row." : "only the card's number left in the note of the "+countPlanned
				+" answer(s) migration-preview counts, and no token in "+countAliases+"; card numbers masked in "+countCardNumbers+" note(s); no other row or column changed, none added or removed."));
		}

		///<summary>The tables of CardNotePlan in which nothing else changes.</summary>
		private static readonly string[] ArrayCardNoteTables={ "payment","payconnectresponseweb","creditcard" };

		///<summary>Step 2026122420 takes card tokens and whole card numbers out of the notes and receipts of payments, their copies in PayConnect's answers and the notes of saved cards. No other text,
		///column or row changes. (The notes of insurance payments: CheckValueChangingColumns; X-Web's answers: CheckXWebResponse; the audit trail: CheckSecurityLog.)</summary>
		private static void CheckCardNotes(Db db,string original,string adopted,Result result) {
			foreach(IGrouping<string,(string Table,string Key,string Column,string Name)> group in CardNotePlan.ArrayColumns.Where(x => ArrayCardNoteTables.Contains(x.Table)).GroupBy(x => x.Table)) {
				string[] arrayColumns=group.Select(x => x.Column).ToArray();
				RowComparer.TableDiff diff=RowComparer.Compare(db,original,adopted,group.Key,arrayColumns);
				long countOther=arrayColumns.Sum(x => CardNotePlan.CountOther(db,original,adopted,group.Key,x));
				string planned=string.Join(" and ",group.Select(x => result.PlanCardNote.Get(x.Table,x.Column)+" "+x.Name));
				if(!diff.IsIdentical || countOther>0) {
					result.ListFailures.Add(group.Key+" changed; fork step "+CardNotePlan.STEP_LEVEL+" changes only "+planned+", only to remove a card's token or mask its number: "+diff.Describe()+"; "+countOther
						+" text(s) are not what it makes of the original's.");
					continue;
				}
				result.ListLines.Add(group.Key+": card tokens and card numbers removed from "+planned+", as migration-preview counts; no other row or column changed, none added or removed.");
			}
		}

		///<summary>How the check names the audit trail entries of step 2026122510.</summary>
		private const string KIND_CLINIC_SETTING="for a setting stored without a clinic, which step 2026122510 removed";

		///<summary>Step 2026122510 deletes the settings of clinics that were stored without a clinic (ClinicSettingPlan). No other clinicpref row changes, is added or goes.</summary>
		private static void CheckClinicSettings(Db db,string original,string adopted,Result result) {
			RowComparer.TableDiff diff=RowComparer.Compare(db,original,adopted,ClinicSettingPlan.TABLE_CLINICPREF);
			long countPlanned=result.PlanClinicSetting.CountRows;
			long countLeft=ClinicSettingPlan.Make(db,adopted).CountRows;
			if(diff.CountOnlyFirst!=countPlanned || countLeft>0 || diff.CountOnlySecond>0 || diff.CountChanged>0 || diff.ListColumnsInOneOnly.Count>0) {
				result.ListFailures.Add("clinicpref changed; fork step "+ClinicSettingPlan.STEP_LEVEL+" deletes only the "+countPlanned+" row(s) of three settings with ClinicNum 0 ("+countLeft+" left): "+diff.Describe());
				return;
			}
			result.ListLines.Add("clinicpref: "+(countPlanned==0 ? "identical row by row." : "the "+countPlanned
				+" setting(s) stored without a clinic deleted, as migration-preview counts; no other row changed, added or removed."));
		}

		///<summary>What the fork migration may change in one existing displayreport row: its InternalName (a planned rename), its ItemOrder (a Public Health
		///row the UDS+ step moves down one place), or both. Null means unchanged.</summary>
		private class ReportRowExpected {
			public string InternalNameOld;
			public string InternalNameNew;
			public int? ItemOrderNew;

			public List<string> Columns() {
				List<string> listColumns=new List<string>();
				if(InternalNameNew!=null) {
					listColumns.Add("InternalName");
				}
				if(ItemOrderNew!=null) {
					listColumns.Add("ItemOrder");
				}
				return listColumns;
			}
		}

		///<summary>The fork migration's report rows step renames, on a database Open Dental converted, the rows ReportRows25_3.PlanRenames finds in the
		///original (what migration-preview lists before the day); its UDS+ report row step adds the UDS+ row and moves the later Public Health rows down
		///one place, or renames a row under another name, as UdsPlusRowPlan plans it from the original. Nothing else in displayreport may change.
		///</summary>
		private static void CheckDisplayReport(Db db,string original,string adopted,Result result) {
			bool hasOriginal=MigrationPreview.HasTable(db,original);
			bool hasAdopted=MigrationPreview.HasTable(db,adopted);
			if(!hasOriginal || !hasAdopted) {
				if(hasOriginal || hasAdopted) {
					result.ListFailures.Add("displayreport is missing from "+(hasOriginal ? adopted : original)+".");
				}
				result.ListLines.Add("displayreport: no such table"+(hasOriginal==hasAdopted ? " in either database." : " in one of them (see the failures)."));
				return;
			}
			List<ReportRows25_3.ReportTargetPlan> listPlanned=ReportRows25_3.PlanRenames(MigrationPreview.ReadRows(db,original)).Where(x => x.RowRenamed!=null).ToList();
			ReportRowUdsPlus.RowPlan planUds=result.PlanUdsPlus.Rows;
			//Every planned change of an existing row, by DisplayReportNum.
			Dictionary<long,ReportRowExpected> dictExpected=new Dictionary<long,ReportRowExpected>();
			ReportRowExpected GetExpected(ReportRows25_3.DisplayReportRow row) {
				if(!dictExpected.TryGetValue(row.DisplayReportNum,out ReportRowExpected expected)) {
					expected=new ReportRowExpected { InternalNameOld=row.InternalName };
					dictExpected[row.DisplayReportNum]=expected;
				}
				return expected;
			}
			foreach(ReportRows25_3.ReportTargetPlan plan in listPlanned) {
				GetExpected(plan.RowRenamed).InternalNameNew=plan.Target.InternalName;
			}
			if(planUds.RowRenamed!=null) {
				GetExpected(planUds.RowRenamed).InternalNameNew=DisplayReports.ReportNames.UdsPlus;
			}
			foreach(ReportRows25_3.DisplayReportRow row in planUds.ListRowsMoved) {
				GetExpected(row).ItemOrderNew=row.ItemOrder+1;
			}
			int countRenamesPlanned=dictExpected.Values.Count(x => x.InternalNameNew!=null);
			int countAddedPlanned=planUds.IsAdded ? 1 : 0;
			RowComparer.TableDiff diff=RowComparer.Compare(db,original,adopted,"displayreport");
			if(diff.ListColumnsInOneOnly.Count>0) {
				result.ListFailures.Add("displayreport columns differ: "+string.Join(", ",diff.ListColumnsInOneOnly));
			}
			if(diff.CountOnlyFirst>0 || diff.CountOnlySecond!=countAddedPlanned) {
				result.ListFailures.Add("displayreport rows were removed or added: "+diff.Describe()+". On an Open Dental 25.3.48 database the fork migration only renames, "
					+"and adds "+(planUds.IsAdded ? "the one UDS+ report row migration-preview lists." : "no row (migration-preview lists no UDS+ report row to add)."));
			}
			else if(planUds.IsAdded) {
				CheckUdsPlusRowAdded(db,adopted,diff.ListOnlySecond[0],planUds,result);
			}
			if(diff.CountChanged>diff.ListChanged.Count) {
				result.ListFailures.Add(diff.CountChanged+" displayreport rows changed; the fork migration changes "+dictExpected.Count+" on this database.");
			}
			int countFailuresBefore=result.ListFailures.Count;
			foreach(RowComparer.ChangedRow changed in diff.ListChanged) {
				if(!dictExpected.TryGetValue(changed.Key,out ReportRowExpected expected)) {
					result.ListFailures.Add("displayreport row "+changed.Key+" changed ("+string.Join(", ",changed.ListColumns)+"); the fork migration renames only the rows "
						+"migration-preview lists for "+original+", and moves only the Public Health rows it lists.");
					continue;
				}
				List<string> listColumnsExpected=expected.Columns();
				if(changed.ListColumns.Count!=listColumnsExpected.Count
					|| !changed.ListColumns.All(x => listColumnsExpected.Contains(x,StringComparer.OrdinalIgnoreCase)))
				{
					result.ListFailures.Add("displayreport row "+changed.Key+": "+string.Join(", ",changed.ListColumns)+" changed; the fork migration changes only "
						+string.Join(" and ",listColumnsExpected)+" there.");
					continue;
				}
				object[] rowNew=db.Rows("SELECT InternalName,ItemOrder FROM `"+adopted+"`.displayreport WHERE DisplayReportNum="
					+changed.Key.ToString(CultureInfo.InvariantCulture))[0];
				string nameNew=Convert.ToString(rowNew[0],CultureInfo.InvariantCulture);
				int itemOrderNew=Convert.ToInt32(rowNew[1],CultureInfo.InvariantCulture);
				bool isAsPlanned=true;
				if(expected.InternalNameNew!=null && nameNew!=expected.InternalNameNew) {
					result.ListFailures.Add("displayreport row "+changed.Key+" was renamed from "+expected.InternalNameOld+" to "+nameNew+", not to "+expected.InternalNameNew+".");
					isAsPlanned=false;
				}
				if(expected.ItemOrderNew!=null && itemOrderNew!=expected.ItemOrderNew.Value) {
					result.ListFailures.Add("displayreport row "+changed.Key+" has ItemOrder "+itemOrderNew+", not "+expected.ItemOrderNew.Value+" (one place down, below the "
						+"UDS+ report row).");
					isAsPlanned=false;
				}
				if(!isAsPlanned) {
					continue;
				}
				if(expected.InternalNameNew!=null) {
					result.ListReportRenames.Add(expected.InternalNameOld+" to "+expected.InternalNameNew+" (DisplayReportNum "+changed.Key+")");
				}
				if(expected.ItemOrderNew!=null) {
					result.CountReportRowsMoved++;
				}
			}
			foreach(KeyValuePair<long,ReportRowExpected> pair in dictExpected.Where(x => !diff.ListChanged.Any(y => y.Key==x.Key))) {
				if(pair.Value.InternalNameNew!=null) {
					result.ListFailures.Add("displayreport row "+pair.Key+" ("+pair.Value.InternalNameOld+") was not renamed to "+pair.Value.InternalNameNew
						+", though the fork migration renames it.");
				}
				if(pair.Value.ItemOrderNew!=null) {
					result.ListFailures.Add("displayreport row "+pair.Key+" ("+pair.Value.InternalNameOld+") was not moved down to ItemOrder "+pair.Value.ItemOrderNew.Value
						+", though the fork migration moves it below the UDS+ report row.");
				}
			}
			bool isClean=result.ListFailures.Count==countFailuresBefore && diff.CountOnlyFirst==0 && diff.CountOnlySecond==countAddedPlanned
				&& diff.ListColumnsInOneOnly.Count==0 && diff.CountChanged==diff.ListChanged.Count && (!planUds.IsAdded || result.DisplayReportNumAdded>0);
			if(isClean && dictExpected.Count==0 && countAddedPlanned==0) {
				result.ListLines.Add("displayreport: identical row by row (migration-preview lists no change).");
				return;
			}
			result.ListLines.Add("displayreport: "+result.ListReportRenames.Count+" of the "+countRenamesPlanned+" rename(s) migration-preview lists, InternalName only"
				+(result.ListReportRenames.Count==0 ? "" : " ("+string.Join("; ",result.ListReportRenames)+")")
				+(!planUds.IsAdded ? "" : "; the UDS+ report row "+(result.DisplayReportNumAdded>0 ? "added as migration-preview lists ("+DisplayReports.ReportNames.UdsPlus
					+", DisplayReportNum "+result.DisplayReportNumAdded+", ItemOrder "+planUds.ItemOrder+")" : "not added as migration-preview lists")
					+", "+result.CountReportRowsMoved+" of the "+planUds.ListRowsMoved.Count+" later Public Health row(s) moved down one place, ItemOrder only")
				+(isClean ? "; no other row or column changed, "+(planUds.IsAdded ? "no other row added" : "none added")+", none removed." : " (see the failures)."));
		}

		///<summary>The row the UDS+ step added must hold exactly the planned values. Sets DisplayReportNumAdded when it does.</summary>
		private static void CheckUdsPlusRowAdded(Db db,string adopted,long displayReportNum,ReportRowUdsPlus.RowPlan planUds,Result result) {
			object[] row=db.Rows("SELECT InternalName,ItemOrder,Description,Category,IsHidden,IsVisibleInSubMenu FROM `"+adopted+"`.displayreport WHERE DisplayReportNum="
				+displayReportNum.ToString(CultureInfo.InvariantCulture))[0];
			List<string> listWrong=new List<string>();
			void Compare(string column,object value,string expected) {
				string actual=value is bool isTrue ? (isTrue ? "1" : "0") : Convert.ToString(value,CultureInfo.InvariantCulture);
				if(actual!=expected) {
					listWrong.Add(column+" "+actual+" (planned: "+expected+")");
				}
			}
			Compare("InternalName",row[0],DisplayReports.ReportNames.UdsPlus);
			Compare("ItemOrder",row[1],planUds.ItemOrder.ToString(CultureInfo.InvariantCulture));
			Compare("Description",row[2],ReportRowUdsPlus.Description);
			Compare("Category",row[3],((int)DisplayReportCategory.PublicHealth).ToString(CultureInfo.InvariantCulture));
			Compare("IsHidden",row[4],planUds.IsHidden ? "1" : "0");
			Compare("IsVisibleInSubMenu",row[5],"0");
			if(listWrong.Count>0) {
				result.ListFailures.Add("displayreport row "+displayReportNum+" was added with "+string.Join(", ",listWrong)+"; the fork migration adds only the UDS+ "
					+"report row migration-preview lists.");
				return;
			}
			result.DisplayReportNumAdded=displayReportNum;
		}

		///<summary>The 25.4 blockout permission split of the seed step (Seed26_1Step), as migration-preview plans it from the original
		///(Migration26_1Plan): the Open Dental 25.3 PhoneExtension rows (272) move to 274, PermType only, and each planned BlockoutAdd and BlockoutDelete
		///grant is one added row, a copy of its Blockouts row (user group, FKey, date limits) with the new PermType. The UDS+ step's Reports grants are
		///added rows too. The grants of the program's own permissions that the earlier grant steps write here end in forkgrouppermission (step
		///2026121241; CheckProgramPermissions), so none of them is an added row. Nothing else in grouppermission may change, be added or go.</summary>
		private static void CheckGroupPermission(Db db,string original,string adopted,Result result) {
			bool hasOriginal=Migration26_1Plan.HasTable(db,original,"grouppermission");
			bool hasAdopted=Migration26_1Plan.HasTable(db,adopted,"grouppermission");
			if(!hasOriginal || !hasAdopted) {
				if(hasOriginal || hasAdopted) {
					result.ListFailures.Add("grouppermission is missing from "+(hasOriginal ? adopted : original)+".");
				}
				result.ListLines.Add("grouppermission: no such table"+(hasOriginal==hasAdopted ? " in either database." : " in one of them (see the failures)."));
				return;
			}
			Migration26_1Plan.Plan plan=result.Plan26_1;
			int countFailuresBefore=result.ListFailures.Count;
			RowComparer.TableDiff diff=RowComparer.Compare(db,original,adopted,"grouppermission");
			if(diff.ListColumnsInOneOnly.Count>0) {
				result.ListFailures.Add("grouppermission columns differ: "+string.Join(", ",diff.ListColumnsInOneOnly));
			}
			if(diff.CountOnlyFirst>0) {
				result.ListFailures.Add(diff.CountOnlyFirst+" grouppermission row(s) of "+original+" are missing (GroupPermNum "+string.Join(", ",diff.ListOnlyFirst.Take(20))+").");
			}
			if(diff.CountChanged>diff.ListChanged.Count) {
				result.ListFailures.Add(diff.CountChanged+" grouppermission rows changed; the fork migration moves "+plan.ListRenumbered.Count+".");
			}
			HashSet<long> setRenumbered=new HashSet<long>(plan.ListRenumbered.Select(x => x.GroupPermNum));
			foreach(RowComparer.ChangedRow changed in diff.ListChanged) {
				if(!setRenumbered.Contains(changed.Key)) {
					result.ListFailures.Add("grouppermission row "+changed.Key+" changed ("+string.Join(", ",changed.ListColumns)+"); the fork migration moves only the Open "
						+"Dental 25.3 PhoneExtension grants migration-preview lists for "+original+".");
					continue;
				}
				int permTypeNew=Convert.ToInt32(db.Scalar("SELECT PermType FROM `"+adopted+"`.grouppermission WHERE GroupPermNum="
					+changed.Key.ToString(CultureInfo.InvariantCulture)),CultureInfo.InvariantCulture);
				if(changed.ListColumns.Count!=1 || !string.Equals(changed.ListColumns[0],"PermType",StringComparison.OrdinalIgnoreCase)
					|| permTypeNew!=(int)EnumPermType.PhoneExtension)
				{
					result.ListFailures.Add("grouppermission row "+changed.Key+": "+string.Join(", ",changed.ListColumns)+" changed (PermType now "+permTypeNew+"); the fork "
						+"migration changes only PermType, from "+Seed26_1.PERM_PHONE_EXTENSION_25_3+" to "+(int)EnumPermType.PhoneExtension+".");
					continue;
				}
				result.CountPermsRenumbered++;
			}
			foreach(Migration26_1Plan.GroupPermRow row in plan.ListRenumbered.Where(x => !diff.ListChanged.Any(y => y.Key==x.GroupPermNum))) {
				result.ListFailures.Add("grouppermission row "+row.GroupPermNum+" (Open Dental 25.3 PhoneExtension, "+Seed26_1.PERM_PHONE_EXTENSION_25_3+") was not moved to "
					+(int)EnumPermType.PhoneExtension+", though the fork migration moves it.");
			}
			//The added rows must be exactly the planned grants.
			List<(string describe,string permName)> listExpected=plan.ListGrants.Where(x => !x.IsAlreadyConfigured)
				.SelectMany(x => x.ListSources.Select(y => (y.Describe((int)x.PermTypeNew),x.PermTypeNew.ToString()))).ToList();
			//The UDS+ report row step's grants: Reports for the row it added (FKey its DisplayReportNum, no date limit), to each planned user group that
			//has no such grant yet. When the row was not found as planned, CheckDisplayReport has failed already and none of them is expected.
			List<long> listGroupsUds=new List<long>();
			if(result.PlanUdsPlus!=null && result.PlanUdsPlus.Rows.IsAdded && result.DisplayReportNumAdded>0) {
				HashSet<long> setGroupsAlready=new HashSet<long>(UdsPlusRowPlan.ReadReportGroups(db,original,result.DisplayReportNumAdded));
				listGroupsUds=result.PlanUdsPlus.ListUserGroupsGranted.Where(x => !setGroupsAlready.Contains(x)).ToList();
				listExpected.AddRange(listGroupsUds.Select(x => (new Migration26_1Plan.GroupPermRow { UserGroupNum=x,FKey=result.DisplayReportNumAdded,
					NewerDate=DateTime.MinValue,NewerDays=0 }.Describe((int)EnumPermType.Reports),PermNameUdsPlusReports)));
			}
			//The grants of the program's own permissions (the routine maintenance, Image Adjust Presets, OpenPMS API, Listen to Call Recordings and
			//Patient Services Setup grant steps) end in forkgrouppermission (step 2026121241, FORK-ROWS): CheckProgramPermissions holds that table to
			//them, and none may be left here.
			int countExpected=listExpected.Count;
			if(diff.CountOnlySecond>diff.ListOnlySecond.Count) {
				result.ListFailures.Add(diff.CountOnlySecond+" grouppermission rows were added; the fork migration adds "+countExpected+".");
			}
			else {
				if(diff.CountOnlySecond>0) {
					string inAdded=string.Join(",",diff.ListOnlySecond.Select(x => x.ToString(CultureInfo.InvariantCulture)));
					foreach(Migration26_1Plan.GroupPermRow row in db.Rows("SELECT GroupPermNum,UserGroupNum,PermType,FKey,NewerDate,NewerDays FROM `"+adopted
						+"`.grouppermission WHERE GroupPermNum IN ("+inAdded+") ORDER BY GroupPermNum").Select(Migration26_1Plan.ToGroupPermRow))
					{
						string describe=row.Describe(row.PermType);
						int index=listExpected.FindIndex(x => x.describe==describe);
						if(index<0) {
							result.ListFailures.Add("grouppermission row "+row.GroupPermNum+" ("+describe+") was added; the fork migration adds only the BlockoutAdd and "
								+"BlockoutDelete grants and the UDS+ report's Reports grants migration-preview lists for "+original+" there"
								+(row.PermType>=ForkEnums.FIRST_VALUE ? " (the grants of the program's own permissions end in "
									+ForkPermissionTables.TABLE_FORK_GROUP_PERMISSION+")" : "")+".");
							continue;
						}
						string permName=listExpected[index].permName;
						if(permName==PermNameUdsPlusReports) {
							result.CountReportPermsCopied++;
						}
						else {
							result.DictPermsGranted[permName]=(result.DictPermsGranted.TryGetValue(permName,out int countSoFar) ? countSoFar : 0)+1;
						}
						listExpected.RemoveAt(index);
					}
				}
				foreach((string describe,string permName) expected in listExpected) {
					result.ListFailures.Add("No grouppermission row was added for the planned grant ("+expected.describe+").");
				}
			}
			bool isClean=result.ListFailures.Count==countFailuresBefore;
			if(isClean && plan.ListRenumbered.Count==0 && countExpected==0) {
				result.ListLines.Add("grouppermission: identical row by row (migration-preview lists no permission change).");
				return;
			}
			result.ListLines.Add("grouppermission: "+result.CountPermsRenumbered+" of the "+plan.ListRenumbered.Count+" Open Dental 25.3 PhoneExtension grant(s) moved from "
				+Seed26_1.PERM_PHONE_EXTENSION_25_3+" to "+(int)EnumPermType.PhoneExtension+"; "
				+string.Join(", ",plan.ListGrants.Select(x => x.PermTypeNew+" granted to "+(result.DictPermsGranted.TryGetValue(x.PermTypeNew.ToString(),out int count) ? count : 0)
					+" of "+x.CountGranted+" user group(s)"+(x.IsAlreadyConfigured ? " (already configured)" : "")))
				+", as migration-preview lists, each a copy of the group's "+EnumPermType.Blockouts+" grant"
				+(result.PlanUdsPlus==null || !result.PlanUdsPlus.Rows.IsAdded ? "" : "; "+EnumPermType.Reports+" for the UDS+ report row granted to "
					+result.CountReportPermsCopied+" of the "+listGroupsUds.Count+" user group(s) that may run the FQHC Dental Sealant Measure, as migration-preview lists")
				+(isClean ? "; no other row changed, added or removed." : " (see the failures)."));
		}

		///<summary>The grants of the program's own permissions (FORK-ROWS, docs/specs/fork-rows.md, section 2.5): the routine maintenance grant step's
		///rows (MaintenanceGrantPlan: Maintenance Setup and Maintenance Record Completion for the planned Security Admin groups), the Image Adjust
		///Presets grant step's rows (ImageAdjustGrantPlan: the planned Setup groups), the OpenPMS API permission grant step's rows
		///(ApiPermissionGrantPlan: the planned user groups), step 2026120520's CallRecordingListen rows (ApiPermissionGrantPlan.ListListenGrants)
		///and step 2026120701's PatientServicesSetup rows (ApiPermissionGrantPlan.ListPatientServicesGrants), each FKey 0 without a date limit. Those
		///steps write them into grouppermission and step 2026121241 moves them into forkgrouppermission; step 2026122701 writes its EmailMessageDelete
		///rows (ApiPermissionGrantPlan.ListEmailDeleteGrants) there itself. It is the second table of this program that
		///adoption fills (after the stock ledger): it must hold exactly those rows and no other. The shared check (ForkRowsCheck) finds a grant
		///of the program's numbers left in grouppermission.</summary>
		private static void CheckProgramPermissions(Db db,string original,string adopted,Result result) {
			int countFailuresBefore=result.ListFailures.Count;
			string table=ForkPermissionTables.TABLE_FORK_GROUP_PERMISSION;
			HashSet<string> setTablesOriginal=new HashSet<string>(TableNames(db,original),StringComparer.OrdinalIgnoreCase);
			HashSet<string> setTablesAdopted=new HashSet<string>(TableNames(db,adopted),StringComparer.OrdinalIgnoreCase);
			foreach(string problem in ForkRowsCheck.GetProblems(command => db.ScalarLong(command),adopted)) {
				result.ListFailures.Add(problem);
			}
			if(!setTablesAdopted.Contains(table)) {
				result.ListLines.Add("Program permissions: "+table+" missing (see the failures).");
				return;
			}
			if(setTablesOriginal.Contains(table)) {
				long countOriginal=db.ScalarLong("SELECT COUNT(*) FROM `"+original+"`.`"+table+"`");
				long countAdopted=db.ScalarLong("SELECT COUNT(*) FROM `"+adopted+"`.`"+table+"`");
				if(countOriginal!=countAdopted) {
					result.ListFailures.Add("The program's permission table ("+table+") had "+countOriginal+" row(s) and has "+countAdopted+"; adoption leaves a table it "
						+"finds alone.");
				}
				result.ListLines.Add("Program permissions: "+table+" was there before, "+countAdopted+" row(s)"
					+(result.ListFailures.Count==countFailuresBefore ? ", unchanged." : " (see the failures)."));
				return;
			}
			List<(string describe,string permName)> listExpected=new List<(string describe,string permName)>();
			//The routine maintenance grant step's rows: Maintenance Setup and Maintenance Record Completion (FKey 0, no date limit) for the planned
			//Security Admin groups.
			List<MaintPermissionGrants.Grant> listMaintGrants=result.PlanMaintGrants?.ListGrants??new List<MaintPermissionGrants.Grant>();
			listExpected.AddRange(listMaintGrants.Select(x => (new Migration26_1Plan.GroupPermRow { UserGroupNum=x.UserGroupNum,FKey=0,NewerDate=DateTime.MinValue,
				NewerDays=0 }.Describe((int)x.PermType),PermNameMaintenanceGrants)));
			//The Image Adjust Presets grant step's rows: Image Adjust Presets (FKey 0, no date limit) for the planned Setup groups.
			List<ImageAdjustPresetGrants.Grant> listImageAdjustGrants=result.PlanImageAdjustGrants?.ListGrants??new List<ImageAdjustPresetGrants.Grant>();
			listExpected.AddRange(listImageAdjustGrants.Select(x => (new Migration26_1Plan.GroupPermRow { UserGroupNum=x.UserGroupNum,FKey=0,NewerDate=DateTime.MinValue,
				NewerDays=0 }.Describe((int)x.PermType),PermNameImageAdjustGrants)));
			//The OpenPMS API permission grant step's rows: CommContacts, WorkflowSetup and AnalyticsDrillDown (FKey 0, no date limit) for the planned
			//user groups.
			List<ApiPermissionGrants.Grant> listApiPermGrants=result.PlanApiPermGrants?.ListGrants??new List<ApiPermissionGrants.Grant>();
			listExpected.AddRange(listApiPermGrants.Select(x => (new Migration26_1Plan.GroupPermRow { UserGroupNum=x.UserGroupNum,FKey=0,NewerDate=DateTime.MinValue,
				NewerDays=0 }.Describe((int)x.PermType),PermNameApiPermGrants)));
			//The Listen to Call Recordings grant step's rows: CallRecordingListen (FKey 0, no date limit) for the planned Security Admin groups.
			List<ApiPermissionGrants.Grant> listListenGrants=result.PlanApiPermGrants?.ListListenGrants??new List<ApiPermissionGrants.Grant>();
			listExpected.AddRange(listListenGrants.Select(x => (new Migration26_1Plan.GroupPermRow { UserGroupNum=x.UserGroupNum,FKey=0,NewerDate=DateTime.MinValue,
				NewerDays=0 }.Describe((int)x.PermType),PermNameListenGrants)));
			//The Patient Services Setup grant step's rows: PatientServicesSetup (FKey 0, no date limit) for the planned Setup groups.
			List<ApiPermissionGrants.Grant> listPatientServicesGrants=result.PlanApiPermGrants?.ListPatientServicesGrants??new List<ApiPermissionGrants.Grant>();
			listExpected.AddRange(listPatientServicesGrants.Select(x => (new Migration26_1Plan.GroupPermRow { UserGroupNum=x.UserGroupNum,FKey=0,
				NewerDate=DateTime.MinValue,NewerDays=0 }.Describe((int)x.PermType),PermNamePatientServicesGrants)));
			//The Email Delete grant step's rows: EmailMessageDelete (FKey 0, no date limit) for every user group.
			List<ApiPermissionGrants.Grant> listEmailDeleteGrants=result.PlanApiPermGrants?.ListEmailDeleteGrants??new List<ApiPermissionGrants.Grant>();
			listExpected.AddRange(listEmailDeleteGrants.Select(x => (new Migration26_1Plan.GroupPermRow { UserGroupNum=x.UserGroupNum,FKey=0,
				NewerDate=DateTime.MinValue,NewerDays=0 }.Describe((int)x.PermType),PermNameEmailDeleteGrants)));
			int countExpected=listExpected.Count;
			List<object[]> listRows=db.Rows("SELECT ForkGroupPermNum,UserGroupNum,PermType,FKey,NewerDate,NewerDays FROM `"+adopted+"`.`"+table+"` ORDER BY ForkGroupPermNum");
			foreach(Migration26_1Plan.GroupPermRow row in listRows.Select(Migration26_1Plan.ToGroupPermRow)) {
				string describe=row.Describe(row.PermType);
				int index=listExpected.FindIndex(x => x.describe==describe);
				if(index<0) {
					result.ListFailures.Add(table+" row "+row.GroupPermNum+" ("+describe+") is not one of the grants migration-preview lists for "+original
						+"; the fork migration writes only the routine maintenance, Image Adjust Presets, OpenPMS API permission, Listen to Call Recordings, "
						+"Patient Services Setup and Email Delete grants there.");
					continue;
				}
				string permName=listExpected[index].permName;
				if(permName==PermNameMaintenanceGrants) {
					result.CountMaintGrantsAdded++;
				}
				else if(permName==PermNameImageAdjustGrants) {
					result.CountImageAdjustGrantsAdded++;
				}
				else if(permName==PermNameApiPermGrants) {
					result.CountApiPermGrantsAdded++;
				}
				else if(permName==PermNameListenGrants) {
					result.CountListenGrantsAdded++;
				}
				else if(permName==PermNamePatientServicesGrants) {
					result.CountPatientServicesGrantsAdded++;
				}
				else if(permName==PermNameEmailDeleteGrants) {
					result.CountEmailDeleteGrantsAdded++;
				}
				listExpected.RemoveAt(index);
			}
			foreach((string describe,string permName) expected in listExpected) {
				result.ListFailures.Add("No "+table+" row holds the planned grant ("+expected.describe+").");
			}
			result.IsProgramPermissionsAdded=true;
			bool isClean=result.ListFailures.Count==countFailuresBefore;
			List<string> listParts=new List<string>();
			if(listMaintGrants.Count>0) {
				listParts.Add(string.Join(" and ",MaintPermissionGrants.ArrayPermTypes)+" for the user groups with Security Admin: "+result.CountMaintGrantsAdded
					+" of the "+listMaintGrants.Count+" planned row(s)");
			}
			if(listImageAdjustGrants.Count>0) {
				listParts.Add(string.Join(" and ",ImageAdjustPresetGrants.ArrayPermTypes)+" for the user groups with Setup: "+result.CountImageAdjustGrantsAdded
					+" of the "+listImageAdjustGrants.Count+" planned row(s)");
			}
			if(listApiPermGrants.Count>0) {
				listParts.Add(string.Join(", ",ApiPermissionGrants.ArrayPermTypes)+" for the user groups with their stand-in permissions: "+result.CountApiPermGrantsAdded
					+" of the "+listApiPermGrants.Count+" planned row(s)");
			}
			if(listListenGrants.Count>0) {
				listParts.Add(CallRecordingListenGrant.PERM_TYPE+" for the user groups with Security Admin: "+result.CountListenGrantsAdded+" of the "
					+listListenGrants.Count+" planned row(s)");
			}
			if(listPatientServicesGrants.Count>0) {
				listParts.Add(PatientServicesSetupGrant.PERM_TYPE+" for the user groups with Setup: "+result.CountPatientServicesGrantsAdded+" of the "
					+listPatientServicesGrants.Count+" planned row(s)");
			}
			if(listEmailDeleteGrants.Count>0) {
				listParts.Add(EmailMessageDeleteGrant.PERM_TYPE+" for every user group: "+result.CountEmailDeleteGrantsAdded+" of the "
					+listEmailDeleteGrants.Count+" planned row(s)");
			}
			result.ListLines.Add("Program permissions: "+table+" added (step "+ForkPermissionTables.LEVEL+"), "
				+(countExpected==0 ? "no grant planned" : string.Join("; ",listParts)+" (FKey 0, no date limit), as migration-preview lists")
				+(isClean ? "; no other row, and no grant of the program's own permissions left in grouppermission." : " (see the failures)."));
		}

		///<summary>The name under which the expected grants list the UDS+ report row step's Reports grants (not a permission the seed step grants).</summary>
		private const string PermNameUdsPlusReports="UdsPlusReports";
		///<summary>The name under which the expected grants list the routine maintenance grant step's rows (MaintenanceGrantPlan).</summary>
		private const string PermNameMaintenanceGrants="MaintenanceGrants";
		///<summary>The name under which the expected grants list the Image Adjust Presets grant step's rows (ImageAdjustGrantPlan).</summary>
		private const string PermNameImageAdjustGrants="ImageAdjustGrants";
		///<summary>The name under which the expected grants list the OpenPMS API permission grant step's rows (ApiPermissionGrantPlan).</summary>
		private const string PermNameApiPermGrants="ApiPermGrants";
		///<summary>The name under which the expected grants list the Listen to Call Recordings grant step's rows (ApiPermissionGrantPlan).</summary>
		private const string PermNameListenGrants="ListenGrants";
		///<summary>The name under which the expected grants list the Patient Services Setup grant step's rows (ApiPermissionGrantPlan).</summary>
		private const string PermNamePatientServicesGrants="PatientServicesGrants";
		///<summary>The name under which the expected grants list the Email Delete grant step's rows (ApiPermissionGrantPlan).</summary>
		private const string PermNameEmailDeleteGrants="EmailDeleteGrants";

		///<summary>The columns whose stored values the 25.4 and 26.1 steps change with their definition (Migration26_1Plan.ArrayValueChangingColumns):
		///claimpayment.Note only from NULL to an empty string, as many as migration-preview counts; insverify and insverifyhist.DateLastAssigned only from a
		///date to that date at midnight.</summary>
		///<summary>The Insurance History step (InsHistCodeGroupsStep, M2-HIST), as migration-preview plans it from the original (InsHistCodeGroupPlan):
		///each planned group keeps its row and every column but ProcCodes, which holds the planned codes, and the three 26.1 history columns, which hold
		///the planned ShowInHistory, HistProcCode and IsPerioFourQuads; each planned new group is one added row with exactly the planned values. No other
		///codegroup row may change, be added or go. The 26.1 columns of the other rows are held to their defaults by CheckNewTablesAndColumns.</summary>
		private static void CheckCodeGroup(Db db,string original,string adopted,Result result) {
			bool hasOriginal=Migration26_1Plan.HasTable(db,original,"codegroup");
			bool hasAdopted=Migration26_1Plan.HasTable(db,adopted,"codegroup");
			if(!hasOriginal || !hasAdopted) {
				if(hasOriginal || hasAdopted) {
					result.ListFailures.Add("codegroup is missing from "+(hasOriginal ? adopted : original)+".");
				}
				result.ListLines.Add("codegroup: no such table"+(hasOriginal==hasAdopted ? " in either database." : " in one of them (see the failures)."));
				return;
			}
			InsHistCodeGroupsMigration.MigrationPlan plan=result.PlanInsHist.Migration;
			List<CodeGroup> listUpdated=plan.IsRun ? plan.ListUpdated : new List<CodeGroup>();
			List<CodeGroup> listAddedPlanned=plan.IsRun ? plan.ListAdded : new List<CodeGroup>();
			int countFailuresBefore=result.ListFailures.Count;
			foreach(string column in InsHistCodeGroupPlan.ArrayHistoryColumns.Where(x => !ColumnExists(db,adopted,"codegroup",x))) {
				result.ListFailures.Add("codegroup."+column+" is missing from "+adopted+"; the Open Dental 26.1 schema step adds it.");
			}
			if(result.ListFailures.Count>countFailuresBefore) {
				result.ListLines.Add("codegroup: not compared (see the failures).");
				return;
			}
			RowComparer.TableDiff diff=RowComparer.Compare(db,original,adopted,"codegroup");
			List<string> listColumnsOther=diff.ListColumnsInOneOnly.Where(x => !InsHistCodeGroupPlan.ArrayHistoryColumns.Contains(x,StringComparer.OrdinalIgnoreCase)
				|| ColumnExists(db,original,"codegroup",x)).ToList();
			if(listColumnsOther.Count>0) {
				result.ListFailures.Add("codegroup columns differ: "+string.Join(", ",listColumnsOther)+"; the 26.1 schema step adds only "
					+string.Join(", ",InsHistCodeGroupPlan.ArrayHistoryColumns)+".");
			}
			if(diff.CountOnlyFirst>0) {
				result.ListFailures.Add(diff.CountOnlyFirst+" codegroup row(s) of "+original+" are missing (CodeGroupNum "+string.Join(", ",diff.ListOnlyFirst.Take(20))
					+"); the fork migration removes no code group.");
			}
			if(diff.CountChanged>diff.ListChanged.Count || diff.CountOnlySecond>diff.ListOnlySecond.Count) {
				result.ListFailures.Add("Too many codegroup rows changed ("+diff.CountChanged+") or added ("+diff.CountOnlySecond+"); the Insurance History step changes "
					+listUpdated.Count+" and adds "+listAddedPlanned.Count+" on this database.");
			}
			Dictionary<long,CodeGroup> dictUpdated=listUpdated.ToDictionary(x => x.CodeGroupNum);
			//Planned groups with a failure: not counted as marked.
			HashSet<long> setWrong=new HashSet<long>();
			//Common columns: only the planned groups' ProcCodes, and (when the original already had them) their history columns.
			foreach(RowComparer.ChangedRow changed in diff.ListChanged) {
				if(!dictUpdated.TryGetValue(changed.Key,out CodeGroup codeGroupPlanned)) {
					result.ListFailures.Add("codegroup row "+changed.Key+" changed ("+string.Join(", ",changed.ListColumns)+"); the Insurance History step changes only the "
						+"code groups migration-preview lists for "+original+".");
					continue;
				}
				List<string> listColumnsWrong=changed.ListColumns.Where(x => !string.Equals(x,"ProcCodes",StringComparison.OrdinalIgnoreCase)
					&& !InsHistCodeGroupPlan.ArrayHistoryColumns.Contains(x,StringComparer.OrdinalIgnoreCase)).ToList();
				if(listColumnsWrong.Count>0) {
					result.ListFailures.Add("codegroup row "+changed.Key+" ('"+codeGroupPlanned.GroupName+"'): "+string.Join(", ",listColumnsWrong)+" changed; the Insurance "
						+"History step changes only ProcCodes and the three history columns there.");
					setWrong.Add(changed.Key);
				}
			}
			foreach(CodeGroup codeGroupPlanned in listUpdated) {
				List<object[]> listRows=db.Rows("SELECT ProcCodes,ShowInHistory,HistProcCode,IsPerioFourQuads FROM `"+adopted+"`.codegroup WHERE CodeGroupNum="
					+codeGroupPlanned.CodeGroupNum.ToString(CultureInfo.InvariantCulture));
				if(listRows.Count==0) {
					continue;//Reported as missing above.
				}
				result.SetCodeGroupNumsPlanned.Add(codeGroupPlanned.CodeGroupNum);//Its 26.1 columns are checked here, not against their defaults.
				List<string> listWrong=CompareCodeGroupValues(listRows[0],codeGroupPlanned);
				if(listWrong.Count>0) {
					result.ListFailures.Add("codegroup row "+codeGroupPlanned.CodeGroupNum+" ('"+codeGroupPlanned.GroupName+"') holds "+string.Join(", ",listWrong)
						+"; the Insurance History step writes what migration-preview lists.");
					continue;
				}
				if(!setWrong.Contains(codeGroupPlanned.CodeGroupNum)) {
					result.ListCodeGroupsMarked.Add("'"+codeGroupPlanned.GroupName+"' (CodeGroupNum "+codeGroupPlanned.CodeGroupNum+")");
				}
			}
			//Added rows: one per planned new group, with exactly its values.
			List<CodeGroup> listAddedLeft=listAddedPlanned.ToList();
			foreach(long codeGroupNum in diff.ListOnlySecond) {
				result.SetCodeGroupNumsPlanned.Add(codeGroupNum);//An added row is checked here: as planned, or reported.
				object[] row=db.Rows("SELECT ProcCodes,ShowInHistory,HistProcCode,IsPerioFourQuads,GroupName,ItemOrder,CodeGroupFixed,IsHidden,ShowInAgeLimit,"
					+"ShowInFrequency,ShowInOther FROM `"+adopted+"`.codegroup WHERE CodeGroupNum="+codeGroupNum.ToString(CultureInfo.InvariantCulture))[0];
				CodeGroup codeGroupMatch=listAddedLeft.FirstOrDefault(x => CompareCodeGroupValues(row,x,isAdded:true).Count==0);
				if(codeGroupMatch==null) {
					result.ListFailures.Add("codegroup row "+codeGroupNum+" ('"+Convert.ToString(row[4],CultureInfo.InvariantCulture)+"') was added; the Insurance History step "
						+"adds only the code group(s) migration-preview lists"+(listAddedPlanned.Count==0 ? " (none on this database)" : ", with the values it lists")+".");
					continue;
				}
				listAddedLeft.Remove(codeGroupMatch);
				result.ListCodeGroupNumsAdded.Add(codeGroupNum);
			}
			foreach(CodeGroup codeGroupPlanned in listAddedLeft) {
				result.ListFailures.Add("No codegroup row was added for the planned code group '"+codeGroupPlanned.GroupName+"' ("+codeGroupPlanned.CodeGroupFixed
					+", ItemOrder "+codeGroupPlanned.ItemOrder+").");
			}
			bool isClean=result.ListFailures.Count==countFailuresBefore;
			if(isClean && listUpdated.Count==0 && listAddedPlanned.Count==0) {
				result.ListLines.Add("codegroup: identical row by row apart from the 26.1 columns (migration-preview lists no change).");
				return;
			}
			if(listUpdated.Count==0) {
				result.ListLines.Add("codegroup: "+result.ListCodeGroupNumsAdded.Count+" of the "+listAddedPlanned.Count+" planned code group(s) used only for Insurance "
					+"History added with the planned values"
					+(result.ListCodeGroupNumsAdded.Count==0 ? "" : " (CodeGroupNum "+string.Join(", ",result.ListCodeGroupNumsAdded)+")")
					+(isClean ? "; no existing row or column changed, none removed." : " (see the failures)."));
				return;
			}
			result.ListLines.Add("codegroup: "+result.ListCodeGroupsMarked.Count+" of the "+listUpdated.Count+" code group(s) migration-preview lists marked Show In "
				+"History as planned, ProcCodes and the history columns only"+(result.ListCodeGroupsMarked.Count==0 ? "" : " ("+string.Join(", ",result.ListCodeGroupsMarked)+")")
				+"; "+result.ListCodeGroupNumsAdded.Count+" of the "+listAddedPlanned.Count+" planned code group(s) added with the planned values"
				+(result.ListCodeGroupNumsAdded.Count==0 ? "" : " (CodeGroupNum "+string.Join(", ",result.ListCodeGroupNumsAdded)+")")
				+(isClean ? "; no other row or column changed, none removed." : " (see the failures)."));
		}

		///<summary>The values of an adopted codegroup row (ProcCodes, ShowInHistory, HistProcCode, IsPerioFourQuads, then for an added row GroupName,
		///ItemOrder, CodeGroupFixed, IsHidden, ShowInAgeLimit, ShowInFrequency, ShowInOther) that differ from the planned group, each as "column value
		///(planned: value)". Text is compared byte for byte.</summary>
		private static List<string> CompareCodeGroupValues(object[] row,CodeGroup codeGroupPlanned,bool isAdded=false) {
			List<string> listWrong=new List<string>();
			void Compare(string column,object value,string expected) {
				string actual=value is bool isTrue ? (isTrue ? "1" : "0") : Convert.ToString(value,CultureInfo.InvariantCulture)??"";
				if(!string.Equals(actual,expected,StringComparison.Ordinal)) {
					listWrong.Add(column+" '"+actual+"' (planned: '"+expected+"')");
				}
			}
			Compare("ProcCodes",row[0],codeGroupPlanned.ProcCodes??"");
			Compare("ShowInHistory",row[1],codeGroupPlanned.ShowInHistory ? "1" : "0");
			Compare("HistProcCode",row[2],codeGroupPlanned.HistProcCode??"");
			Compare("IsPerioFourQuads",row[3],codeGroupPlanned.IsPerioFourQuads ? "1" : "0");
			if(isAdded) {
				Compare("GroupName",row[4],codeGroupPlanned.GroupName??"");
				Compare("ItemOrder",row[5],codeGroupPlanned.ItemOrder.ToString(CultureInfo.InvariantCulture));
				Compare("CodeGroupFixed",row[6],((int)codeGroupPlanned.CodeGroupFixed).ToString(CultureInfo.InvariantCulture));
				Compare("IsHidden",row[7],"0");
				Compare("ShowInAgeLimit",row[8],"0");
				Compare("ShowInFrequency",row[9],"0");
				Compare("ShowInOther",row[10],"0");
			}
			return listWrong;
		}

		///<summary>The DXC Patient Credit Score step (DxcCreditScoreRemovedStep, B-SHELL) and the Trojan Express Collect step
		///(TrojanExpressCollectRemovedStep, P262-LINKS), as migration-preview plans them from the original (DxcCreditScorePlan,
		///TrojanExpressCollectPlan): each planned program row of those discontinued links changes only Enabled, to 0. No other program row or column
		///may change, and no program row may be added or go (the steps keep the rows). allowed-differences.adoption.json allows program.Enabled as a
		///whole column.</summary>
		private static void CheckProgram(Db db,string original,string adopted,Result result) {
			string table=DxcCreditScorePlan.TABLE_PROGRAM;
			bool hasOriginal=Migration26_1Plan.HasTable(db,original,table);
			bool hasAdopted=Migration26_1Plan.HasTable(db,adopted,table);
			if(!hasOriginal || !hasAdopted) {
				if(hasOriginal || hasAdopted) {
					result.ListFailures.Add("program is missing from "+(hasOriginal ? adopted : original)+".");
				}
				result.ListLines.Add("program: no such table"+(hasOriginal==hasAdopted ? " in either database." : " in one of them (see the failures)."));
				return;
			}
			List<DxcCreditScoreRemoved.ProgramRow> listPlanned=result.PlanDxc.Rows.ListProgramsDisabled;
			List<DxcCreditScoreRemoved.ProgramRow> listPlannedTrojan=result.PlanTrojan==null ? new List<DxcCreditScoreRemoved.ProgramRow>()
				: result.PlanTrojan.Rows.ListProgramsDisabled;
			string nameTrojan=TrojanExpressCollectRemoved.LINK_NAME;
			int countFailuresBefore=result.ListFailures.Count;
			RowComparer.TableDiff diff=RowComparer.Compare(db,original,adopted,table);
			if(diff.ListColumnsInOneOnly.Count>0) {
				result.ListFailures.Add("program columns differ: "+string.Join(", ",diff.ListColumnsInOneOnly)+"; the fork migration changes no program column's definition.");
			}
			if(diff.CountOnlyFirst>0) {
				result.ListFailures.Add("program row(s) of "+original+" are missing (ProgramNum "+string.Join(", ",diff.ListOnlyFirst.Take(20))+"); the DXC Patient Credit Score "
					+"and "+nameTrojan+" steps keep their program rows, and no other step removes one.");
			}
			if(diff.CountOnlySecond>0) {
				result.ListFailures.Add("program row(s) were added (ProgramNum "+string.Join(", ",diff.ListOnlySecond.Take(20))+"); the fork migration adds no program row to an "
					+"Open Dental 25.3.48 database.");
			}
			if(diff.CountChanged>diff.ListChanged.Count) {
				result.ListFailures.Add(diff.CountChanged+" program rows changed; the DXC Patient Credit Score and "+nameTrojan+" steps disable "
					+(listPlanned.Count+listPlannedTrojan.Count)+".");
			}
			Dictionary<long,DxcCreditScoreRemoved.ProgramRow> dictPlanned=listPlanned.ToDictionary(x => x.ProgramNum);
			Dictionary<long,DxcCreditScoreRemoved.ProgramRow> dictPlannedTrojan=listPlannedTrojan.ToDictionary(x => x.ProgramNum);
			foreach(RowComparer.ChangedRow changed in diff.ListChanged) {
				bool isDxc=dictPlanned.ContainsKey(changed.Key);
				if(!isDxc && !dictPlannedTrojan.ContainsKey(changed.Key)) {
					result.ListFailures.Add("program row "+changed.Key+" changed ("+string.Join(", ",changed.ListColumns)+"); the fork migration changes only the DXC Patient "
						+"Credit Score row(s) migration-preview lists for "+original+" and the "+nameTrojan+" row(s) it lists, Enabled only.");
					continue;
				}
				string nameLink=isDxc ? "DXC Patient Credit Score" : nameTrojan;
				long enabledNew=Convert.ToInt64(db.Scalar("SELECT Enabled FROM `"+adopted+"`.program WHERE ProgramNum="+changed.Key.ToString(CultureInfo.InvariantCulture)),
					CultureInfo.InvariantCulture);
				if(changed.ListColumns.Count!=1 || !string.Equals(changed.ListColumns[0],DxcCreditScorePlan.COLUMN_ENABLED,StringComparison.OrdinalIgnoreCase)
					|| enabledNew!=0)
				{
					result.ListFailures.Add("program row "+changed.Key+" (the "+nameLink+" link): "+string.Join(", ",changed.ListColumns)+" changed (Enabled now "
						+enabledNew+"); the fork migration only sets Enabled to 0 there.");
					continue;
				}
				if(isDxc) {
					result.ListProgramNumsDisabled.Add(changed.Key);
				}
				else {
					result.ListProgramNumsDisabledTrojan.Add(changed.Key);
				}
			}
			foreach(DxcCreditScoreRemoved.ProgramRow row in listPlanned.Where(x => !diff.ListChanged.Any(y => y.Key==x.ProgramNum))) {
				result.ListFailures.Add("program row "+row.ProgramNum+" (the DXC Patient Credit Score link) was not disabled, though the fork migration disables it.");
			}
			foreach(DxcCreditScoreRemoved.ProgramRow row in listPlannedTrojan.Where(x => !diff.ListChanged.Any(y => y.Key==x.ProgramNum))) {
				result.ListFailures.Add("program row "+row.ProgramNum+" (the "+nameTrojan+" link) was not disabled, though the fork migration disables it.");
			}
			bool isClean=result.ListFailures.Count==countFailuresBefore;
			if(isClean && listPlanned.Count==0 && listPlannedTrojan.Count==0) {
				result.ListLines.Add("program: identical row by row (migration-preview lists no change).");
				return;
			}
			List<string> listParts=new List<string>();
			if(listPlanned.Count>0 || listPlannedTrojan.Count==0) {
				listParts.Add(DescribeLinkRows(result.ListProgramNumsDisabled,listPlanned.Count,"DXC Patient Credit Score row(s)","disabled, Enabled only","ProgramNum"));
			}
			if(listPlannedTrojan.Count>0) {
				listParts.Add(DescribeLinkRows(result.ListProgramNumsDisabledTrojan,listPlannedTrojan.Count,nameTrojan+" row(s)","disabled, Enabled only","ProgramNum"));
			}
			result.ListLines.Add("program: "+string.Join("; ",listParts)+(isClean ? "; no other row or column changed, none added or removed." : " (see the failures)."));
		}

		///<summary>The program property description step (ProgramPropertyDescRenameStep, UI-BRAND-2), as migration-preview plans it from the original
		///(ProgramPropertyDescPlan): each planned programproperty row changes only PropertyDesc, to the planned text. No other programproperty row or
		///column may change, and no row may be added or go. allowed-differences.adoption.json allows programproperty.PropertyDesc as a whole column.
		///</summary>
		private static void CheckProgramProperty(Db db,string original,string adopted,Result result) {
			string table=ProgramPropertyDescPlan.TABLE_PROGRAMPROPERTY;
			bool hasOriginal=Migration26_1Plan.HasTable(db,original,table);
			bool hasAdopted=Migration26_1Plan.HasTable(db,adopted,table);
			if(!hasOriginal || !hasAdopted) {
				if(hasOriginal || hasAdopted) {
					result.ListFailures.Add("programproperty is missing from "+(hasOriginal ? adopted : original)+".");
				}
				result.ListLines.Add("programproperty: no such table"+(hasOriginal==hasAdopted ? " in either database." : " in one of them (see the failures)."));
				return;
			}
			List<ProgramPropertyDescRenames.RenamedRow> listPlanned=result.PlanPropertyDescs==null ? new List<ProgramPropertyDescRenames.RenamedRow>()
				: result.PlanPropertyDescs.Rows.ListRenamed;
			int countFailuresBefore=result.ListFailures.Count;
			RowComparer.TableDiff diff=RowComparer.Compare(db,original,adopted,table);
			if(diff.ListColumnsInOneOnly.Count>0) {
				result.ListFailures.Add("programproperty columns differ: "+string.Join(", ",diff.ListColumnsInOneOnly)+"; the fork migration changes no programproperty "
					+"column's definition.");
			}
			if(diff.CountOnlyFirst>0) {
				result.ListFailures.Add("programproperty row(s) of "+original+" are missing (ProgramPropertyNum "+string.Join(", ",diff.ListOnlyFirst.Take(20))+"); the "
					+"fork migration removes no programproperty row.");
			}
			if(diff.CountOnlySecond>0) {
				result.ListFailures.Add("programproperty row(s) were added (ProgramPropertyNum "+string.Join(", ",diff.ListOnlySecond.Take(20))+"); the fork migration "
					+"adds no programproperty row to an Open Dental 25.3.48 database.");
			}
			if(diff.CountChanged>diff.ListChanged.Count) {
				result.ListFailures.Add(diff.CountChanged+" programproperty rows changed; the program property description step renames "+listPlanned.Count+".");
			}
			Dictionary<long,ProgramPropertyDescRenames.RenamedRow> dictPlanned=listPlanned.ToDictionary(x => x.Row.ProgramPropertyNum);
			foreach(RowComparer.ChangedRow changed in diff.ListChanged) {
				if(!dictPlanned.TryGetValue(changed.Key,out ProgramPropertyDescRenames.RenamedRow renamedRow)) {
					result.ListFailures.Add("programproperty row "+changed.Key+" changed ("+string.Join(", ",changed.ListColumns)+"); the fork migration renames only the "
						+"row(s) migration-preview lists for "+original+", PropertyDesc only.");
					continue;
				}
				string descNew=Convert.ToString(db.Scalar("SELECT PropertyDesc FROM `"+adopted+"`.programproperty WHERE ProgramPropertyNum="
					+changed.Key.ToString(CultureInfo.InvariantCulture)),CultureInfo.InvariantCulture);
				if(changed.ListColumns.Count!=1 || !string.Equals(changed.ListColumns[0],ProgramPropertyDescPlan.COLUMN_PROPERTYDESC,StringComparison.OrdinalIgnoreCase)
					|| descNew!=renamedRow.DescNew)
				{
					result.ListFailures.Add("programproperty row "+changed.Key+" (the "+renamedRow.ProgName+" link): "+string.Join(", ",changed.ListColumns)+" changed "
						+"(PropertyDesc now '"+descNew+"'); the fork migration only renames its PropertyDesc to '"+renamedRow.DescNew+"'.");
					continue;
				}
				result.ListProgramPropertyNumsRenamed.Add(changed.Key);
			}
			foreach(ProgramPropertyDescRenames.RenamedRow row in listPlanned.Where(x => !diff.ListChanged.Any(y => y.Key==x.Row.ProgramPropertyNum))) {
				result.ListFailures.Add("programproperty row "+row.Row.ProgramPropertyNum+" (the "+row.ProgName+" link) was not renamed, though the fork migration "
					+"renames it.");
			}
			bool isClean=result.ListFailures.Count==countFailuresBefore;
			if(isClean && listPlanned.Count==0) {
				result.ListLines.Add("programproperty: identical row by row (migration-preview lists no change).");
				return;
			}
			result.ListLines.Add("programproperty: "+DescribeLinkRows(result.ListProgramPropertyNumsRenamed,listPlanned.Count,"Dental Studio and Podium row(s)",
				"renamed, PropertyDesc only","ProgramPropertyNum")+(isClean ? "; no other row or column changed, none added or removed." : " (see the failures)."));
		}

		///<summary>The OpenPMS API clearinghouse step (2026121401), as migration-preview plans it from the original (OpenPmsApiClearinghousePlan): one
		///clearinghouse row added with the step's values (the practice's own, HqClearinghouseNum its own number) when the original has no row of the
		///API's connection, none otherwise; no row changes or goes; both defaults then name the practice's row of the connection. allowed-differences.
		///adoption.json allows clearinghouse as a whole table.</summary>
		private static void CheckClearinghouse(Db db,string original,string adopted,Result result) {
			string table=OpenPmsApiClearinghousePlan.TABLE_CLEARINGHOUSE;
			bool hasOriginal=Migration26_1Plan.HasTable(db,original,table);
			bool hasAdopted=Migration26_1Plan.HasTable(db,adopted,table);
			if(!hasOriginal || !hasAdopted) {
				if(hasOriginal || hasAdopted) {
					result.ListFailures.Add("clearinghouse is missing from "+(hasOriginal ? adopted : original)+".");
				}
				result.ListLines.Add("clearinghouse: no such table"+(hasOriginal==hasAdopted ? " in either database." : " in one of them (see the failures)."));
				return;
			}
			int countFailuresBefore=result.ListFailures.Count;
			bool isAdding=result.PlanApiClearinghouse!=null && result.PlanApiClearinghouse.IsAdding;
			RowComparer.TableDiff diff=RowComparer.Compare(db,original,adopted,table);
			if(diff.ListColumnsInOneOnly.Count>0) {
				result.ListFailures.Add("clearinghouse columns differ: "+string.Join(", ",diff.ListColumnsInOneOnly)+"; the fork migration changes no clearinghouse "
					+"column's definition.");
			}
			if(diff.CountOnlyFirst>0) {
				result.ListFailures.Add("clearinghouse row(s) of "+original+" are missing (ClearinghouseNum "+string.Join(", ",diff.ListOnlyFirst.Take(20))+"); the fork "
					+"migration removes no clearinghouse row.");
			}
			if(diff.CountChanged>0) {
				result.ListFailures.Add("clearinghouse row(s) changed (ClearinghouseNum "+string.Join(", ",diff.ListChanged.Take(20).Select(x => x.Key))+"); the fork "
					+"migration changes no clearinghouse row.");
			}
			if(diff.CountOnlySecond!=(isAdding ? 1 : 0)) {
				result.ListFailures.Add(diff.CountOnlySecond+" clearinghouse row(s) added (ClearinghouseNum "+string.Join(", ",diff.ListOnlySecond.Take(20))+"); the "
					+"OpenPMS API clearinghouse step adds "+(isAdding ? "one" : "none, as "+original+" has one")+".");
			}
			else if(isAdding) {
				long clearinghouseNum=diff.ListOnlySecond[0];
				string num=clearinghouseNum.ToString(CultureInfo.InvariantCulture);
				object[] row=db.Rows("SELECT "+string.Join(",",OpenPmsApiClearinghousePlan.DictAddedValues.Keys.Concat(new[] { "HqClearinghouseNum" }))
					+" FROM `"+adopted+"`.clearinghouse WHERE ClearinghouseNum="+num)[0];
				List<string> listWrong=new List<string>();
				int i=0;
				foreach(KeyValuePair<string,string> pair in OpenPmsApiClearinghousePlan.DictAddedValues) {
					string value=row[i]==null || row[i] is DBNull ? "" : Convert.ToString(row[i],CultureInfo.InvariantCulture);
					if(value!=pair.Value) {
						listWrong.Add(pair.Key);
					}
					i++;
				}
				if(Convert.ToString(row[i],CultureInfo.InvariantCulture)!=num) {
					listWrong.Add("HqClearinghouseNum");
				}
				if(listWrong.Count>0) {
					result.ListFailures.Add("clearinghouse row "+num+" was added with other values than the OpenPMS API clearinghouse step's ("+string.Join(", ",listWrong)+").");
				}
			}
			string apiNum=OpenPmsApiClearinghousePlan.GetApiClearinghouseNum(db,adopted).ToString(CultureInfo.InvariantCulture);
			foreach(string prefName in OpenPmsApiClearinghousePlan.ArrayPrefNames) {
				List<object[]> listRows=db.Rows("SELECT ValueString FROM `"+adopted+"`.preference WHERE PrefName='"+prefName+"'");
				string value=listRows.Count==0 ? "" : Convert.ToString(listRows[0][0],CultureInfo.InvariantCulture);
				if(listRows.Count>0 && value!=apiNum) {
					result.ListFailures.Add("Preference "+prefName+" is "+value+"; the OpenPMS API clearinghouse step makes the practice's OpenPMS API clearinghouse ("
						+apiNum+") the default.");
				}
			}
			bool isClean=result.ListFailures.Count==countFailuresBefore;
			result.ListLines.Add("clearinghouse: "+(isAdding ? "the OpenPMS API clearinghouse added ("+apiNum+") with the step's values" : "no row added (the original "
				+"has the OpenPMS API clearinghouse, "+apiNum+")")+", the dental and eligibility defaults naming it"
				+(isClean ? "; no other row changed, none removed." : " (see the failures)."));
		}

		///<summary>"n of the m {what} migration-preview lists {done} ({key} a, b)", the summary of one discontinued link's planned rows.</summary>
		private static string DescribeLinkRows(List<long> listFound,int countPlanned,string what,string done,string key) {
			return listFound.Count+" of the "+countPlanned+" "+what+" migration-preview lists "+done
				+(listFound.Count==0 ? "" : " ("+key+" "+string.Join(", ",listFound)+")");
		}

		///<summary>The toolbar buttons of the DXC Patient Credit Score and Trojan Express Collect steps, as migration-preview plans them from the original
		///(DxcCreditScorePlan, TrojanExpressCollectPlan): each planned toolbutitem row is deleted. No other toolbutitem row may go, change or be added.
		///allowed-differences.adoption.json allows toolbutitem as a whole table (a deleted row changes every column checksum).</summary>
		private static void CheckToolButItem(Db db,string original,string adopted,Result result) {
			string table=DxcCreditScorePlan.TABLE_TOOLBUTITEM;
			bool hasOriginal=Migration26_1Plan.HasTable(db,original,table);
			bool hasAdopted=Migration26_1Plan.HasTable(db,adopted,table);
			if(!hasOriginal || !hasAdopted) {
				if(hasOriginal || hasAdopted) {
					result.ListFailures.Add("toolbutitem is missing from "+(hasOriginal ? adopted : original)+".");
				}
				result.ListLines.Add("toolbutitem: no such table"+(hasOriginal==hasAdopted ? " in either database." : " in one of them (see the failures)."));
				return;
			}
			List<DxcCreditScoreRemoved.ToolButItemRow> listPlanned=result.PlanDxc.Rows.ListButtonsDeleted;
			List<DxcCreditScoreRemoved.ToolButItemRow> listPlannedTrojan=result.PlanTrojan==null ? new List<DxcCreditScoreRemoved.ToolButItemRow>()
				: result.PlanTrojan.Rows.ListButtonsDeleted;
			string nameTrojan=TrojanExpressCollectRemoved.LINK_NAME;
			int countFailuresBefore=result.ListFailures.Count;
			RowComparer.TableDiff diff=RowComparer.Compare(db,original,adopted,table);
			if(diff.ListColumnsInOneOnly.Count>0) {
				result.ListFailures.Add("toolbutitem columns differ: "+string.Join(", ",diff.ListColumnsInOneOnly)+"; the fork migration changes no toolbutitem column.");
			}
			if(diff.CountChanged>0) {
				result.ListFailures.Add(diff.CountChanged+" toolbutitem row(s) changed (ToolButItemNum "+string.Join("; ",diff.ListChanged.Take(20))+"); the fork migration "
					+"only deletes the DXC Patient Credit Score and "+nameTrojan+" buttons migration-preview lists.");
			}
			if(diff.CountOnlySecond>0) {
				result.ListFailures.Add("toolbutitem row(s) were added (ToolButItemNum "+string.Join(", ",diff.ListOnlySecond.Take(20))+"); the fork migration adds no toolbar "
					+"button.");
			}
			if(diff.CountOnlyFirst>diff.ListOnlyFirst.Count) {
				result.ListFailures.Add(diff.CountOnlyFirst+" toolbutitem rows were deleted; the DXC Patient Credit Score and "+nameTrojan+" steps delete "
					+(listPlanned.Count+listPlannedTrojan.Count)+".");
			}
			HashSet<long> setPlanned=new HashSet<long>(listPlanned.Select(x => x.ToolButItemNum));
			HashSet<long> setPlannedTrojan=new HashSet<long>(listPlannedTrojan.Select(x => x.ToolButItemNum));
			foreach(long toolButItemNum in diff.ListOnlyFirst) {
				if(setPlanned.Contains(toolButItemNum)) {
					result.ListToolButItemNumsDeleted.Add(toolButItemNum);
					continue;
				}
				if(setPlannedTrojan.Contains(toolButItemNum)) {
					result.ListToolButItemNumsDeletedTrojan.Add(toolButItemNum);
					continue;
				}
				result.ListFailures.Add("toolbutitem row "+toolButItemNum+" was deleted; the fork migration deletes only the DXC Patient Credit Score buttons "
					+"and the "+nameTrojan+" buttons migration-preview lists for "+original+".");
			}
			foreach(DxcCreditScoreRemoved.ToolButItemRow row in listPlanned.Where(x => !diff.ListOnlyFirst.Contains(x.ToolButItemNum))) {
				result.ListFailures.Add("toolbutitem row "+row.ToolButItemNum+" (a DXC Patient Credit Score button, ProgramNum "+row.ProgramNum+") was not deleted, though the "
					+"fork migration deletes it.");
			}
			foreach(DxcCreditScoreRemoved.ToolButItemRow row in listPlannedTrojan.Where(x => !diff.ListOnlyFirst.Contains(x.ToolButItemNum))) {
				result.ListFailures.Add("toolbutitem row "+row.ToolButItemNum+" (a "+nameTrojan+" button, ProgramNum "+row.ProgramNum+") was not deleted, though the "
					+"fork migration deletes it.");
			}
			bool isClean=result.ListFailures.Count==countFailuresBefore;
			if(isClean && listPlanned.Count==0 && listPlannedTrojan.Count==0) {
				result.ListLines.Add("toolbutitem: identical row by row (migration-preview lists no change).");
				return;
			}
			List<string> listParts=new List<string>();
			if(listPlanned.Count>0 || listPlannedTrojan.Count==0) {
				listParts.Add(DescribeLinkRows(result.ListToolButItemNumsDeleted,listPlanned.Count,"DXC Patient Credit Score toolbar button(s)","deleted","ToolButItemNum"));
			}
			if(listPlannedTrojan.Count>0) {
				listParts.Add(DescribeLinkRows(result.ListToolButItemNumsDeletedTrojan,listPlannedTrojan.Count,nameTrojan+" toolbar button(s)","deleted","ToolButItemNum"));
			}
			result.ListLines.Add("toolbutitem: "+string.Join("; ",listParts)+(isClean ? "; no other row changed, added or removed." : " (see the failures)."));
		}

		private static void CheckValueChangingColumns(Db db,string original,string adopted,Result result) {
			List<string> listParts=new List<string>();
			foreach(string item in Migration26_1Plan.ArrayValueChangingColumns) {
				string table=item.Split('.')[0];
				string column=item.Split('.')[1];
				bool hasOriginal=ColumnExists(db,original,table,column);
				bool hasAdopted=ColumnExists(db,adopted,table,column);
				if(!hasOriginal || !hasAdopted) {
					if(hasOriginal || hasAdopted) {
						result.ListFailures.Add(item+" is missing from "+(hasOriginal ? adopted : original)+".");
					}
					listParts.Add(item+": not in "+(hasOriginal==hasAdopted ? "either database" : "one of them"));
					continue;
				}
				string key=RowComparer.KeyColumn(db,original,table);
				string join="FROM `"+original+"`.`"+table+"` a INNER JOIN `"+adopted+"`.`"+table+"` b ON a.`"+key+"`=b.`"+key+"`";
				string a="a.`"+column+"`";
				string b="b.`"+column+"`";
				if(item=="claimpayment.Note") {
					long countOther=CardNotePlan.CountOther(db,original,adopted,table,column,"IFNULL(a.`"+column+"`,'')");
					result.CountNotesBlanked=db.ScalarLong("SELECT COUNT(*) "+join+" WHERE "+a+" IS NULL AND BINARY "+b+"=''");
					long countNullLeft=db.ScalarLong("SELECT COUNT(*) FROM `"+adopted+"`.`"+table+"` WHERE `"+column+"` IS NULL");
					if(countOther>0) {
						result.ListFailures.Add(countOther+" claimpayment note(s) changed; the fork migration only makes a NULL note empty and takes a card's token or number out of a note (step "+CardNotePlan.STEP_LEVEL+").");
					}
					if(countNullLeft>0) {
						result.ListFailures.Add(countNullLeft+" claimpayment note(s) are still NULL; the 26.1 column is NOT NULL.");
					}
					if(result.CountNotesBlanked!=result.Plan26_1.CountClaimPaymentNotesNull) {
						result.ListFailures.Add(result.CountNotesBlanked+" NULL claimpayment note(s) became empty; migration-preview counts "
							+result.Plan26_1.CountClaimPaymentNotesNull+" in "+original+".");
					}
					listParts.Add(item+": "+result.CountNotesBlanked+" of the "+result.Plan26_1.CountClaimPaymentNotesNull+" NULL note(s) migration-preview counts now empty, "
						+result.PlanCardNote.Get("claimpayment","Note")+" without a card's token or number, "+(countOther==0 ? "every other note unchanged" : countOther+" other note(s) changed (see the failures)"));
					continue;
				}
				long countRows=db.ScalarLong("SELECT COUNT(*) "+join);
				long countMoved=db.ScalarLong("SELECT COUNT(*) "+join+" WHERE NOT (CAST("+a+" AS DATETIME) <=> CAST("+b+" AS DATETIME))");
				if(countMoved>0) {
					result.ListFailures.Add(countMoved+" "+item+" value(s) are not the original date at midnight.");
				}
				listParts.Add(item+": "+(countMoved==0 ? "the original date at midnight in all "+countRows+" row(s)" : countMoved+" of "+countRows+" row(s) differ (see the failures)"));
			}
			result.ListLines.Add("Changed columns: "+string.Join("; ",listParts)+".");
		}

		///<summary>The tables the copy has and the original lacks must be empty (the Open Dental 25.4, 26.1 and 26.2 tables and this program's own
		///tables, ForkTables, listed apart), and every column the copy's tables have and the original's lack must hold
		///the column's default in every row: the 25.4, 26.1 and 26.2 schema steps add them and write nothing into them (evaluation.GradeOverride's
		///default is -1, the "no override" back-fill). A new timestamp column whose default is the current time (insbluebook.DateTStamp, 26.2) holds
		///the one time of the ALTER TABLE in every row instead. The one exception is the codegroup rows the Insurance History step writes (and any
		///added row), which CheckCodeGroup holds to the plan.</summary>
		private static void CheckNewTablesAndColumns(Db db,string original,string adopted,Result result) {
			int countFailuresBefore=result.ListFailures.Count;
			HashSet<string> setTablesOriginal=new HashSet<string>(TableNames(db,original),StringComparer.OrdinalIgnoreCase);
			int countTablesWithRows=0;
			int countForkTablesWithRows=0;
			foreach(string table in TableNames(db,adopted).Where(x => !setTablesOriginal.Contains(x))) {
				LocalOnly.EnsureSafeIdentifier(table);
				if(InventoryPlan.IsHeldToPlan(table)) {
					//The first table of this program that adoption writes rows into, the inventory stock ledger (its opening balances): CheckInventoryLedger
					//lists it and holds it to the plan instead.
					continue;
				}
				if(string.Equals(table,ForkPermissionTables.TABLE_FORK_GROUP_PERMISSION,StringComparison.OrdinalIgnoreCase)) {
					//The second, the program's permission grants (FORK-ROWS): CheckProgramPermissions lists it and holds it to the grant plans.
					continue;
				}
				//This program's own tables (ForkTableSet, for example routine maintenance) are listed apart from the Open Dental 25.4 and 26.1 ones.
				bool isForkTable=ForkTables.IsForkTable(table);
				if(isForkTable) {
					result.ListForkTablesAdded.Add(table);
				}
				else {
					result.ListTablesAdded.Add(table);
				}
				long countRows=db.ScalarLong("SELECT COUNT(*) FROM `"+adopted+"`.`"+table+"`");
				if(string.Equals(table,"forksetting",StringComparison.OrdinalIgnoreCase)) {
					//CLAIMS-MOVE (docs/specs/claims-move-program.md, section 2): step 2026121651 writes the one row Legacy Open Dental claims, off
					//(ClaimsLegacySetting), since the OpenPMS API reads a missing row as the program's. Step 2026122520 writes the time from which quarterly repeating charges
					//are billed every three months, for the API too. Any other row is a failure.
					countRows=db.ScalarLong("SELECT COUNT(*) FROM `"+adopted+"`.`forksetting` WHERE NOT (SettingKey='"+ClaimsLegacySetting.KEY_LEGACY
						+"' AND SettingValue='0') AND NOT (SettingKey='"+ForkSettingKeys.REPEAT_CHARGE_QUARTERLY_THREE_MONTHS+"' AND SettingValue REGEXP '^[0-9]{4}(-[0-9]{2}){2} [0-9]{2}(:[0-9]{2}){2}$')");
				}
				if(countRows>0) {
					if(isForkTable) {
						countForkTablesWithRows++;
					}
					else {
						countTablesWithRows++;
					}
					result.ListFailures.Add("The new table "+table+" holds "+countRows+" row(s); the fork migration only creates it.");
				}
			}
			HashSet<string> setColumnsOriginal=new HashSet<string>(db.Rows("SELECT TABLE_NAME,COLUMN_NAME FROM information_schema.COLUMNS WHERE TABLE_SCHEMA="
				+SqlLiteral.Quote(original)).Select(x => Convert.ToString(x[0])+"."+Convert.ToString(x[1])),StringComparer.OrdinalIgnoreCase);
			List<object[]> listColumnsAdopted=db.Rows("SELECT TABLE_NAME,COLUMN_NAME,COLUMN_DEFAULT,IS_NULLABLE,DATA_TYPE,EXTRA FROM information_schema.COLUMNS "
				+"WHERE TABLE_SCHEMA="+SqlLiteral.Quote(adopted)+" ORDER BY TABLE_NAME,ORDINAL_POSITION");
			foreach(object[] row in listColumnsAdopted) {
				string table=Convert.ToString(row[0]);
				string column=Convert.ToString(row[1]);
				if(!setTablesOriginal.Contains(table) || setColumnsOriginal.Contains(table+"."+column)) {
					continue;
				}
				if(Convert.ToString(row[5]??"").IndexOf("generated",StringComparison.OrdinalIgnoreCase)>=0) {
					result.ListFailures.Add("The new column "+table+"."+column+" is generated; the fork migration adds no generated column.");
					continue;
				}
				LocalOnly.EnsureSafeIdentifier(table);
				LocalOnly.EnsureSafeIdentifier(column);
				string dataType=Convert.ToString(row[4]).ToLowerInvariant();
				if(IsAlterTimeColumn(row[2]==null ? null : Convert.ToString(row[2],CultureInfo.InvariantCulture),dataType)) {
					//A new timestamp column with DEFAULT current_timestamp() (insbluebook.DateTStamp, Open Dental 26.2): the ALTER TABLE that adds it
					//fills every existing row with its own time, the same for all of them, and the fork migration writes nothing else into it.
					long countTimes=db.ScalarLong("SELECT COUNT(DISTINCT `"+column+"`) FROM `"+adopted+"`.`"+table+"`");
					long countBlank=db.ScalarLong("SELECT COUNT(*) FROM `"+adopted+"`.`"+table+"` WHERE `"+column+"` IS NULL OR `"+column+"`<'1970-01-02'");
					if(countTimes>1 || countBlank>0) {
						result.ListFailures.Add("The new column "+table+"."+column+" holds "+countTimes+" different time(s) and "+countBlank+" blank one(s); the "
							+"ALTER TABLE that adds it gives every existing row its one time, and the fork migration writes nothing else into it.");
						continue;
					}
					result.ListColumnsAddedChecked.Add(table+"."+column);
					result.ListColumnsAlterTime.Add(table+"."+column);
					continue;
				}
				string expression=DefaultExpression(row[2]==null ? null : Convert.ToString(row[2],CultureInfo.InvariantCulture),
					string.Equals(Convert.ToString(row[3]),"YES",StringComparison.OrdinalIgnoreCase),dataType);
				if(expression==null) {
					result.ListFailures.Add("The new column "+table+"."+column+" has a default this check cannot compare ("+(row[2]??"none")+").");
					continue;
				}
				string value=IsTextType(dataType) ? "BINARY `"+column+"`" : "`"+column+"`";
				string expected=IsTextType(dataType) && expression!="NULL" ? "BINARY "+expression : expression;
				string where="NOT ("+value+" <=> "+expected+")";
				if(string.Equals(table,"codegroup",StringComparison.OrdinalIgnoreCase) && result.SetCodeGroupNumsPlanned.Count>0) {
					//The rows the Insurance History step writes, which CheckCodeGroup holds to the plan.
					where+=" AND CodeGroupNum NOT IN ("+string.Join(",",result.SetCodeGroupNumsPlanned.OrderBy(x => x).Select(x => x.ToString(CultureInfo.InvariantCulture)))+")";
				}
				long countOther=db.ScalarLong("SELECT COUNT(*) FROM `"+adopted+"`.`"+table+"` WHERE "+where);
				if(countOther>0) {
					result.ListFailures.Add(countOther+" row(s) of "+table+" hold a value other than the default ("+expression+") in the new column "+column+".");
					continue;
				}
				result.ListColumnsAddedChecked.Add(table+"."+column);
			}
			bool isClean=result.ListFailures.Count==countFailuresBefore;
			result.ListLines.Add("New tables and columns: "+result.ListTablesAdded.Count+" new table(s), "
				+(countTablesWithRows==0 ? "all empty" : countTablesWithRows+" not empty")
				+(result.ListTablesAdded.Count==0 ? "" : " ("+string.Join(", ",result.ListTablesAdded)+")")+"; "+result.ListColumnsAddedChecked.Count
				+" new column(s) in "+result.ListColumnsAddedChecked.Select(x => x.Split('.')[0]).Distinct(StringComparer.OrdinalIgnoreCase).Count()
				+" table(s) hold their default in every row"
				+(result.ListColumnsAlterTime.Count==0 ? "" : " ("+string.Join(", ",result.ListColumnsAlterTime)+": one time in every row, that of the ALTER TABLE)")
				+(isClean ? "." : " (see the failures)."));
			result.ListLines.Add("Fork tables: "+result.ListForkTablesAdded.Count+" new table(s) of this program, "
				+(countForkTablesWithRows==0 ? "all empty" : countForkTablesWithRows+" not empty")
				+(result.ListForkTablesAdded.Count==0 ? "." : " ("+string.Join(", ",result.ListForkTablesAdded)+")."));
		}

		///<summary>The SQL value every existing row of a column added by ALTER TABLE ... ADD COLUMN holds, from information_schema.COLUMNS: its declared
		///default (a number, a quoted literal or NULL, as MariaDB 10.11 prints COLUMN_DEFAULT), or, for a NOT NULL column without one, the implicit
		///default of its type ('' for text, 0 for numbers). Null when that cannot be told (an expression such as current_timestamp(), or a NOT NULL date
		///without a default).</summary>
		public static string DefaultExpression(string columnDefault,bool isNullable,string dataType) {
			if(columnDefault==null) {
				if(isNullable) {
					return "NULL";
				}
				if(IsTextType(dataType)) {
					return "''";
				}
				return IsNumericType(dataType) ? "0" : null;
			}
			string text=columnDefault.Trim();
			if(string.Equals(text,"NULL",StringComparison.OrdinalIgnoreCase)) {
				return "NULL";
			}
			if(System.Text.RegularExpressions.Regex.IsMatch(text,@"^-?[0-9]+(\.[0-9]+)?$")
				|| System.Text.RegularExpressions.Regex.IsMatch(text,@"^'([^'\\]|'')*'$"))
			{
				return text;
			}
			return null;
		}

		///<summary>True for a timestamp column whose default is the current time (COLUMN_DEFAULT current_timestamp(), as MariaDB 10.11 prints it):
		///adding it fills every existing row with the time of the ALTER TABLE, not with a literal default.</summary>
		public static bool IsAlterTimeColumn(string columnDefault,string dataType) {
			return dataType=="timestamp" && columnDefault!=null
				&& System.Text.RegularExpressions.Regex.IsMatch(columnDefault.Trim(),@"^current_timestamp(\(\))?$",System.Text.RegularExpressions.RegexOptions.IgnoreCase);
		}

		private static bool IsTextType(string dataType) {
			return new[] { "char","varchar","tinytext","text","mediumtext","longtext" }.Contains(dataType);
		}

		private static bool IsNumericType(string dataType) {
			return new[] { "tinyint","smallint","mediumint","int","bigint","float","double","decimal" }.Contains(dataType);
		}

		///<summary>The inventory stock ledger (supplyledger, InventoryTables), the one exception to "this program's own tables are created empty":
		///the step that creates it writes the opening balances (InventoryLedgerStep). Added by adoption, it must hold exactly the opening rows the plan
		///lists (InventoryPlan, what migration-preview printed: one per supply with stock, at its price, without a lot, user, procedure, order item or
		///stock count line)
		///and nothing else. A database that had the ledger before keeps its row count (adoption leaves a table it finds alone). The other inventory
		///tables are CheckNewTablesAndColumns' (empty).</summary>
		private static void CheckInventoryLedger(Db db,string original,string adopted,Result result) {
			int countFailuresBefore=result.ListFailures.Count;
			string table=InventoryTables.TABLE_LEDGER;
			LocalOnly.EnsureSafeIdentifier(table);
			HashSet<string> setTablesOriginal=new HashSet<string>(TableNames(db,original),StringComparer.OrdinalIgnoreCase);
			HashSet<string> setTablesAdopted=new HashSet<string>(TableNames(db,adopted),StringComparer.OrdinalIgnoreCase);
			if(!setTablesAdopted.Contains(table)) {
				result.ListFailures.Add("The stock ledger ("+table+") is missing from "+adopted+".");
				result.ListLines.Add("Stock ledger: missing (see the failures).");
				return;
			}
			if(setTablesOriginal.Contains(table)) {
				long countOriginal=db.ScalarLong("SELECT COUNT(*) FROM `"+original+"`.`"+table+"`");
				long countAdopted=db.ScalarLong("SELECT COUNT(*) FROM `"+adopted+"`.`"+table+"`");
				if(countOriginal!=countAdopted) {
					result.ListFailures.Add("The stock ledger ("+table+") had "+countOriginal+" row(s) and has "+countAdopted+"; adoption leaves a table it finds alone.");
				}
				result.ListLines.Add("Stock ledger: "+table+" was there before, "+countAdopted+" row(s)"
					+(result.ListFailures.Count==countFailuresBefore ? ", unchanged." : " (see the failures)."));
				return;
			}
			result.IsLedgerAdded=true;
			List<object[]> listRows=db.Rows("SELECT SupplyNum,SupplyLotNum,LedgerType,Quantity,UnitCost,ProcNum,PatNum,SupplyOrderItemNum,DispSupplyNum,UserNum,Reason,"
				+"SupplyCountLineNum FROM `"+adopted+"`.`"+table+"` ORDER BY SupplyLedgerNum");
			List<InventoryPlan.OpeningRow> listPlanned=result.PlanInventory.ListOpening;
			if(listRows.Count!=listPlanned.Count) {
				result.ListFailures.Add("The stock ledger holds "+listRows.Count+" row(s); migration-preview lists "+listPlanned.Count+" opening balance row(s).");
			}
			else {
				for(int i=0;i<listRows.Count;i++) {
					object[] row=listRows[i];
					InventoryPlan.OpeningRow planned=listPlanned[i];
					bool isPlanned=Convert.ToInt64(row[0],CultureInfo.InvariantCulture)==planned.SupplyNum
						&& Math.Round(Convert.ToDouble(row[3],CultureInfo.InvariantCulture),2)==planned.Quantity
						&& Convert.ToDouble(row[4],CultureInfo.InvariantCulture)==planned.UnitCost
						&& Convert.ToInt64(row[2],CultureInfo.InvariantCulture)==(long)SupplyLedgerType.Opening
						&& new[] { 1,5,6,7,8,9,11 }.All(x => Convert.ToInt64(row[x],CultureInfo.InvariantCulture)==0)
						&& Convert.ToString(row[10])==InventoryLedgerStep.REASON_OPENING;
					if(!isPlanned) {
						result.ListFailures.Add("Stock ledger row "+(i+1)+" (SupplyNum "+row[0]+") is not the opening balance migration-preview lists (SupplyNum "
							+planned.SupplyNum+", "+planned.Quantity.ToString(CultureInfo.InvariantCulture)+" at "+planned.UnitCost.ToString(CultureInfo.InvariantCulture)+").");
						continue;
					}
					result.CountOpeningRows++;
				}
			}
			bool isClean=result.ListFailures.Count==countFailuresBefore;
			result.ListLines.Add("Stock ledger: "+table+" added (inventory tracking), "+result.CountOpeningRows+" of the "+listPlanned.Count
				+" opening balance row(s) migration-preview lists and no other row"+(isClean ? "." : " (see the failures)."));
		}

		private static bool ColumnExists(Db db,string database,string table,string column) {
			return db.ScalarLong("SELECT COUNT(*) FROM information_schema.COLUMNS WHERE TABLE_SCHEMA="+SqlLiteral.Quote(database)+" AND TABLE_NAME="
				+SqlLiteral.Quote(table)+" AND COLUMN_NAME="+SqlLiteral.Quote(column))>0;
		}

		private static List<string> TableNames(Db db,string database) {
			return db.Rows("SELECT TABLE_NAME FROM information_schema.TABLES WHERE TABLE_SCHEMA="+SqlLiteral.Quote(database)+" AND TABLE_TYPE='BASE TABLE' "
				+"ORDER BY TABLE_NAME").Select(x => Convert.ToString(x[0])).ToList();
		}
	}
}
