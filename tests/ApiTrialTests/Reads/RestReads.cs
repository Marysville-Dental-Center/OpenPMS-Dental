// READS-G10: what the windows ask of the OpenPMS API and no other read here compared: the names of records, the lines of the Audit Trail for what is opened, what is printed for whoever sees less on the screen, the check of the claims to send,
// the list of Medical Labs, a patient by the Social Security number that a bridge hands over, the names of a run of charges and the statement whose layout a run asks for.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Data;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Threading;
using OpenPmsDental;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Clinical;
using OpenPmsDentalBusiness.Api.ClaimsArea;
using OpenPmsDentalBusiness.Api.ImagesArea;
using OpenPmsDentalBusiness.Api.Ledger;
using OpenPmsDentalBusiness.Api.PatientsArea;
using OpenPmsDentalBusiness.Api.Procs;
using OpenPmsDentalBusiness.Api.Rows;
using Appointment=OpenPmsDentalBusiness.Appointment;
using AuditTrailLines=OpenPmsDentalBusiness.Api.SecurityArea.AuditTrailLines;
using Clearinghouse=OpenPmsDentalBusiness.Clearinghouse;
using Clinic=OpenPmsDentalBusiness.Clinic;
using Etrans=OpenPmsDentalBusiness.Etrans;
using InsPlan=OpenPmsDentalBusiness.InsPlan;
using InsSub=OpenPmsDentalBusiness.InsSub;
using MedLab=OpenPmsDentalBusiness.MedLab;
using OrthoHardware=OpenPmsDentalBusiness.OrthoHardware;
using PatPlan=OpenPmsDentalBusiness.PatPlan;
using Patient=OpenPmsDentalBusiness.Patient;
using Procedure=OpenPmsDentalBusiness.Procedure;
using Statement=OpenPmsDentalBusiness.Statement;
using ToothInitial=OpenPmsDentalBusiness.ToothInitial;

namespace ApiTrialTests.Reads {
	public static class RestReads {
		///<summary>Nobody has it.</summary>
		private const long NOBODY=999999999;
		private static readonly EnumPermType[] _arrayRightsPatient={ EnumPermType.FamilyModule,EnumPermType.AppointmentsModule,EnumPermType.ChartModule,EnumPermType.AccountModule,EnumPermType.TPModule,EnumPermType.ImagingModule,EnumPermType.ManageModule,EnumPermType.ClaimView };
		///<summary>A kind of record, its table, the table's key and which rows are of the kind. A claim's delivery and mailing, and a card transaction, are the API's own: the database has no name for them.</summary>
		private static readonly (RecordKind kind,string table,string key,string where)[] _arrayKinds={ (RecordKind.Claim,"claim","ClaimNum",""),(RecordKind.Patient,"patient","PatNum",""),
			(RecordKind.Procedure,"procedurelog","ProcNum",""),(RecordKind.Appointment,"appointment","AptNum",""),(RecordKind.Task,"task","TaskNum",""),(RecordKind.TaskList,"tasklist","TaskListNum",""),
			(RecordKind.Era,"etrans","EtransNum"," WHERE Etype="+(int)EtransType.ERA_835),(RecordKind.Payment,"payment","PayNum"," WHERE ClinicNum>=0"),(RecordKind.InsPlan,"insplan","PlanNum",""),(RecordKind.Carrier,"carrier","CarrierNum",""),
			(RecordKind.Provider,"provider","ProvNum",""),(RecordKind.User,"userod","UserNum",""),(RecordKind.Clearinghouse,"clearinghouse","ClearinghouseNum"," WHERE ClinicNum=0"),(RecordKind.Supply,"supply","SupplyNum",""),
			(RecordKind.Image,"document","DocNum",""),(RecordKind.Mount,"mount","MountNum",""),(RecordKind.PayPlan,"payplan","PayPlanNum",""),(RecordKind.InsPayment,"claimpayment","ClaimPaymentNum",""),
			(RecordKind.Adjustment,"adjustment","AdjNum",""),(RecordKind.Statement,"statement","StatementNum",""),(RecordKind.Sheet,"sheet","SheetNum",""),(RecordKind.EForm,"eform","EFormNum",""),(RecordKind.Clinic,"clinic","ClinicNum","") };

