// READS-G10: what the windows ask of the OpenPMS API and no other read here compared: the names of records, the lines of the Audit Trail for what is opened, what is printed for whoever sees less on the screen, the check of the claims to send,
// the list of Medical Labs, a patient by the Social Security number that a bridge hands over, the names of a run of charges and the statement whose layout a run asks for.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Reflection;
using System.Threading;
using OpenPmsDental;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Clinical;
using OpenPmsDentalBusiness.Api.ClaimsArea;
using OpenPmsDentalBusiness.Api.Ledger;
using OpenPmsDentalBusiness.Api.PatientsArea;
using OpenPmsDentalBusiness.Api.Rows;
using AuditTrailLines=OpenPmsDentalBusiness.Api.SecurityArea.AuditTrailLines;
using Clearinghouse=OpenPmsDentalBusiness.Clearinghouse;
using Clinic=OpenPmsDentalBusiness.Clinic;
using Etrans=OpenPmsDentalBusiness.Etrans;
using MedLab=OpenPmsDentalBusiness.MedLab;
using Patient=OpenPmsDentalBusiness.Patient;
using Statement=OpenPmsDentalBusiness.Statement;

namespace ApiTrialTests.Reads {
	public static class RestReads {
		///<summary>Nobody has it.</summary>
		private const long NOBODY=999999999;
		private static readonly EnumPermType[] _arrayRightsPatient={ EnumPermType.FamilyModule,EnumPermType.AppointmentsModule,EnumPermType.ChartModule,EnumPermType.AccountModule,EnumPermType.TPModule };
		///<summary>A kind of record, its table, the table's key and which rows are of the kind. A claim's delivery and mailing, and a card transaction, are the API's own: the database has no name for them.</summary>
		private static readonly (RecordKind kind,string table,string key,string where)[] _arrayKinds={ (RecordKind.Claim,"claim","ClaimNum",""),(RecordKind.Patient,"patient","PatNum",""),
			(RecordKind.Procedure,"procedurelog","ProcNum",""),(RecordKind.Appointment,"appointment","AptNum",""),(RecordKind.Task,"task","TaskNum",""),(RecordKind.TaskList,"tasklist","TaskListNum",""),
			(RecordKind.Era,"etrans","EtransNum"," WHERE Etype="+(int)EtransType.ERA_835),(RecordKind.Payment,"payment","PayNum",""),(RecordKind.InsPlan,"insplan","PlanNum",""),(RecordKind.Carrier,"carrier","CarrierNum",""),
			(RecordKind.Provider,"provider","ProvNum",""),(RecordKind.User,"userod","UserNum",""),(RecordKind.Clearinghouse,"clearinghouse","ClearinghouseNum",""),(RecordKind.Supply,"supply","SupplyNum",""),
			(RecordKind.Image,"document","DocNum",""),(RecordKind.Mount,"mount","MountNum",""),(RecordKind.PayPlan,"payplan","PayPlanNum",""),(RecordKind.InsPayment,"claimpayment","ClaimPaymentNum",""),
			(RecordKind.Adjustment,"adjustment","AdjNum",""),(RecordKind.Statement,"statement","StatementNum",""),(RecordKind.Sheet,"sheet","SheetNum",""),(RecordKind.EForm,"eform","EFormNum",""),(RecordKind.Clinic,"clinic","ClinicNum","") };