		///<summary>The program's reader knows no clinic of these, and names them to a user limited to clinics too. The API withholds the names of what belongs to other clinics.</summary>
		private static readonly RecordKind[] _arrayKindsWithoutClinic={ RecordKind.PayPlan,RecordKind.Statement,RecordKind.Sheet,RecordKind.EForm,RecordKind.Image,RecordKind.Mount,RecordKind.InsPayment };

		public static IEnumerable<ReadTrial> Get() {
			//As the user may see them: each name that the API withholds is one that the program hides, and the other way round
			yield return new ReadTrial("The names of records") { Operations=new[] { ApiOperations.GetRecordNames },Cases=x => _arrayKinds.Where(y => !x.User.ClinicIsRestricted || !_arrayKindsWithoutClinic.Contains(y.kind)).Select(y => {
				List<long> listNums=x.GetNums("(SELECT "+y.key+" FROM "+y.table+y.where+" ORDER BY "+y.key+" LIMIT 8) UNION (SELECT "+y.key+" FROM "+y.table+y.where+" ORDER BY "+y.key+" DESC LIMIT 12)").Append(NOBODY)
					.Where(z => y.kind!=RecordKind.Carrier || z!=NOBODY).ToList();//the program takes a carrier that is gone for one without a name, and the API says that it is gone
				return new ReadCase(y.kind.ToString(),() => ShowNames(RecordNameReader.ReadAsSeen(listNums.Select(z => (y.kind,z))))) { Rules=new ReadRules { Keys={ [ReadResult.NAME]="Num" } } };
			}) };
			yield return new ReadTrial("The lines of the Audit Trail for what is opened") { Operations=new[] { ApiOperations.LogAuditLines },Writes=Enum.GetValues<EnumPermType>(),IsLineEachTime=true,Cases=GetLines };
			yield return new ReadTrial("A patient for paper, whole") { Operations=new[] { ApiRowTables.Get<Patient>().Get! },Rights=_arrayRightsPatient,Writes=new[] { EnumPermType.Printing },IsLineEachTime=true,
				Cases=x => x.GetNums("(SELECT PatNum FROM patient WHERE PatStatus=0 AND SSN!='' AND Birthdate>='1880-01-01' ORDER BY PatNum LIMIT 3) UNION "
					+"(SELECT PatNum FROM patient WHERE PatStatus=0 AND SSN='' AND Birthdate>='1880-01-01' ORDER BY PatNum LIMIT 2) UNION (SELECT PatNum FROM patient WHERE PatStatus=0 AND SSN='' AND Birthdate<'1880-01-01' ORDER BY PatNum LIMIT 2)")
					.Select(patNum => new ReadCase("PatNum "+patNum,() => ShowForPaperDirect(patNum),() => ShowForPaper(PatientRows.WithHiddenValues(Patients.GetPat(patNum),HiddenValuesFor.Paper)))) };
			yield return new ReadTrial("A message of the clearinghouse for paper") { Operations=new[] { ApiOperations.GetEtransEdit },Rights=new[] { EnumPermType.ClaimView,EnumPermType.ClaimSend },
				Writes=new[] { EnumPermType.Printing },IsLineEachTime=true,Cases=GetMessages };
			yield return new ReadTrial("Claims to send, what is missing") { Operations=new[] { ApiOperations.ValidateClaims },Rights=new[] { EnumPermType.ClaimSend,EnumPermType.ClaimView },
				Cases=x => GetToCheck(x).Select(y => y.ClaimNum).ToList().Select(claimNum => new ReadCase("ClaimNum "+claimNum,() => ShowCheckDirect(x,claimNum),() => ShowCheckRouted(x,claimNum))) };
			yield return new ReadTrial("The fee of a new procedure") { Operations=new[] { ApiOperations.LookupFee },Cases=GetFees };
			yield return new ReadTrial("What a new sheet can be made for") { Operations=new[] { ApiOperations.GetRecordsForSheet },Rights=GetRights(ApiOperations.GetRecordsForSheet),Cases=x =>
				GetPatNumsWithWork(x).Select(patNum => new ReadCase("PatNum "+patNum,() => ShowForSheet(patNum)) { Rules=new ReadRules { Keys={ [ReadResult.NAME]="What,Num" },TablesWithoutOrder=new[] { ReadResult.NAME } } }) };//both sort by the day alone
			yield return new ReadTrial("The tooth chart of a new letter") { Operations=new[] { ApiOperations.GetLetterToothChart },Rights=GetRights(ApiOperations.GetLetterToothChart),Cases=x => {
				long sheetDefNum=x.GetNums("SELECT MIN(sheetdef.SheetDefNum) FROM sheetdef INNER JOIN sheetfielddef ON sheetfielddef.SheetDefNum=sheetdef.SheetDefNum WHERE sheetfielddef.FieldType="+(int)SheetFieldType.Special
					+" AND FieldName='toothChart' AND SheetType="+(int)SheetTypeEnum.ReferralLetter+" HAVING MIN(sheetdef.SheetDefNum) IS NOT NULL").FirstOrDefault();
				return sheetDefNum==0 ? Array.Empty<ReadCase>() : GetPatNumsWithWork(x).Concat(x.GetNums("SELECT PatNum FROM procedurelog WHERE ProcStatus="+(int)ProcStat.C+" AND ProcDate=CURDATE() GROUP BY PatNum ORDER BY COUNT(*) DESC,PatNum LIMIT 5"))
					.Distinct().Select(patNum => new ReadCase("PatNum "+patNum,() => ShowChartDirect(patNum),() => ShowChart(LetterToothCharts.Read(SheetDefs.GetSheetDef(sheetDefNum),patNum)!)) {
						Rules=new ReadRules { Keys={ [ReadResult.NAME]="What,Num" },TablesWithoutOrder=new[] { ReadResult.NAME } } });
			} };
			yield return new ReadTrial("Medical Labs") { Operations=new[] { ApiOperations.ListMedLabOrders },Rights=new[] { EnumPermType.ChartModule },Cases=GetMedLabs };
			yield return new ReadTrial("Patients.GetPatBySSN") { Covers=new[] { "Patients.GetPatBySSN" },Operations=new[] { ApiRowTables.Get<Patient>().Get! },Rights=_arrayRightsPatient,//and searchPatients before it, for whoever is signed in
				//Only numbers that one patient has: with several the program takes any of them
				Cases=x => x.GetNums("SELECT MIN(PatNum) FROM patient WHERE SSN!='' AND PatStatus!="+(int)PatientStatus.Deleted+" GROUP BY SSN HAVING COUNT(*)=1 ORDER BY MIN(PatNum) LIMIT 5").Select(patNum => {
					string ssn=Patients.GetPat(patNum).SSN;
					return new ReadCase("the number of PatNum "+patNum,() => "PatNum "+(Patients.GetPatBySSN(ssn)?.PatNum??0));
				}).Concat(!_arrayRightsPatient.Any(y => Security.IsAuthorized(y,true)) ? Array.Empty<ReadCase>()//the search alone is for everybody
					: new[] { new ReadCase("a number that nobody has",() => "PatNum "+(Patients.GetPatBySSN("000000001")?.PatNum??0)) }) };
			yield return new ReadTrial("AccountChargeRuns.GetPatients") { Covers=new[] { "AccountChargeRuns.GetPatients" },Operations=new[] { ApiRowTables.Get<Patient>().List! },Rights=_arrayRightsPatient,Cases=x => {
				List<long> listPatNums=x.GetNums("SELECT PatNum FROM patient WHERE PatStatus!="+(int)PatientStatus.Deleted+" ORDER BY PatNum DESC LIMIT 600");
				return new[] { new ReadCase("600 patients",() => AccountChargeRuns.GetPatients(listPatNums).OrderBy(y => y.PatNum).Select(y => y.PatNum+" "+y.GetNameLF()).ToList()) };
			} };
			yield return new ReadTrial("A statement, for the layout of a run") { Operations=new[] { ApiOperations.GetStatement },Rights=GetRights(ApiOperations.GetStatement),
				Cases=x => x.GetNums("SELECT StatementNum FROM statement ORDER BY StatementNum DESC LIMIT 8").Select(num => new ReadCase("StatementNum "+num,
					() => ShowLayout(Statements.GetStatement(num)),() => ShowLayout(ApiStatements.Get(num)))) };
		}