		public static IEnumerable<ReadTrial> Get() {
			//As the user may see them: each name that the API withholds is one that the program hides, and the other way round
			yield return new ReadTrial("The names of records") { Operations=new[] { ApiOperations.GetRecordNames },Cases=x => _arrayKinds.Select(y => {
				List<long> listNums=x.GetNums("(SELECT "+y.key+" FROM "+y.table+y.where+" ORDER BY "+y.key+" LIMIT 8) UNION (SELECT "+y.key+" FROM "+y.table+y.where+" ORDER BY "+y.key+" DESC LIMIT 12)").Append(NOBODY).ToList();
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
			yield return new ReadTrial("Medical Labs") { Operations=new[] { ApiOperations.ListMedLabOrders },Rights=new[] { EnumPermType.ChartModule },Cases=GetMedLabs };
			yield return new ReadTrial("Patients.GetPatBySSN") { Covers=new[] { "Patients.GetPatBySSN" },Operations=new[] { ApiOperations.SearchPatients },Rights=GetRights(ApiOperations.SearchPatients),
				//Only numbers that one patient has: with several the program takes any of them
				Cases=x => x.GetNums("SELECT MIN(PatNum) FROM patient WHERE SSN!='' AND PatStatus!="+(int)PatientStatus.Deleted+" GROUP BY SSN HAVING COUNT(*)=1 ORDER BY MIN(PatNum) LIMIT 5").Select(patNum => {
					string ssn=Patients.GetPat(patNum).SSN;
					return new ReadCase("the number of PatNum "+patNum,() => "PatNum "+(Patients.GetPatBySSN(ssn)?.PatNum??0));
				}).Append(new ReadCase("a number that nobody has",() => "PatNum "+(Patients.GetPatBySSN("000000001")?.PatNum??0))) };
			yield return new ReadTrial("AccountChargeRuns.GetPatients") { Covers=new[] { "AccountChargeRuns.GetPatients" },Operations=new[] { ApiRowTables.Get<Patient>().List! },Rights=_arrayRightsPatient,Cases=x => {
				List<long> listPatNums=x.GetNums("SELECT PatNum FROM patient WHERE PatStatus!="+(int)PatientStatus.Deleted+" ORDER BY PatNum DESC LIMIT 600");
				return new[] { new ReadCase("600 patients",() => AccountChargeRuns.GetPatients(listPatNums).OrderBy(y => y.PatNum).Select(y => y.PatNum+" "+y.GetNameLF()).ToList()) };
			} };
			yield return new ReadTrial("A statement, for the layout of a run") { Operations=new[] { ApiOperations.GetStatement },Rights=GetRights(ApiOperations.GetStatement),
				Cases=x => x.GetNums("SELECT StatementNum FROM statement WHERE SheetNum=0 OR SheetNum IS NULL ORDER BY StatementNum DESC LIMIT 8").Select(num => new ReadCase("StatementNum "+num,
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
			foreach((EnumPermType permType,string text) in dictWindows.Keys.Where(x => Security.IsAuthorized(x.Item1,true))) {
				yield return MakeLine(dictWindows[(permType,text)]+", \""+text+"\"",permType,0,text);
			}
			foreach(long patNum in readData.GetNums("SELECT PatNum FROM patient WHERE PatStatus=0 ORDER BY PatNum LIMIT 2")) {
				yield return MakeLine("chosen, PatNum "+patNum,EnumPermType.PatientSelected,patNum,"");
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

		///<summary>The parts of the two texts, in the order of the alphabet: the window shows each in one cell.</summary>
		private static DataTable ShowCheck(ClaimSendQueueItem claimSendQueueItem) {
			string Sort(string? text) => string.Join(", ",(text??"").Split(new[] { ", " },StringSplitOptions.RemoveEmptyEntries).Select(x => x.Trim(' ',',')).Where(x => x!="").OrderBy(x => x,StringComparer.Ordinal));
			DataTable table=MakeTable("ClaimNum","MissingData","Warnings");
			table.Rows.Add(claimSendQueueItem.ClaimNum,Sort(claimSendQueueItem.MissingData),Sort(claimSendQueueItem.Warnings));
			return table;
		}
		#endregion The claims to send

		#region Medical Labs
		///<summary>All that the user may see, those without a patient too and alone, the patients with the most, and the days around a report.</summary>
		private static IEnumerable<ReadCase> GetMedLabs(ReadData readData) {
			yield return MakeMedLabs(readData,"all",0,false,false,DateTime.MinValue,DateTime.MinValue);
			yield return MakeMedLabs(readData,"those without a patient too",0,true,false,DateTime.MinValue,DateTime.MinValue);
			yield return MakeMedLabs(readData,"only those without a patient",0,false,true,DateTime.MinValue,DateTime.MinValue);
			foreach(long patNum in readData.GetNums("SELECT PatNum FROM medlab WHERE PatNum>0 GROUP BY PatNum ORDER BY COUNT(*) DESC,PatNum LIMIT 3")) {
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