		private static EnumPermType[] GetRights(ApiOperation apiOperation) {
			return (apiOperation.Permission??"").Split(new[] { ',','|',' ' },StringSplitOptions.RemoveEmptyEntries).Select(x => Enum.Parse<EnumPermType>(x)).ToArray();
		}

		private static DataTable MakeTable(params string[] arrayColumns) {
			DataTable table=new DataTable(ReadResult.NAME);
			foreach(string column in arrayColumns) {
				table.Columns.Add(column);
			}
			return table;
		}

		private static DataTable ShowNames(RecordNameBook recordNameBook) {
			DataTable table=MakeTable("Num","Short","Full","Subject","IsFound","IsHidden");
			foreach(RecordName recordName in recordNameBook.GetAll().OrderBy(x => x.Num)) {
				table.Rows.Add(recordName.Num,recordName.Short,recordName.Full,recordName.Subject,recordName.IsFound,recordName.IsHidden);
			}
			return table;
		}

		#region The Audit Trail
		///<summary>Each window that the program names to the API (AuditTrailLines) and that this user can open, a patient chosen, and the modules that say whom they show.</summary>
		private static IEnumerable<ReadCase> GetLines(ReadData readData) {
			Dictionary<(EnumPermType,string),string> dictWindows=(Dictionary<(EnumPermType,string),string>)(typeof(AuditTrailLines).GetField("_dictWindows",BindingFlags.NonPublic|BindingFlags.Static)?.GetValue(null)
				??throw new InvalidOperationException("AuditTrailLines has its windows elsewhere now."));
			//The API has one spelling for each: these are the program's others, which it corrects
			string[] arrayTextsOfOld={ "Definitions.","Defs","Update Setup window accesssed." };
			foreach((EnumPermType permType,string text) in dictWindows.Keys.Where(x => Security.IsAuthorized(x.Item1,true) && !arrayTextsOfOld.Contains(x.Item2))) {
				yield return MakeLine(dictWindows[(permType,text)]+", "+permType+" \""+text+"\"",permType,0,text);
			}
			foreach(long patNum in readData.GetNums("SELECT PatNum FROM patient WHERE PatStatus=0 ORDER BY PatNum LIMIT 2")) {
				yield return MakeLine("chosen, PatNum "+patNum,EnumPermType.PatientSelected,patNum,"Patient selected.");
				foreach(EnumPermType permType in new[] { EnumPermType.AccountModule,EnumPermType.TPModule,EnumPermType.ChartModule }.Where(x => Security.IsAuthorized(x,true))) {
					yield return MakeLine(permType+", PatNum "+patNum,permType,patNum,"");
				}
			}
		}

		private static ReadCase MakeLine(string name,EnumPermType permType,long patNum,string text) {
			return new ReadCase(name,() => {
				SecurityLogs.MakeLogEntry(permType,patNum,text);
				return "entered";
			},() => {
				SecurityLogs.MakeLogEntry(permType,patNum,text);
				if(!SpinWait.SpinUntil(() => ApiConnection.AuditLines.CountQueued()==0,TimeSpan.FromSeconds(20))) {//sent in the background
					return "still waits to be sent";
				}
				return "entered";
			});
		}
		#endregion The Audit Trail

		#region For paper
		///<summary>A print is never masked, and through the API it has a line in the Audit Trail for a user who sees less on the screen: the line as the specification has it.</summary>
		private static DataTable ShowForPaperDirect(long patNum) {
			Patient patient=Patients.GetPat(patNum);
			if((patient.SSN!="" && !Security.IsAuthorized(EnumPermType.PatientSSNView,true)) || (patient.Birthdate.Year>=1880 && !Security.IsAuthorized(EnumPermType.PatientDOBView,true))) {
				SecurityLogs.MakeLogEntry(EnumPermType.Printing,patNum,"Patient information printed");
			}
			return ShowForPaper(patient);
		}

		private static DataTable ShowForPaper(Patient patient) {
			DataTable table=MakeTable("PatNum","SSN","Birthdate");
			table.Rows.Add(patient.PatNum,patient.SSN,ReadResult.ToText(patient.Birthdate));
			return table;
		}

		private static IEnumerable<ReadCase> GetMessages(ReadData readData) {
			foreach(EtransType etransType in new[] { EtransType.ClaimSent,EtransType.StatusNotify_277,EtransType.TextReport,EtransType.Ack_Interchange }) {
				foreach(long etransNum in readData.GetNums("SELECT EtransNum FROM etrans WHERE EtransMessageTextNum!=0 AND Etype="+(int)etransType+" ORDER BY EtransNum DESC LIMIT 4")) {
					yield return new ReadCase(etransType+" "+etransNum,() => {
						Etrans etrans=Etranss.GetEtrans(etransNum);
						string text=EtransMessageTexts.GetMessageText(etrans.EtransMessageTextNum);
						SecurityLogs.MakeLogEntry(EnumPermType.Printing,etrans.PatNum,"Message printed");
						return ShowMessage(text);
					},() => ShowMessage(EtransEditReads.ReadForPrint(etransNum).Etrans.MessageText));
				}
			}
		}

		///<summary>As it goes onto the paper, by its length and its hash: a difference must not quote it.</summary>
		private static string ShowMessage(string text) {
			string textPrinted=MessageTextShown.HideSignIn(text);
			return textPrinted.Length+" "+Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(textPrinted)));
		}
		#endregion For paper

		#region The claims to send
		///<summary>Those that go electronically, as Insurance Claims checks them.</summary>
		private static List<ClaimSendQueueItem> GetToCheck(ReadData readData) {
			HashSet<long> hashSetClinicNums=readData.GetClinicNums().ToHashSet();
			return Claims.GetQueueList(0,0,0).Where(x => x.CanSendElect && (!readData.User.ClinicIsRestricted || hashSetClinicNums.Contains(x.ClinicNum))).OrderBy(x => x.ClaimNum).Take(40).ToList();
		}

		private static DataTable ShowCheckDirect(ReadData readData,long claimNum) {
			ClaimSendQueueItem claimSendQueueItem=GetToCheck(readData).Single(x => x.ClaimNum==claimNum);
			Clearinghouse clearinghouse=ClaimL.GetClearinghouseForClinic(ClearinghouseL.GetClearinghouseHq(claimSendQueueItem.ClearinghouseNum),claimSendQueueItem.ClinicNum);
			return ShowCheck(OpenPmsDentalBusiness.Eclaims.Eclaims.GetMissingData(clearinghouse,claimSendQueueItem));
		}

		private static DataTable ShowCheckRouted(ReadData readData,long claimNum) {
			ClaimSendQueueItem claimSendQueueItem=new ClaimSendQueueItem { ClaimNum=claimNum };
			ClaimsSendRouted.ApplyValidations(new List<ClaimSendQueueItem> { claimSendQueueItem },ApiClaims.ValidateClaims(new List<long> { claimNum }));
			return ShowCheck(claimSendQueueItem);
		}

		///<summary>The parts of the two texts, in the order of the alphabet and with one kind of comma between them: the window shows each in one cell.</summary>
		private static DataTable ShowCheck(ClaimSendQueueItem claimSendQueueItem) {
			string Sort(string? text) => string.Join(", ",(text??"").Split(new[] { ',' },StringSplitOptions.RemoveEmptyEntries).Select(x => x.Trim(' ',',')).Where(x => x!="").OrderBy(x => x,StringComparer.Ordinal));
			DataTable table=MakeTable("ClaimNum","MissingData","Warnings");
			table.Rows.Add(claimSendQueueItem.ClaimNum,Sort(claimSendQueueItem.MissingData),Sort(claimSendQueueItem.Warnings));
			return table;
		}
		#endregion The claims to send

		#region Procedures
		///<summary>Of each kind of coverage and of fee schedule, and some without any: each code that has a fee in the most schedules, for a provider and a clinic of an appointment.</summary>
		private static IEnumerable<ReadCase> GetFees(ReadData readData) {
			List<long> listPatNums=new List<long>();
			void Add(string command) => listPatNums.AddRange(readData.GetNums(command));
			Add("SELECT MIN(patplan.PatNum) FROM patplan INNER JOIN inssub ON inssub.InsSubNum=patplan.InsSubNum INNER JOIN insplan ON insplan.PlanNum=inssub.PlanNum INNER JOIN patient ON patient.PatNum=patplan.PatNum "
				+"WHERE patient.PatStatus=0 AND patplan.Ordinal=1 GROUP BY insplan.PlanType,insplan.FeeSched=0,insplan.CopayFeeSched=0,insplan.AllowedFeeSched=0,insplan.ManualFeeSchedNum=0 ORDER BY 1 LIMIT 14");
			Add("SELECT PatNum FROM patient WHERE PatStatus=0 AND FeeSched>0 ORDER BY PatNum LIMIT 2");
			Add("SELECT discountplansub.PatNum FROM discountplansub INNER JOIN patient ON patient.PatNum=discountplansub.PatNum WHERE patient.PatStatus=0 ORDER BY discountplansub.PatNum LIMIT 3");
			Add("SELECT PatNum FROM patplan WHERE Ordinal=2 ORDER BY PatNum LIMIT 2");
			Add("SELECT PatNum FROM patient WHERE PatStatus=0 AND NOT EXISTS(SELECT 1 FROM patplan WHERE patplan.PatNum=patient.PatNum) ORDER BY PatNum LIMIT 2");
			List<long> listCodeNums=readData.GetNums("SELECT fee.CodeNum FROM fee INNER JOIN procedurecode ON procedurecode.CodeNum=fee.CodeNum GROUP BY fee.CodeNum ORDER BY COUNT(DISTINCT FeeSched) DESC,COUNT(*) DESC,fee.CodeNum LIMIT 12")
				.Concat(readData.GetNums("SELECT CodeNum FROM fee WHERE ProvNum>0 OR ClinicNum>0 GROUP BY CodeNum ORDER BY COUNT(*) DESC,CodeNum LIMIT 3")).Distinct().ToList();
			List<long> listProvNums=readData.GetNums("SELECT ProvNum FROM fee WHERE ProvNum>0 GROUP BY ProvNum ORDER BY COUNT(*) DESC,ProvNum LIMIT 1")
				.Concat(readData.GetNums("SELECT MIN(ProvNum) FROM provider WHERE IsHidden=0 GROUP BY FeeSched ORDER BY MIN(ProvNum) LIMIT 2")).Distinct().ToList();
			List<long> listClinicNums=readData.GetClinicNums().Take(3).ToList();
			foreach(long patNum in listPatNums.Distinct()) {
				foreach(long provNum in listProvNums) {
					Patient patient=Patients.GetPat(patNum);
					yield return new ReadCase("PatNum "+patNum+", ProvNum "+provNum,() => ShowFees(patient,provNum,listCodeNums,listClinicNums,isLookup:false),() => ShowFees(patient,provNum,listCodeNums,listClinicNums,isLookup:true)) {
						Rules=new ReadRules { Keys={ [ReadResult.NAME]="Code,ClinicNum" } } };
				}
			}
		}

		///<summary>As a visit's Quick Add makes a procedure. isLookup: its fee is asked for alone.</summary>
		private static DataTable ShowFees(Patient patient,long provNum,List<long> listCodeNums,List<long> listClinicNums,bool isLookup) {
			DataTable table=MakeTable("Code","ClinicNum","ProvNum","ProcFee");
			List<PatPlan> listPatPlans=isLookup ? new List<PatPlan>() : PatPlans.Refresh(patient.PatNum);
			List<InsSub> listInsSubs=isLookup ? new List<InsSub>() : InsSubs.RefreshForFam(Patients.GetFamily(patient.PatNum));
			List<InsPlan> listInsPlans=isLookup ? new List<InsPlan>() : InsPlans.RefreshForSubList(listInsSubs);
			foreach(long clinicNum in listClinicNums) {
				Appointment appointment=new Appointment { PatNum=patient.PatNum,ProvNum=provNum,ClinicNum=clinicNum };
				foreach(long codeNum in listCodeNums) {
					Procedure procedure=isLookup ? Procedures.ConstructProcedureForAppt(codeNum,appointment,patient,ProcedureFees.Lookup)
						: Procedures.ConstructProcedureForAppt(codeNum,appointment,patient,listPatPlans,listInsPlans,listInsSubs);
					table.Rows.Add(ProcedureCodes.GetStringProcCode(codeNum),clinicNum,procedure.ProvNum,procedure.ProcFee.ToString("0.00",CultureInfo.InvariantCulture));
				}
			}
			return table;
		}

		private static List<long> GetPatNumsWithWork(ReadData readData) {
			return new[] { "SELECT procedurelog.PatNum FROM procedurelog INNER JOIN patient ON patient.PatNum=procedurelog.PatNum WHERE PatStatus=0 GROUP BY procedurelog.PatNum ORDER BY COUNT(*) DESC,procedurelog.PatNum LIMIT 5",
				"SELECT DISTINCT procedurelog.PatNum FROM proclingualclassv INNER JOIN procedurelog ON procedurelog.ProcNum=proclingualclassv.ProcNum ORDER BY procedurelog.PatNum LIMIT 2",
				"SELECT DISTINCT procmultivisit.PatNum FROM procmultivisit WHERE PatNum>0 ORDER BY PatNum LIMIT 2","SELECT PatNum FROM toothinitial GROUP BY PatNum ORDER BY COUNT(DISTINCT InitialType) DESC,PatNum LIMIT 3",
				"SELECT PatNum FROM orthohardware GROUP BY PatNum ORDER BY COUNT(*) DESC,PatNum LIMIT 2",
				"SELECT PatNum FROM patient WHERE PatStatus=0 AND NOT EXISTS(SELECT 1 FROM procedurelog WHERE procedurelog.PatNum=patient.PatNum) ORDER BY PatNum LIMIT 1" }.SelectMany(readData.GetNums).Distinct().ToList();
		}

		private static DataTable ShowForSheet(long patNum) {
			DataTable table=MakeTable("What","Num","Date","Tooth","Surf","Code","Description","Status","Fee");
			foreach(ProcedureForSheet x in SheetRecords.GetProcedures(patNum)) {
				table.Rows.Add("procedure",x.Procedure_.ProcNum,ReadResult.ToText(x.Procedure_.ProcDate),Tooth.Display(x.Procedure_.ToothNum),x.Surf,x.ProcCode,x.Description,x.Status,x.Procedure_.ProcFee.ToString("0.00",CultureInfo.InvariantCulture));
			}
			foreach(long aptNum in SheetRecords.GetAptNums(patNum)) {
				table.Rows.Add("appointment",aptNum);
			}
			return table;
		}

		///<summary>What was completed today, as the program draws it from the database.</summary>
		private static DataTable ShowChartDirect(long patNum) {
			List<Procedure> listProcedures=Procedures.GetCompletedForDateRange(DateTime.Today,DateTime.Today,listPatNums:new List<long> { patNum },includeNote:true,includeGroupNote:true);
			return ShowChart(new ToothChartFacts(listProcedures,ProcLingualClassVs.GetProcNumsForProcs(listProcedures.Select(x => x.ProcNum).ToList()).ToHashSet(),ToothInitials.GetPatientData(patNum),OrthoHardwares.GetPatientData(patNum)));
		}

		private static DataTable ShowChart(ToothChartFacts toothChartFacts) {
			DataTable table=MakeTable("What","Num","Tooth","Kind","Value");
			foreach(Procedure x in toothChartFacts.GetProcedures()) {
				table.Rows.Add("procedure",x.ProcNum,x.ToothNum+"|"+x.ToothRange,x.ProcStatus,string.Join("|",ProcedureCodes.GetStringProcCode(x.CodeNum),x.Surf,x.ProvNum,x.HideGraphics,toothChartFacts.HashSetLingualClassV.Contains(x.ProcNum)));
			}
			foreach(ToothInitial x in toothChartFacts.ListToothInitials) {
				table.Rows.Add("tooth",x.ToothInitialNum,x.ToothNum,x.InitialType,string.Join("|",x.Movement.ToString(CultureInfo.InvariantCulture),x.DrawingSegment,x.ColorDraw.ToArgb(),x.DrawText));
			}
			foreach(OrthoHardware x in toothChartFacts.ListOrthoHardwares) {
				table.Rows.Add("hardware",x.OrthoHardwareNum,x.ToothRange,x.OrthoHardwareType,x.OrthoHardwareSpecNum);
			}
			return table;
		}
		#endregion Procedures

		#region Medical Labs
		///<summary>All that the user may see, those without a patient too and alone, the patients with the most, and the days around a report.</summary>
		private static IEnumerable<ReadCase> GetMedLabs(ReadData readData) {
			yield return MakeMedLabs(readData,"all",0,false,false,DateTime.MinValue,DateTime.MinValue);
			yield return MakeMedLabs(readData,"those without a patient too",0,true,false,DateTime.MinValue,DateTime.MinValue);
			yield return MakeMedLabs(readData,"only those without a patient",0,false,true,DateTime.MinValue,DateTime.MinValue);
			foreach(long patNum in readData.GetNums("SELECT medlab.PatNum FROM medlab INNER JOIN patient ON patient.PatNum=medlab.PatNum GROUP BY medlab.PatNum ORDER BY COUNT(*) DESC,medlab.PatNum LIMIT 3")) {
				yield return MakeMedLabs(readData,"PatNum "+patNum,patNum,false,false,DateTime.MinValue,DateTime.MinValue);
			}
			foreach(DateTime date in readData.GetDates("SELECT DISTINCT DATE(DateTimeReported) FROM medlab WHERE DateTimeReported>'1880-01-01' ORDER BY 1 DESC LIMIT 2")) {
				yield return MakeMedLabs(readData,"reported on "+date.ToString("yyyy-MM-dd"),0,true,false,date,date);
			}
		}

		private static ReadCase MakeMedLabs(ReadData readData,string name,long patNum,bool isWithoutPatientToo,bool isWithoutPatientOnly,DateTime dateFrom,DateTime dateTo) {
			return new ReadCase(name,() => {
				List<Clinic> listClinics=new List<Clinic>();
				if(PrefC.HasClinicsEnabled) {//as the window's choice "All" has them
					listClinics.AddRange(Clinics.GetForUserod(readData.User));
					listClinics.Add(new Clinic());//those without a clinic, for everybody
				}
				List<MedLab> listMedLabs=MedLabs.GetOrdersForPatient(patNum==0 ? null : Patients.GetPat(patNum),isWithoutPatientToo,isWithoutPatientOnly,dateFrom,dateTo==DateTime.MinValue ? DateTime.MaxValue : dateTo,listClinics.ToList());
				List<Patient> listPatients=Patients.GetLimForPats(listMedLabs.Select(x => x.PatNum).Where(x => x>0).Distinct().ToList());
				return ShowMedLabs(listMedLabs.Select(x => new MedLabOrderShown { MedLabNum=x.MedLabNum,PatNum=x.PatNum,DateTimeReported=x.DateTimeReported,DateTimeEntered=x.DateTimeEntered,
					Status=x.IsPreliminaryResult ? MedLabs.GetStatusDescript(ResultStatus.P) : x.IsStatusMissing ? "" : MedLabs.GetStatusDescript(x.ResultStatus),
					PatientName=listPatients.Find(y => y.PatNum==x.PatNum)?.GetNameFLnoPref()??"",ProvNum=x.ProvNum,SpecimenID=x.SpecimenID,SpecimenIDFiller=x.SpecimenIDFiller,Tests=x.ObsTestDescript,
					Clinic=listClinics.Find(y => !string.IsNullOrEmpty(y.MedLabAccountNum) && y.MedLabAccountNum==x.PatAccountNum)?.Description??"" }));
			},() => {
				ApiListQuestion apiListQuestion=MedLabReads.AskOrders(patNum,isWithoutPatientToo,isWithoutPatientOnly,dateFrom,dateTo,null);
				return ShowMedLabs(MedLabReads.ReadOrders(AppointmentWindowReads.Ask(apiListQuestion)));
			}) { Rules=new ReadRules { Keys={ [ReadResult.NAME]="MedLabNum" },TablesWithoutOrder=new[] { ReadResult.NAME } } };//both sort by the time of the report alone
		}

		private static DataTable ShowMedLabs(IEnumerable<MedLabOrderShown> enumerableOrders) {
			DataTable table=MakeTable("MedLabNum","PatNum","DateTimeReported","DateTimeEntered","Status","PatientName","ProvNum","SpecimenID","SpecimenIDFiller","Tests","Clinic");
			foreach(MedLabOrderShown x in enumerableOrders) {
				table.Rows.Add(x.MedLabNum,x.PatNum,ReadResult.ToText(x.DateTimeReported),ReadResult.ToText(x.DateTimeEntered),x.Status,x.PatientName,x.ProvNum,x.SpecimenID,x.SpecimenIDFiller,x.Tests,x.Clinic);
			}
			return table;
		}
		#endregion Medical Labs

		///<summary>What decides the sheet of a statement, and the names of its fields.</summary>
		private static DataTable ShowLayout(Statement statement) {
			DataTable table=MakeTable("StatementNum","PatNum","Kind","Fields");
			table.Rows.Add(statement.StatementNum,statement.PatNum,string.Join("|",statement.StatementType,statement.IsReceipt,statement.IsInvoice,statement.IsInvoiceCopy,statement.LimitedCustomFamily,statement.SuperFamily),
				string.Join(",",(SheetUtil.GetStatementSheetDef(statement)?.SheetFieldDefs??new List<SheetFieldDef>()).Select(x => x.FieldType+" "+x.FieldName)));
			return table;
		}
	}
}
