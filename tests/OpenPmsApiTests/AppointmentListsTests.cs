// READS-APPT (docs/port-notes/READS-APPT.md, part 4): the lists beside the schedule and Lab Cases, each window read once from a scratch database and once from the stand-in of the API: the same cells; what each
// asks; an open list that only says that something changed; a save's list, pages, no answer; and the faults of the lists that were fixed with it. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Data;
using System.IO;
using System.Linq;
using System.Text.Json.Nodes;
using System.Threading;
using System.Windows.Forms;
using BPROCTests;
using CodeBase;
using DataConnectionBase;
using GroupNoteTests;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.AppointmentsArea;
using OpenPmsDentalBusiness.Api.Rows;
using static OpenPmsApi.Tests.ListWindowRig;
using B=OpenPmsDentalBusiness;
using Crud=OpenPmsDentalBusiness.Crud;
using Recall=OpenPmsDentalBusiness.Recall;
using RecallType=OpenPmsDentalBusiness.RecallType;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class AppointmentListsTests {
		private const string CODE="T0120";
		private static readonly string _dbName=ScratchDb.NewName();
		private static readonly DateTime _date=DateTime.Today.AddDays(20);
		private static string? _skipReason;
		private static string _folderTemp="";
		private static long _provNumDentist;
		private static long _provNumHygienist;
		private static long _defNumZulu;
		private static long _defNumAlpha;
		private static RecallType _recallType=null!;
		private static Laboratory _laboratory=null!;
		private static readonly Dictionary<string,Patient> _dictPatients=new Dictionary<string,Patient>();
		private static readonly Dictionary<string,Appointment> _dictAppts=new Dictionary<string,Appointment>();
		private static readonly Dictionary<string,Recall> _dictRecalls=new Dictionary<string,Recall>();
		private static readonly Dictionary<string,LabCase> _dictLabCases=new Dictionary<string,LabCase>();

		#region The practice
		private static Patient AddPatient(string fName,Action<Patient> action) {
			Patient patient=new Patient { LName="Sampleton",FName=fName,PatStatus=PatientStatus.Patient,PriProv=_provNumDentist,Birthdate=new DateTime(1980,3,4),HmPhone="555-0101",WkPhone="555-0102",
				WirelessPhone="555-0103",Email=fName.ToLowerInvariant()+"@example.com",Address="1 Example St",City="Sampleville",State="CA",Zip="90001" };
			action(patient);
			patient.PatNum=Crud.PatientCrud.Insert(patient);
			if(patient.Guarantor==0) {
				patient.Guarantor=patient.PatNum;
			}
			Crud.PatientCrud.Update(patient);
			return _dictPatients[fName]=Patients.GetPat(patient.PatNum);
		}

		private static Appointment AddAppt(string name,string fName,ApptStatus apptStatus,DateTime dateTime,Action<Appointment>? action=null) {
			Appointment appointment=new Appointment { PatNum=_dictPatients[fName].PatNum,AptStatus=apptStatus,AptDateTime=dateTime,ProvNum=_provNumDentist,Pattern="//XXXXXX//",PatternSecondary="",
				ProcDescript="Exam "+name,ProcsColored="",Note="Note "+name,ProvBarText="",Confirmed=Defs.GetDefsForCategory(DefCat.ApptConfirmed,true)[0].DefNum };
			action?.Invoke(appointment);
			appointment.AptNum=Crud.AppointmentCrud.Insert(appointment);
			return _dictAppts[name]=Crud.AppointmentCrud.SelectOne(appointment.AptNum);
		}

		private static void AddProc(string fName,Action<Procedure> action) {
			Procedure procedure=new Procedure { PatNum=_dictPatients[fName].PatNum,ProcStatus=ProcStat.TP,CodeNum=ProcedureCodes.GetProcCode(CODE).CodeNum,ProcDate=new DateTime(2019,5,6),ProvNum=_provNumDentist };
			action(procedure);
			Crud.ProcedureCrud.Insert(procedure);
		}

		private static void AddRecall(string name,string fName,Action<Recall> action) {
			Recall recall=new Recall { PatNum=_dictPatients[fName].PatNum,RecallTypeNum=_recallType.RecallTypeNum,DateDue=DateTime.Today.AddDays(3),RecallInterval=new B.Interval(0,0,6,0),Note="Note "+name,
				Priority=RecallPriority.ASAP,TimePatternOverride="" };
			action(recall);
			recall.RecallNum=Crud.RecallCrud.Insert(recall);
			_dictRecalls[name]=recall;
		}

		private static void AddLabCase(string name,string fName,Action<LabCase> action) {
			LabCase labCase=new LabCase { PatNum=_dictPatients[fName].PatNum,LaboratoryNum=_laboratory.LaboratoryNum,ProvNum=_provNumDentist,Instructions="Shade "+name,InvoiceNum="" };
			action(labCase);
			labCase.LabCaseNum=Crud.LabCaseCrud.Insert(labCase);
			_dictLabCases[name]=labCase;
		}

		[ClassInitialize]
		public static void ClassInitialize(TestContext testContext) {
			_skipReason=ScratchDb.GetSkipReason();
			if(_skipReason!=null) {
				return;
			}
			if(!Prefs.DictIsNull()) {
				Prefs.ClearCache();//the tests without a database may have filled it with a few values
			}
			_folderTemp=Directory.CreateTempSubdirectory("OpmsLists").FullName;
			LocalWindowSizes.PathOverride=Path.Combine(_folderTemp,"WindowSizes.txt");//not this computer's own
			ScratchDb.Create(_dbName);
			Prefs.UpdateBoolNoCache(PrefName.EasyNoClinics,true);
			Cache.Refresh(InvalidType.AllLocal);
			_provNumDentist=Crud.ProviderCrud.Insert(new Provider { Abbr="DocS",LName="Sample",FName="Dana" });
			_provNumHygienist=Crud.ProviderCrud.Insert(new Provider { Abbr="HygS",LName="Sample",FName="Harper",IsSecondary=true });
			_defNumZulu=Crud.DefCrud.Insert(new Def { Category=DefCat.RecallUnschedStatus,ItemName="Zulu",ItemValue="",ItemOrder=90 });//the lower number has the later name
			_defNumAlpha=Crud.DefCrud.Insert(new Def { Category=DefCat.RecallUnschedStatus,ItemName="Alpha",ItemValue="",ItemOrder=91 });
			Crud.ProcedureCodeCrud.Insert(new ProcedureCode { ProcCode=CODE,Descript="Sample exam",AbbrDesc="Exam",ProcCat=Defs.GetDefsForCategory(DefCat.ProcCodeCats,true)[0].DefNum });
			_recallType=new RecallType { Description="Sample recall",DefaultInterval=new B.Interval(0,0,6,0),TimePattern="/XX/",Procedures=CODE };
			_recallType.RecallTypeNum=Crud.RecallTypeCrud.Insert(_recallType);
			_laboratory=new Laboratory { Description="Sample Lab",Phone="555-0150" };
			_laboratory.LaboratoryNum=Crud.LaboratoryCrud.Insert(_laboratory);
			Cache.Refresh(InvalidType.AllLocal);
			Patient patientAnna=AddPatient("Anna",x => { x.PreferConfirmMethod=ContactMethod.Email;x.MedUrgNote="Latex";x.Premed=true;x.AddrNote="Ring twice";x.Preferred="Annie"; });
			AddPatient("Ben",x => { x.Guarantor=patientAnna.PatNum;x.PreferConfirmMethod=ContactMethod.TextMessage;x.TxtMsgOk=YN.Yes; });
			AddPatient("Cleo",x => { x.PreferConfirmMethod=ContactMethod.WkPhone;x.Birthdate=new DateTime(2012,7,8); });
			AddAppt("U1","Anna",ApptStatus.UnschedList,DateTime.Today.AddDays(-10).AddHours(9),x => { x.UnschedStatus=_defNumZulu;x.IsHygiene=true;x.ProvHyg=_provNumHygienist; });
			AddAppt("U2","Ben",ApptStatus.UnschedList,DateTime.Today.AddDays(-5).AddHours(10),x => x.UnschedStatus=_defNumAlpha);
			AddAppt("P1","Cleo",ApptStatus.Planned,DateTime.Today.AddDays(-3),x => x.UnschedStatus=_defNumAlpha);
			AddAppt("P2","Anna",ApptStatus.Planned,DateTime.Today.AddDays(-2),x => { x.UnschedStatus=_defNumZulu;x.IsHygiene=true;x.ProvHyg=_provNumHygienist; });
			AddAppt("A1","Cleo",ApptStatus.Scheduled,_date.AddDays(5).AddHours(8),x => x.Priority=ApptPriority.ASAP);
			AddAppt("A2","Ben",ApptStatus.Scheduled,_date.AddDays(6).AddHours(8),x => { x.Priority=ApptPriority.ASAP;x.IsHygiene=true;x.ProvHyg=_provNumHygienist; });
			AddAppt("C1","Anna",ApptStatus.Scheduled,_date);//at 0:00
			AddAppt("C2","Ben",ApptStatus.Scheduled,_date.AddHours(9));
			AddAppt("C3","Cleo",ApptStatus.Scheduled,_date.AddHours(11));
			AddAppt("L1","Cleo",ApptStatus.Planned,_date.AddDays(1));//the day after, at its midnight
			AddProc("Anna",x => x.AptNum=_dictAppts["U1"].AptNum);
			AddProc("Cleo",x => x.PlannedAptNum=_dictAppts["P1"].AptNum);
			foreach(int hour in new[] { 8,9 }) {//two computers wrote it
				DataCore.NonQ("INSERT INTO securitylog (PermType,UserNum,LogDateTime,LogText,PatNum,FKey) VALUES("+POut.Int((int)EnumPermType.AppointmentCreate)+",1,"
					+POut.DateT(new DateTime(2026,3,2,hour,0,0))+",'',"+POut.Long(_dictPatients["Ben"].PatNum)+","+POut.Long(_dictAppts["C2"].AptNum)+")");
			}
			AddRecall("R1","Anna",x => x.RecallStatus=_defNumAlpha);
			AddRecall("R2","Cleo",x => { x.DateDue=DateTime.Today.AddDays(5); });
			AddRecall("R3","Ben",x => x.IsDisabled=true);
			AddLabCase("K1","Ben",x => { x.AptNum=_dictAppts["C2"].AptNum;x.DateTimeSent=DateTime.Today.AddHours(8); });
			AddLabCase("K2","Cleo",x => { x.AptNum=_dictAppts["C3"].AptNum;x.DateTimeSent=DateTime.Today.AddHours(8);x.DateTimeRecd=DateTime.Today.AddHours(9); });
			AddLabCase("K3","Cleo",x => x.PlannedAptNum=_dictAppts["L1"].AptNum);
			AddLabCase("K4","Anna",x => { });
		}

		[ClassCleanup]
		public static void ClassCleanup() {
			if(_skipReason==null) {
				ScratchDb.Drop(_dbName);
				LocalWindowSizes.PathOverride=null;
				Directory.Delete(_folderTemp,recursive:true);
			}
			Prefs.ClearCache();//the other tests of this assembly have no database
			Security.CurUser=null;
		}

		[TestInitialize]
		public void TestInitialize() {
			if(_skipReason!=null) {
				Assert.Inconclusive(_skipReason);
			}
		}
		#endregion The practice

		#region The answers
		private static DateTimeOffset? ToApi(DateTime dateTime) {
			return dateTime.Year<1880 ? (DateTimeOffset?)null : new DateTimeOffset(dateTime);
		}

		private static Patient GetPatient(long patNum) {
			return _dictPatients.Values.First(x => x.PatNum==patNum);
		}

		private static JsonObject MakeWorklist(Dictionary<string,string> dictQuery,int countPage,params string[] arrayNames) {
			List<Appointment> listAppointments=arrayNames.Select(x => _dictAppts[x]).ToList();
			JsonObject jsonObject=ListsPractice.MakePage(dictQuery,listAppointments.Select(x => ScreenPractice.ToNode(new AppointmentWorklistRow { AptNum=x.AptNum,PatNum=x.PatNum,AptDateTime=ToApi(x.AptDateTime),
				AptStatus=x.AptStatus.ToString(),UnschedStatus=x.UnschedStatus==0 ? (long?)null : x.UnschedStatus,ProvNum=x.ProvNum,ProvHyg=x.ProvHyg==0 ? (long?)null : x.ProvHyg,IsHygiene=x.IsHygiene,
				ProcDescript=x.ProcDescript,Note=x.Note,Pattern=x.Pattern,Priority=x.Priority.ToString(),ETag="\"e"+x.AptNum+"\"" })).ToList(),countPage);
			List<Patient> listPatients=jsonObject["Items"]!.AsArray().Select(x => GetPatient((long)x!["PatNum"]!)).Distinct().ToList();
			jsonObject["Patients"]=ScreenPractice.ToArray(listPatients.Select(x => ScreenPractice.ToNode(new AppointmentWorklistPatient { PatNum=x.PatNum,LName=x.LName,FName=x.FName,MiddleI=x.MiddleI,Preferred=x.Preferred,
				PatStatus=x.PatStatus.ToString() })));
			jsonObject["Covers"]=new JsonObject { ["PatNums"]=AppointmentCalls.ToArray(listPatients.Select(x => x.PatNum).ToList()) };
			return jsonObject;
		}

		private static JsonObject MakeConfirmations(Dictionary<string,string> dictQuery,params string[] arrayNames) {
			IEnumerable<Appointment> enumerableAppointments=arrayNames.Select(x => _dictAppts[x]);
			if(dictQuery.TryGetValue("AptNums",out string? aptNums)) {
				enumerableAppointments=aptNums.Split(',').Select(x => _dictAppts.Values.First(y => y.AptNum==long.Parse(x)));
			}
			JsonObject jsonObject=ListsPractice.MakePage(dictQuery,enumerableAppointments.Select(x => ScreenPractice.ToNode(new ConfirmationListRow { AptNum=x.AptNum,PatNum=x.PatNum,AptDateTime=ToApi(x.AptDateTime),
				AptStatus=x.AptStatus.ToString(),Confirmed=x.Confirmed,ProcDescript=x.ProcDescript,Note=x.Note,ProvNum=x.ProvNum,ETag="\"e"+x.AptNum+"\"",
				DateTimeScheduled=x.AptNum==_dictAppts["C2"].AptNum ? new DateTimeOffset(new DateTime(2026,3,2,8,0,0)) : (DateTimeOffset?)null })).ToList());
			List<Patient> listPatients=jsonObject["Items"]!.AsArray().Select(x => GetPatient((long)x!["PatNum"]!)).ToList();
			listPatients=listPatients.Concat(listPatients.Select(x => GetPatient(x.Guarantor))).Distinct().ToList();
			bool isWithAddresses=dictQuery.ContainsKey("Parts");
			jsonObject["Patients"]=ScreenPractice.ToArray(listPatients.Select(x => ScreenPractice.ToNode(new ConfirmationListPatient { PatNum=x.PatNum,Guarantor=x.Guarantor,LName=x.LName,FName=x.FName,MiddleI=x.MiddleI,
				Preferred=x.Preferred,AgeYears=Patients.DateToAge(x.Birthdate),PriProv=x.PriProv,HmPhone=x.HmPhone,WkPhone=x.WkPhone,WirelessPhone=x.WirelessPhone,TxtMsgOk=x.TxtMsgOk.ToString(),Email=x.Email,
				PreferConfirmMethod=x.PreferConfirmMethod.ToString(),AddrNote=x.AddrNote,Premed=x.Premed,MedUrgNote=x.MedUrgNote,Address=isWithAddresses ? x.Address : null,Address2=isWithAddresses ? x.Address2 : null,
				City=isWithAddresses ? x.City : null,State=isWithAddresses ? x.State : null,Zip=isWithAddresses ? x.Zip : null })));
			jsonObject["Covers"]=new JsonObject { ["PatNums"]=AppointmentCalls.ToArray(listPatients.Select(x => x.PatNum).ToList()) };
			return jsonObject;
		}

		private static JsonObject MakeRecalls(Dictionary<string,string> dictQuery,params string[] arrayNames) {
			JsonObject jsonObject=ListsPractice.MakePage(dictQuery,arrayNames.Select(x => {
				Recall recall=_dictRecalls[x];
				Patient patient=GetPatient(recall.PatNum);
				Patient guarantor=GetPatient(patient.Guarantor);
				return ScreenPractice.ToNode(new RecallListRow { RecallNum=recall.RecallNum,PatNum=recall.PatNum,LName=patient.LName,FName=patient.FName,Preferred=patient.Preferred,AgeYears=Patients.DateToAge(patient.Birthdate),
					DateDue=DateOnly.FromDateTime(recall.DateDue),RecallTypeNum=recall.RecallTypeNum,RecallStatus=recall.RecallStatus==0 ? (long?)null : recall.RecallStatus,Note=recall.Note,Priority=recall.Priority.ToString(),
					RecallInterval=new OpenPmsDentalBusiness.Api.Interval { Months=6 },HmPhone=patient.HmPhone,WkPhone=patient.WkPhone,WirelessPhone=patient.WirelessPhone,Email=patient.Email,
					PreferRecallMethod=patient.PreferRecallMethod.ToString(),Guarantor=guarantor.PatNum,GuarantorEmail=guarantor.Email,GuarantorFName=guarantor.FName,GuarantorLName=guarantor.LName,NumReminders=0,
					ETag="\"r"+recall.RecallNum+"\"" });
			}).ToList());
			jsonObject["Covers"]=new JsonObject { ["PatNums"]=AppointmentCalls.ToArray(arrayNames.Select(x => _dictRecalls[x].PatNum).ToList()) };
			return jsonObject;
		}

		private static JsonObject MakeLabCases(Dictionary<string,string> dictQuery,params string[] arrayNames) {
			JsonObject jsonObject=ListsPractice.MakePage(dictQuery,arrayNames.Select(x => {
				LabCase labCase=_dictLabCases[x];
				Patient patient=GetPatient(labCase.PatNum);
				Appointment? appointment=_dictAppts.Values.FirstOrDefault(y => y.AptNum==labCase.AptNum || y.AptNum==labCase.PlannedAptNum);
				return ScreenPractice.ToNode(new LabCaseShown { LabCaseNum=labCase.LabCaseNum,PatNum=labCase.PatNum,LName=patient.LName,FName=patient.FName,MiddleI=patient.MiddleI,Preferred=patient.Preferred,
					AptNum=appointment?.AptNum,AptStatus=appointment?.AptStatus.ToString(),AptDateTime=appointment==null ? null : ToApi(appointment.AptDateTime),ProcDescript=appointment?.ProcDescript??"",
					LaboratoryNum=labCase.LaboratoryNum,LaboratoryName=_laboratory.Description,LaboratoryPhone=_laboratory.Phone,Instructions=labCase.Instructions,DateTimeSent=ToApi(labCase.DateTimeSent),
					DateTimeRecd=ToApi(labCase.DateTimeRecd),DateTimeChecked=ToApi(labCase.DateTimeChecked),ETag="\"k"+labCase.LabCaseNum+"\"" });
			}).ToList());
			jsonObject["Covers"]=new JsonObject { ["PatNums"]=AppointmentCalls.ToArray(arrayNames.Select(x => _dictLabCases[x].PatNum).ToList()) };
			return jsonObject;
		}
		#endregion The answers

		#region The rig
		///<summary>The program with one of the two ways to read.</summary>
		private sealed class Rig:ListWindowRig {
			public Rig(bool isApi):base(_dbName,ApiArea.Appointments,isApi) {
			}
		}

		///<summary>The rows of the same window, read from the database and from the API; the two are the same. Returns them, and what the API was asked.</summary>
		private static (List<string> listRows,string asked) Compare<T>(Func<T> funcMake,string methodLoad,string gridName,string methodFill,Action<T> actionSet,string path,
			Func<Dictionary<string,string>,JsonObject> funcMakeList) where T:Form
		{
			return ListWindowRig.CompareBoth(x => new Rig(x),funcMake,methodLoad,gridName,methodFill,actionSet,path,funcMakeList);
		}
		#endregion The rig

		#region The same in both ways to read
		[TestMethod]
		public void UnscheduledList_IsTheSame_ByStatusName_WithTheHygienist() {
			(List<string> listRows,string asked)=Compare(() => new FormUnsched(),"FormUnsched_Load","grid","FillGrid",x => WindowRig.Get<OpenPmsDental.UI.ComboBox>(x,"comboOrder").SelectedIndex=0,ListsPractice.WORKLIST,
				x => MakeWorklist(x,1000,"U2","U1"));
			Assert.AreEqual(2,listRows.Count);
			StringAssert.StartsWith(listRows[0],"Sampleton, Ben|"+_dictAppts["U2"].AptDateTime.ToShortDateString()+"|");
			StringAssert.Contains(listRows[0],"|Alpha|DocS|Exam U2|Note U2");//G2: by number, Zulu is first
			StringAssert.StartsWith(listRows[1],"Sampleton, 'Annie' Anna|");
			StringAssert.Contains(listRows[1],"|Zulu|HygS|Exam U1|Note U1");//G3
			StringAssert.StartsWith(asked,"/appointments/Worklist?List=Unscheduled&Order=Status&");
			Assert.IsFalse(asked.Contains('\n'),asked);
		}

		[TestMethod]
		public void PlannedTracker_IsTheSame() {
			(List<string> listRows,string asked)=Compare(() => new FormTrackNext(),"FormTrackNext_Load","gridMain","butRefresh_Click",x => WindowRig.Get<OpenPmsDental.UI.ComboBox>(x,"comboOrder").SelectedIndex=2,
				ListsPractice.WORKLIST,x => MakeWorklist(x,1000,"P1","P2"));
			Assert.AreEqual(2,listRows.Count);
			StringAssert.Contains(listRows[1],"|Zulu|HygS|Exam P2|Note P2");
			StringAssert.StartsWith(asked,"/appointments/Worklist?List=Planned&Order=Date");
			Assert.IsFalse(asked.Contains('\n'),asked);
		}

		[TestMethod]
		public void AsapList_Appointments_AreTheSame() {
			(List<string> listRows,string asked)=Compare(() => new FormASAP(),"FormASAP_Load","gridAppts","FillGridAppts",x => { },ListsPractice.WORKLIST,x => MakeWorklist(x,1000,"A1","A2"));
			Assert.AreEqual(2,listRows.Count);
			StringAssert.StartsWith(listRows[0],"Sampleton, Cleo|");
			Assert.AreEqual("/appointments/Worklist?List=Asap",asked);
		}

		[TestMethod]
		public void AsapList_Recalls_AreTheSame_WithoutTheDisabledOnes() {
			(List<string> listRows,string asked)=Compare(() => new FormASAP(),"FormASAP_Load","gridRecalls","FillGridRecalls",x => { },ListsPractice.RECALLS,x => MakeRecalls(x,"R1","R2"));
			Assert.AreEqual(2,listRows.Count);//G4: not Ben's
			StringAssert.StartsWith(asked,"/recalls/List?DateStart=");
			StringAssert.Contains(asked,"&Priority=ASAP");
			Assert.IsFalse(asked.Contains('\n'),asked);
		}

		[TestMethod]
		public void ConfirmationList_IsTheSame_AlsoByFamily() {
			foreach(bool isGrouped in new[] { false,true }) {
				(List<string> listRows,string asked)=Compare(() => new FormConfirmList(),"FormConfirmList_Load","gridMain","FillMain",x => SetDays(x,isGrouped),ListsPractice.CONFIRMATIONS,
					x => MakeConfirmations(x,"C1","C2","C3"));
				Assert.AreEqual(3,listRows.Count,"One row for each, also for the one with two entries, and the one at 0:00.");
				StringAssert.StartsWith(listRows[0],_date.ToString()+"|Unknown|");
				StringAssert.Contains(listRows[0],"|anna@example.com|Ring twice|");
				StringAssert.Contains(listRows[0],"Premedicate\r\nLatex");
				StringAssert.StartsWith(listRows[1],_date.AddHours(9)+"|"+new DateTime(2026,3,2,8,0,0)+"|");//G1: the first entry
				StringAssert.Contains(listRows[1],isGrouped ? "|anna@example.com|" : "|Text:555-0103|");
				StringAssert.Contains(listRows[2],"|Wk:555-0102|");
				Assert.AreEqual("/appointments/Confirmations?DateFrom="+_date.ToString("yyyy-MM-dd")+"&DateTo="+_date.ToString("yyyy-MM-dd")+(isGrouped ? "&IsGroupedByFamily=true" : ""),asked);
			}
		}

		private static void SetDays(FormConfirmList formConfirmList,bool isGrouped=false) {
			foreach(string name in new[] { "textDateFrom","textDateTo" }) {
				WindowRig.Get<Control>(formConfirmList,name).Text=_date.ToShortDateString();
			}
			WindowRig.Get<OpenPmsDental.UI.CheckBox>(formConfirmList,"checkGroupFamilies").Checked=isGrouped;
		}

		private static void SetDays(FormLabCases formLabCases) {
			foreach(string name in new[] { "textDateFrom","textDateTo" }) {
				WindowRig.Get<Control>(formLabCases,name).Text=_date.ToShortDateString();
			}
			WindowRig.Get<OpenPmsDental.UI.CheckBox>(formLabCases,"checkShowUnattached").Checked=true;
		}

		///<summary>Lab Cases, 3: the planned appointment of the day after stands at the midnight that ends the last day.</summary>
		[TestMethod]
		public void LabCases_AreTheSame_WithoutTheDayAfter() {
			(List<string> listRows,string asked)=Compare(() => new FormLabCases(),"FormLabCases_Load","gridMain","FillGrid",SetDays,ListsPractice.LABCASES,x => MakeLabCases(x,"K4","K1","K2"));
			Assert.AreEqual(3,listRows.Count,string.Join("\n",listRows));
			Assert.AreEqual("|||Sampleton, 'Annie' Anna |Not Sent|Sample Lab|555-0150|Shade K4",listRows[0]);
			StringAssert.EndsWith(listRows[1],"|Scheduled|Exam C2|Sampleton, Ben |Sent|Sample Lab|555-0150|Shade K1");
			StringAssert.EndsWith(listRows[2],"|Scheduled|Exam C3|Sampleton, Cleo |Received|Sample Lab|555-0150|Shade K2");
			Assert.AreEqual("/labcases/ByAppointment?DateFrom="+_date.ToString("yyyy-MM-dd")+"&DateTo="+_date.ToString("yyyy-MM-dd")+"&WithUnattached=true",asked);
		}

		///<summary>For postcards and labels, and what a message says of the appointment.</summary>
		[TestMethod]
		public void ConfirmationList_TheAddresses_AreTheSame_InOneCall() {
			List<long> listAptNums=new[] { "C3","C2","C1" }.Select(x => _dictAppts[x].AptNum).ToList();
			foreach(bool isGrouped in new[] { false,true }) {
				string WriteTable(DataTable table) => string.Join("\n",table.Rows.Cast<DataRow>().Select(x => string.Join("|",table.Columns.Cast<DataColumn>().Select(y => y.ColumnName+"="+x[y]))));
				string database;
				using(new Rig(isApi:false)) {
					database=WriteTable(Appointments.GetAddrTable(listAptNums,isGrouped));
				}
				using Rig rig=new Rig(isApi:true);
				rig.Practice.DictLists[ListsPractice.CONFIRMATIONS]=x => MakeConfirmations(x);
				(DataTable table,List<Appointment> listAppointments)=AppointmentLists.GetAddresses(listAptNums,isGrouped);
				Assert.AreEqual(database,WriteTable(table));
				CollectionAssert.AreEquivalent(listAptNums,listAppointments.Select(x => x.AptNum).ToList());
				Assert.AreEqual("/appointments/Confirmations?AptNums="+string.Join(",",listAptNums)+"&Limit=3&Parts=Addresses",rig.TakeAsked());
				Appointment appointment=AppointmentLists.GetForMessages(new List<long> { listAptNums[1] }).Single();
				Assert.AreEqual(_dictAppts["C2"].AptDateTime,appointment.AptDateTime);
				Assert.AreEqual("/appointments/Confirmations?AptNums="+listAptNums[1]+"&Limit=1",rig.TakeAsked());
			}
		}
		#endregion The same in both ways to read

		#region An open list
		private static ApiListWindow<List<AppointmentWorklistItem>> GetList(Form form,string name="_apiList") {
			return WindowRig.Get<ApiListWindow<List<AppointmentWorklistItem>>>(form,name);
		}

		///<summary>Nothing moves by itself: the title says it, once. Refresh brings the list with the same appointment chosen, wherever it stands now.</summary>
		[TestMethod]
		public void AnOpenList_SaysThatSomethingChanged_AndRefreshBringsIt() {
			using Rig rig=new Rig(isApi:true);
			string[] arrayNames={ "U2","U1" };
			rig.Practice.DictLists[ListsPractice.WORKLIST]=x => MakeWorklist(x,1000,arrayNames);
			InWindow(() => new FormUnsched(),"FormUnsched_Load",form => {
				GridOD grid=WindowRig.Get<GridOD>(form,"grid");
				string title=grid.Title;
				WindowRig.Call(form,"FillGrid");
				WaitUntil(() => grid.ListGridRows.Count==2,"the list");
				Pump();
				grid.SetSelected(1,true);
				rig.TakeAsked();
				arrayNames=new[] { "U1" };
				rig.Happens("appointment.updated",_dictPatients["Ben"].PatNum);
				WaitUntil(() => grid.Title!=title,"the title");
				string titleTold=grid.Title;
				StringAssert.StartsWith(titleTold,title+" - something changed at ");
				StringAssert.EndsWith(titleTold,"; Refresh shows it");
				rig.Happens("appointment.updated",_dictPatients["Anna"].PatNum);
				Pump(500);
				Assert.AreEqual(titleTold,grid.Title);
				Assert.AreEqual(2,grid.ListGridRows.Count);
				Assert.AreEqual("",rig.TakeAsked());
				WindowRig.Call(form,"FillGrid");//as when a filter is touched and is as it was
				Pump(300);
				Assert.AreEqual("",rig.TakeAsked());
				WindowRig.Call(form,"butRefresh_Click");
				WaitUntil(() => grid.ListGridRows.Count==1,"the new list");
				Assert.AreEqual(title,grid.Title);
				CollectionAssert.AreEqual(new[] { 0 },grid.SelectedIndices);
				Assert.AreEqual(1,rig.TakeAsked().Split('\n').Length);
			});
		}

		///<summary>With other filters the old rows are gone while the answer is on its way, and nothing of them stays chosen.</summary>
		[TestMethod]
		public void WithoutAnAnswer_TheRowsAreGone_TheReasonIsThere_AndTheListComesByItself() {
			using Rig rig=new Rig(isApi:true);
			rig.Practice.DictLists[ListsPractice.WORKLIST]=x => MakeWorklist(x,1000,"U2","U1");
			InWindow(() => new FormUnsched(),"FormUnsched_Load",form => {
				GridOD grid=WindowRig.Get<GridOD>(form,"grid");
				WindowRig.Call(form,"FillGrid");
				WaitUntil(() => grid.ListGridRows.Count==2,"the list");
				grid.SetSelected(1,true);
				rig.Practice.IsDown=true;
				WindowRig.Get<OpenPmsDental.UI.ComboBox>(form,"comboOrder").SelectedIndex=1;
				WindowRig.Call(form,"FillGrid");
				ScreenNoticePanel screenNoticePanel=grid.Parent!.Controls.OfType<ScreenNoticePanel>().Single();
				WaitUntil(() => screenNoticePanel.Visible || GetList(form).State==ScreenLoadState.Failed,"the reason");
				WaitUntil(() => grid.ListGridRows.Count==0,"no rows of the other question");
				WaitUntil(() => screenNoticePanel.Kind==ScreenLoadNoticeKind.Failed,"the text");
				Assert.AreEqual(grid.Bounds,screenNoticePanel.Bounds);
				screenNoticePanel.Width-=2;//as the layout manager may round it at 150%
				Assert.AreEqual(grid.Bounds,screenNoticePanel.Bounds,"No edge of the list shows beside it.");
				form.Size=new System.Drawing.Size(form.Width+60,form.Height+40);
				Assert.AreEqual(grid.Bounds,screenNoticePanel.Bounds,"The window changed its size.");
				rig.Practice.IsDown=false;
				WaitUntil(() => grid.ListGridRows.Count==2,"the list by itself");
				Assert.AreEqual(0,grid.SelectedIndices.Length);
			});
		}

		[TestMethod]
		public void AListInPages_IsDrawnWithAllOfThem() {
			using Rig rig=new Rig(isApi:true);
			rig.Practice.DictLists[ListsPractice.WORKLIST]=x => MakeWorklist(x,2,"P1","P2","L1");
			InWindow(() => new FormTrackNext(),"FormTrackNext_Load",form => {
				GridOD grid=WindowRig.Get<GridOD>(form,"gridMain");
				WaitUntil(() => grid.ListGridRows.Count>0,"the list");
				Assert.AreEqual(3,grid.ListGridRows.Count);
				Assert.IsFalse(GetRows(grid).Any(x => x.StartsWith("UNKNOWN")),"the names of every page");
				string[] arrayAsked=rig.TakeAsked().Split('\n').Where(x => x.StartsWith("/appointments/Worklist")).ToArray();
				Assert.AreEqual(2,arrayAsked.Length);
				Assert.AreEqual(arrayAsked[0]+"&Offset=2",arrayAsked[1]);
			});
		}

		///<summary>A list that is printed, or whose patients are written to, while it is on its way would be the empty one, or that of other filters.</summary>
		[TestMethod]
		public void WhileAListLoads_NothingIsPrintedOrSentOfIt() {
			using Rig rig=new Rig(isApi:true);
			rig.Practice.DictLists[ListsPractice.WORKLIST]=x => MakeWorklist(x,1000,"U2","U1");
			rig.Practice.DictLists[ListsPractice.RECALLS]=x => MakeRecalls(x,"R1","R2");
			rig.Practice.DictLists[ListsPractice.LABCASES]=x => MakeLabCases(x,"K4","K1");
			rig.Practice.DictLists[ListsPractice.CONFIRMATIONS]=x => MakeConfirmations(x,"C1","C2");
			rig.AssertWaitsForItsList(() => new FormUnsched(),"FormUnsched_Load",x => { },"_apiList","FillGrid","butPrint_Click");
			rig.AssertWaitsForItsList(() => new FormTrackNext(),"FormTrackNext_Load",x => { },"_apiList","RefreshAptList","butPrint_Click");
			rig.AssertWaitsForItsList(() => new FormASAP(),"FormASAP_Load",x => { },"_apiListAppts","FillGridAppts","butPrint_Click");
			rig.AssertWaitsForItsList(() => new FormLabCases(),"FormLabCases_Load",x => SetDays(x),"_apiList","FillGrid","butPrint_Click");
			rig.AssertWaitsForItsList(() => new FormConfirmList(),"FormConfirmList_Load",x => SetDays(x),"_apiList","FillMain","butReport_Click","butLabels_Click","butPostcards_Click","butEmail_Click","butText_Click",
				"butPrint_Click");
		}

		///<summary>One call for the status of two, and the list comes with it: no read before and none after.</summary>
		[TestMethod]
		public void ConfirmationList_AStatusForTwo_IsOneCall_AndBringsTheList() {
			using Rig rig=new Rig(isApi:true);
			rig.Practice.PathInSaves=ListsPractice.CONFIRMATIONS;
			long defNum=Defs.GetDefsForCategory(DefCat.ApptConfirmed,true)[1].DefNum;
			long defNumWas=_dictAppts["C2"].Confirmed;
			rig.Practice.DictLists[ListsPractice.CONFIRMATIONS]=x => MakeConfirmations(x,"C1","C2","C3");
			rig.Kit!.Api.Serve(ApiOperations.ConfirmAppointments,call => {
				_dictAppts["C2"].Confirmed=defNum;
				_dictAppts["C3"].Confirmed=defNum;
				rig.Practice.Change();
				return new JsonObject { ["AptNumsGone"]=new JsonArray() };
			});
			try {
				InWindow(() => new FormConfirmList(),"FormConfirmList_Load",form => {
					SetDays(form);
					WindowRig.Call(form,"FillMain");
					GridOD grid=WindowRig.Get<GridOD>(form,"gridMain");
					WaitUntil(() => grid.ListGridRows.Count==3,"the list");
					grid.SetSelected(1,true);
					grid.SetSelected(2,true);
					rig.TakeAsked();
					WindowRig.Get<OpenPmsDental.UI.ComboBox>(form,"comboStatus").SelectedIndex=1;
					WindowRig.Call(form,"comboStatus_SelectionChangeCommitted");
					string name=Defs.GetName(DefCat.ApptConfirmed,defNum);
					WaitUntil(() => GetRows(grid).Count(x => x.Contains("|"+name+"|"))==2,"the new status");
					Pump(300);
					Assert.AreEqual("POST /appointments/ConfirmMany",rig.TakeAsked());
					CollectionAssert.AreEqual(new[] { 1,2 },grid.SelectedIndices);
				});
			}
			finally {
				_dictAppts["C2"].Confirmed=defNumWas;
				_dictAppts["C3"].Confirmed=defNumWas;
			}
		}

		///<summary>With a mistyped first day the list had every appointment before the last one, and the messages went to all of them.</summary>
		[TestMethod]
		public void ConfirmationList_WithAMistypedDate_StaysAsItIs_AndIsNotPrinted() {
			using Rig rig=new Rig(isApi:true);
			rig.Practice.DictLists[ListsPractice.CONFIRMATIONS]=x => MakeConfirmations(x,"C1","C2","C3");
			List<string> listMessages=InWindow(() => new FormConfirmList(),"FormConfirmList_Load",form => {
				SetDays(form);
				WindowRig.Call(form,"FillMain");
				GridOD grid=WindowRig.Get<GridOD>(form,"gridMain");
				WaitUntil(() => grid.ListGridRows.Count==3,"the list");
				rig.TakeAsked();
				WindowRig.Get<Control>(form,"textDateFrom").Text="13/45/2026";
				foreach(string method in new[] { "butRefresh_Click","CheckGroupFamilies_Click","butPrint_Click" }) {
					WindowRig.Call(form,method);
				}
				Pump(300);
				Assert.AreEqual("",rig.TakeAsked());
				Assert.AreEqual(3,grid.ListGridRows.Count);
			});
			Assert.AreEqual(3,listMessages.Count,string.Join("\n",listMessages));
			Assert.IsTrue(listMessages.All(x => x.Contains("Please enter a valid date.")),string.Join("\n",listMessages));
		}

		///<summary>With nobody selected they go to the whole list. It is refused with a mistyped first date, without one, and until the list was read again after that. To somebody who is selected they go without a first date.</summary>
		[TestMethod]
		public void ConfirmationList_NoMessages_WithoutAFirstDate() {
			using Rig rig=new Rig(isApi:true);
			rig.Practice.DictLists[ListsPractice.CONFIRMATIONS]=x => MakeConfirmations(x,"C1","C2","C3");
			List<string> listExpected=new List<string>();
			List<string> listMessages=InWindow(() => new FormConfirmList(),"FormConfirmList_Load",form => {
				GridOD grid=WindowRig.Get<GridOD>(form,"gridMain");
				void Fill(string dateFrom) {
					WindowRig.Get<Control>(form,"textDateFrom").Text=dateFrom;
					WindowRig.Call(form,"FillMain");
					Pump(300);
				}
				void AssertNotSent(string message) {
					foreach(string method in new[] { "butEmail_Click","butText_Click","butPostcards_Click" }) {
						WindowRig.Call(form,method);
						listExpected.Add(message);
					}
					Assert.AreEqual(0,grid.SelectedIndices.Length,message);
				}
				SetDays(form);
				WindowRig.Call(form,"FillMain");
				WaitUntil(() => grid.ListGridRows.Count==3,"the list");
				WindowRig.Get<Control>(form,"textDateFrom").Text="13/45/2026";
				AssertNotSent("Please enter a valid date.");
				Fill("13/45/2026");//as after a status was set
				listExpected.Add("Please enter a valid date.");
				WindowRig.Get<Control>(form,"textDateFrom").Text=_date.ToShortDateString();
				AssertNotSent("Please press Refresh first.");
				Fill("");
				WaitUntil(() => grid.ListGridRows.Count==3,"the list without a first date, on the screen as before");
				AssertNotSent("Please enter a first date.");
				grid.SetSelected(1,true);
				Assert.IsTrue((bool)typeof(FormConfirmList).GetMethod("IsListToSend",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic)!.Invoke(form,null)!,"It asked for a first date for one patient, too.");
				grid.SetAll(false);
				WindowRig.Get<Control>(form,"textDateFrom").Text=_date.ToShortDateString();
				AssertNotSent("Please press Refresh first.");
			});
			Assert.AreEqual(listExpected.Count,listMessages.Count,string.Join("\n",listMessages));
			for(int i=0;i<listExpected.Count;i++) {
				StringAssert.Contains(listMessages[i],listExpected[i],string.Join("\n",listMessages));
			}
		}

		///<summary>The last of a family whose appointment is gone left the family's other appointments to the next family's message.</summary>
		[TestMethod]
		public void ConfirmationList_WhoseAppointmentIsGone_IsChosenNoMore_BeforeTheMessagesAreMade() {
			using Rig rig=new Rig(isApi:true);
			rig.Practice.DictLists[ListsPractice.CONFIRMATIONS]=x => MakeConfirmations(x,"C1","C2","C3");
			List<string> listMessages=InWindow(() => new FormConfirmList(),"FormConfirmList_Load",form => {
				SetDays(form);
				WindowRig.Call(form,"FillMain");
				GridOD grid=WindowRig.Get<GridOD>(form,"gridMain");
				WaitUntil(() => grid.ListGridRows.Count==3,"the list");
				grid.SetAll(true);
				System.Reflection.MethodInfo methodInfo=typeof(FormConfirmList).GetMethod("LeaveOutDeleted",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic)!;
				bool LeaveOut(params string[] arrayNamesThere) => (bool)methodInfo.Invoke(form,new object[] { arrayNamesThere.Select(x => _dictAppts[x]).ToList() })!;
				Assert.IsTrue(LeaveOut("C1","C3"));
				CollectionAssert.AreEqual(new[] { 0,2 },grid.SelectedIndices);
				Assert.IsFalse(LeaveOut());
				Assert.AreEqual(0,grid.SelectedIndices.Length);
			});
			StringAssert.Contains(listMessages.Single(),"No message was sent.");
		}

		[TestMethod]
		public void AsapList_HygieneOnly_IsOfTheListThatIsThere() {
			using Rig rig=new Rig(isApi:true);
			rig.Practice.DictLists[ListsPractice.WORKLIST]=x => MakeWorklist(x,1000,"A1","A2");
			InWindow(() => new FormASAP(),"FormASAP_Load",form => {
				WindowRig.Call(form,"FillGridAppts");
				GridOD grid=WindowRig.Get<GridOD>(form,"gridAppts");
				WaitUntil(() => grid.ListGridRows.Count==2,"the list");
				rig.TakeAsked();
				WindowRig.Get<OpenPmsDental.UI.ComboBox>(form,"comboShowHygiene").SelectedIndex=2;
				WindowRig.Call(form,"comboShowHygiene_SelectionChangeCommitted");
				Assert.AreEqual("Sampleton, Ben",GetRows(grid).Single().Split('|')[0]);
				Assert.AreEqual("",rig.TakeAsked());
			});
		}

		///<summary>Make Appointment for a recall: the patient, and into whom they were merged, in one question that needs no module of the family; a patient who has died gets no appointment.</summary>
		[TestMethod]
		public void AsapList_MakeAppointment_AsksOnceForAPatient() {
			using Rig rig=new Rig(isApi:true);
			rig.Practice.DictLists[ListsPractice.RECALLS]=x => MakeRecalls(x,"R1","R2");
			foreach(long patNum in new[] { _dictRecalls["R1"].PatNum,_dictRecalls["R2"].PatNum }) {
				JsonObject jsonObject=ListsPractice.FromDatabase(() => MakePatientAppointments(patNum));
				jsonObject["Patient"]!["PatStatus"]="Deceased";
				rig.Kit!.Api.Documents[PathOfAppointments(patNum)]=jsonObject;
			}
			List<string> listMessages=WindowRig.Run(() => {
				using FormASAP form=new FormASAP();
				Assert.AreNotEqual(IntPtr.Zero,form.Handle);
				WindowRig.Call(form,"FormASAP_Load");
				WindowRig.Call(form,"FillGridRecalls");
				GridOD grid=WindowRig.Get<GridOD>(form,"gridRecalls");
				WaitUntil(() => grid.ListGridRows.Count==2,"the list");
				grid.SetSelected(0,true);
				rig.TakeAsked();
				WindowRig.Call(form,"MakeAppointment_Click");
				Assert.AreEqual(PathOfAppointments(((Recall)grid.ListGridRows[0].Tag).PatNum),TakePaths(rig));
			});
			StringAssert.Contains(listMessages.Single(),"Appointments cannot be scheduled for deceased patients.");
		}
		#endregion An open list

		#region Faults, in the database's way to read
		///<summary>G5: a procedure's own date took its appointment out of the list as soon as a code was chosen.</summary>
		[TestMethod]
		public void WithACode_TheDatesAreOfTheAppointment() {
			using Rig rig=new Rig(isApi:false);
			List<Appointment> listAppointments=Appointments.RefreshUnsched("date",0,0,false,new List<long>(),CODE,CODE,DateTime.Today.AddDays(-30),DateTime.Today);
			Assert.AreEqual(_dictAppts["U1"].AptNum,listAppointments.Single().AptNum);
			listAppointments=Appointments.RefreshPlannedTracker("date",0,0,new List<long>(),CODE,CODE,DateTime.Today.AddDays(-30),DateTime.Today);
			Assert.AreEqual(_dictAppts["P1"].AptNum,listAppointments.Single().AptNum);
			Assert.AreEqual(0,Appointments.RefreshUnsched("date",0,0,false,new List<long>(),CODE,CODE,DateTime.Today.AddDays(-9),DateTime.Today).Count);
		}

		///<summary>Edit Appointment moved the appointment to another place, or out of the list: the row at the old place, another patient's, was selected.</summary>
		[TestMethod]
		public void AfterEditAppointment_TheSameAppointmentIsSelected() {
			using Rig rig=new Rig(isApi:false);
			Appointment appointment=_dictAppts["U2"];
			try {
				List<string> listMessages=WindowRig.Run(() => {
					using FormUnsched form=new FormUnsched();
					Assert.AreNotEqual(IntPtr.Zero,form.Handle);
					WindowRig.Call(form,"FormUnsched_Load");
					WindowRig.Get<OpenPmsDental.UI.ComboBox>(form,"comboOrder").SelectedIndex=0;
					WindowRig.Call(form,"FillGrid");
					GridOD grid=WindowRig.Get<GridOD>(form,"grid");
					Assert.AreEqual("Sampleton, Ben",GetRows(grid)[0].Split('|')[0]);
					WindowRig.CallWith(form,"grid_CellDoubleClick",new ODGridClickEventArgs(0,0,MouseButtons.Left));
					Assert.AreEqual("Sampleton, Ben",GetRows(grid)[1].Split('|')[0]);
					CollectionAssert.AreEqual(new[] { 1 },grid.SelectedIndices);
				},form => {
					if(!(form is FormApptEdit)) {
						return false;
					}
					DataCore.NonQ("UPDATE appointment SET UnschedStatus="+POut.Long(_defNumZulu)+",AptDateTime="+POut.DateT(DateTime.Today.AddDays(-4))+" WHERE AptNum="+POut.Long(appointment.AptNum));
					form.BeginInvoke(new Action(() => form.DialogResult=DialogResult.OK));
					return true;
				});
			}
			finally {
				Crud.AppointmentCrud.Update(appointment);
			}
		}

		///<summary>Lab Cases, 1: the check looked at the first day twice.</summary>
		[TestMethod]
		public void LabCases_ALastDayThatIsNoDate_IsRefused() {
			using Rig rig=new Rig(isApi:false);
			List<string> listMessages=InWindow(() => new FormLabCases(),"FormLabCases_Load",form => {
				SetDays(form);
				WindowRig.Call(form,"FillGrid");
				GridOD grid=WindowRig.Get<GridOD>(form,"gridMain");
				Assert.AreEqual(3,grid.ListGridRows.Count);
				WindowRig.Get<Control>(form,"textDateTo").Text="soon";
				WindowRig.Call(form,"butRefresh_Click");
				Assert.AreEqual(3,grid.ListGridRows.Count);
			});
			StringAssert.Contains(string.Join("\n",listMessages),"Please fix errors first.");
		}

		///<summary>Lab Cases, 2: sorted by staff, the place in the table is not the place in the grid.</summary>
		[TestMethod]
		public void LabCases_AfterEditLabCase_TheSameOneIsSelected() {
			using Rig rig=new Rig(isApi:false);
			WindowRig.Run(() => {
				using FormLabCases form=new FormLabCases();
				Assert.AreNotEqual(IntPtr.Zero,form.Handle);
				WindowRig.Call(form,"FormLabCases_Load");
				SetDays(form);
				WindowRig.Call(form,"FillGrid");
				GridOD grid=WindowRig.Get<GridOD>(form,"gridMain");
				grid.SortForced(3,true);//by patient: Anna, Ben, Cleo
				if(GetRows(grid)[0].Contains("Anna")) {
					grid.SortForced(3,false);
				}
				int row=GetRows(grid).FindIndex(x => x.Contains("Cleo"));
				Assert.AreEqual(0,row);
				WindowRig.CallWith(form,"gridMain_CellDoubleClick",new ODGridClickEventArgs(0,row,MouseButtons.Left));
				StringAssert.Contains(GetRows(grid)[grid.SelectedIndices.Single()],"Cleo");
			},form => {
				if(!(form is FormLabCaseEdit)) {
					return false;
				}
				form.BeginInvoke(new Action(() => form.DialogResult=DialogResult.OK));
				return true;
			});
		}

		#region Edit Lab Case
		private static string PathOfLabCase(LabCase labCase) {
			return "/labcases/"+labCase.LabCaseNum;
		}

		///<summary>The stand-in has the lab case, stored as in the scratch database, and its window's answer.</summary>
		private static void StoreLabCase(Rig rig,LabCase labCase) {
			JsonObject jsonObjectWhole=ApiRowValues.ToJson(ApiRowTables.Get<LabCase>(),labCase);
			jsonObjectWhole["Products"]=new JsonArray();
			rig.Kit!.Api.Documents[PathOfLabCase(labCase)+"/Whole"]=jsonObjectWhole;
			JsonObject jsonObjectCase=(JsonObject)jsonObjectWhole.DeepClone();
			jsonObjectCase["ETag"]=FakeSetupListsApi.ETagOf(jsonObjectWhole);
			JsonObject? ToAppointment(long aptNum) {
				Appointment? appointment=_dictAppts.Values.FirstOrDefault(x => x.AptNum==aptNum);
				return appointment==null ? null : new JsonObject { ["AptNum"]=aptNum,["AptStatus"]=appointment.AptStatus.ToString(),["AptDateTime"]=ToApi(appointment.AptDateTime),["ProcDescript"]=appointment.ProcDescript };
			}
			Patient patient=GetPatient(labCase.PatNum);
			rig.Kit.Api.Documents[PathOfLabCase(labCase)+"/Edit"]=new JsonObject { ["LabCase"]=jsonObjectCase,["Appointment"]=ToAppointment(labCase.AptNum),["PlannedAppointment"]=ToAppointment(labCase.PlannedAptNum),
				["Patient"]=new JsonObject { ["PatNum"]=patient.PatNum,["LName"]=patient.LName,["FName"]=patient.FName,["MiddleI"]=patient.MiddleI,["Preferred"]=patient.Preferred },["LabSlipSheetNum"]=null,
				["Covers"]=new JsonObject { ["PatNums"]=new JsonArray(patient.PatNum) } };
			rig.Kit.Server.Rows=new FakeRowsApi(ApiRowTables.Get<Laboratory>(),ApiRowTables.Get<LabTurnaround>());
			foreach(Laboratory laboratory in Crud.LaboratoryCrud.SelectMany("SELECT * FROM laboratory")) {
				rig.Kit.Server.Rows.AddStored(ApiRowTables.Get<Laboratory>(),ApiRowValues.ToJson(ApiRowTables.Get<Laboratory>(),laboratory));
			}
			rig.Kit.Api.Serve(ApiOperations.SaveLabCase,call => {
				JsonObject jsonObjectStored=(JsonObject)rig.Kit.Api.Documents[PathOfLabCase(labCase)+"/Whole"].DeepClone();
				foreach(KeyValuePair<string,JsonNode?> keyValuePair in call.Body.Where(x => x.Key!="Products")) {
					jsonObjectStored[keyValuePair.Key]=keyValuePair.Value?.DeepClone();
				}
				rig.Kit.Api.Documents[PathOfLabCase(labCase)+"/Whole"]=jsonObjectStored;
				return jsonObjectStored;
			},call => PathOfLabCase(labCase)+"/Whole");
		}

		private static string TakePaths(Rig rig) {
			return string.Join(" ",rig.TakeAsked().Split('\n').Select(x => x.Split('?')[0]));
		}

		private static List<string> InLabCase(LabCase labCase,Action<FormLabCaseEdit> action) {
			return InWindow(() => new FormLabCaseEdit { LabCaseNumToRead=labCase.LabCaseNum,FuncDictationHost=() => null },"FormLabCaseEdit_Load",action);
		}

		///<summary>READS-APPT, 7 a: the same in both ways to read; through the API with one question beside those for the laboratories, and nothing from the database.</summary>
		[TestMethod]
		public void EditLabCase_ShowsTheSame_InBothWaysToRead() {
			foreach(string name in new[] { "K1","K3","K4" }) {
				List<string> listShown=new List<string>();
				foreach(bool isApi in new[] { false,true }) {
					using Rig rig=new Rig(isApi);
					LabCase labCase=Crud.LabCaseCrud.SelectOne(_dictLabCases[name].LabCaseNum);
					if(isApi) {
						StoreLabCase(rig,labCase);
						rig.TakeAsked();
					}
					List<string> listCommands=new List<string>();
					List<string> listMessages=WindowRig.Run(() => listCommands=ClaimWindowRig.Listen(() => {
						using FormLabCaseEdit form=new FormLabCaseEdit { LabCaseNumToRead=labCase.LabCaseNum,FuncDictationHost=() => null };
						Assert.AreNotEqual(IntPtr.Zero,form.Handle);
						WindowRig.Call(form,"FormLabCaseEdit_Load");
						listShown.Add(string.Join("|",new[] { "textPatient","textAppointment","textPlanned","textDateCreated","textDateSent","textDateRecd","textDateChecked","textDateDue","textInstructions","textLabFee",
							"textInvoiceNumber","butSlip" }.Select(x => WindowRig.Get<Control>(form,x).Text))+"|"+WindowRig.Get<OpenPmsDental.UI.ListBox>(form,"listLab").SelectedIndex);
						Assert.IsFalse(form.HasUnsavedChanges());
					}));
					Assert.AreEqual(0,listMessages.Count,string.Join("\n",listMessages));
					if(isApi) {
						Assert.AreEqual("/laboratories "+PathOfLabCase(labCase)+"/Edit /labturnarounds",TakePaths(rig));
						Assert.AreEqual("",string.Join("\n",listCommands.Where(x => System.Text.RegularExpressions.Regex.IsMatch(x,@"FROM (labcase|appointment|patient|sheet|laborator|labturn)",
							System.Text.RegularExpressions.RegexOptions.IgnoreCase))));
					}
				}
				Assert.AreEqual(listShown[0],listShown[1],name);
			}
		}

		///<summary>The version that was shown goes with the save. One that is no longer the stored one is refused when the lab case itself was changed, and sent again when only its products were.</summary>
		[TestMethod]
		public void EditLabCase_IsSavedWithoutAReadBefore_AndNotOverAnothersChange() {
			using Rig rig=new Rig(isApi:true);
			LabCase labCase=Crud.LabCaseCrud.SelectOne(_dictLabCases["K1"].LabCaseNum);
			StoreLabCase(rig,labCase);
			string path=PathOfLabCase(labCase);
			List<string> listMessages=InLabCase(labCase,form => {
				bool Save(string instructions) {
					WindowRig.Get<Control>(form,"textInstructions").Text=instructions;
					rig.TakeAsked();
					return (bool)typeof(FormLabCaseEdit).GetMethod("SaveToDb",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic)!.Invoke(form,null)!;
				}
				Assert.IsTrue(Save("Shade A2"));
				Assert.AreEqual("POST /labcases/Save",TakePaths(rig));
				Assert.IsTrue(Save("Shade A3"),"With the version of the save before.");
				Assert.AreEqual("POST /labcases/Save",TakePaths(rig));
				rig.Kit!.Api.Documents[path+"/Whole"]["Products"]=new JsonArray(ApiRowValues.ToJson(ApiRowTables.Get<LabCaseProduct>(),new LabCaseProduct { LabCaseProductNum=52,LabCaseNum=labCase.LabCaseNum,PatNum=labCase.PatNum,
					Material="Zirconia",Shade="",ToothRange="",Notes="" }));
				Assert.IsTrue(Save("Shade A4"));
				string body=rig.Kit.Server.GetRequests().Last().Body;
				StringAssert.Contains(body,"[{\"LabCaseProductNum\":52}]");
				Assert.AreEqual("POST /labcases/Save "+path+"/Whole POST /labcases/Save",TakePaths(rig));
				rig.Kit.ChangeElsewhere(path+"/Whole","InvoiceNum","77");
				Assert.IsFalse(Save("Shade B1"));
				Assert.AreEqual("77",(string?)rig.Kit.Api.Documents[path+"/Whole"]["InvoiceNum"]);
				Assert.AreEqual("Shade A4",(string?)rig.Kit.Api.Documents[path+"/Whole"]["Instructions"]);
			});
			Assert.AreEqual(1,listMessages.Count,string.Join("\n",listMessages));
		}

		[TestMethod]
		public void EditLabCase_ThatIsGone_OrWithoutAnAnswer_SaysSo() {
			using Rig rig=new Rig(isApi:true);
			LabCase labCase=Crud.LabCaseCrud.SelectOne(_dictLabCases["K1"].LabCaseNum);
			StoreLabCase(rig,labCase);
			rig.Kit!.Api.Documents.Remove(PathOfLabCase(labCase)+"/Edit");
			StringAssert.Contains(InLabCase(labCase,form => Assert.AreEqual(DialogResult.Abort,form.DialogResult)).Single(),"Lab case no longer exists.");
			Func<RecordedRequest,FakeRawAnswer?>? funcRaw=rig.Kit.Server.FuncRaw;
			rig.Kit.Server.FuncRaw=x => new FakeRawAnswer { Status=503,ContentType="application/problem+json",Body=System.Text.Encoding.UTF8.GetBytes("{\"title\":\"Not now.\",\"status\":503}") };
			Assert.AreEqual(1,InLabCase(labCase,form => Assert.AreEqual(DialogResult.Cancel,form.DialogResult)).Count);
			rig.Kit.Server.FuncRaw=funcRaw;
		}

		///<summary>It opened a slip that another computer had deleted meanwhile, as if it were there.</summary>
		[TestMethod]
		public void EditLabCase_ASlipDeletedMeanwhile_IsNotOpened() {
			using Rig rig=new Rig(isApi:false);
			LabCase labCase=Crud.LabCaseCrud.SelectOne(_dictLabCases["K1"].LabCaseNum);
			long sheetNum=Crud.SheetCrud.Insert(new Sheet { SheetType=SheetTypeEnum.LabSlip,PatNum=labCase.PatNum,Description="Lab Slip",InternalNote="",DateTimeSheet=DateTime.Today });
			Crud.SheetFieldCrud.Insert(new SheetField { SheetNum=sheetNum,FieldType=SheetFieldType.Parameter,FieldName="LabCaseNum",FieldValue=labCase.LabCaseNum.ToString() });
			try {
				List<string> listMessages=InLabCase(labCase,form => {
					Assert.AreEqual("Edit Slip",WindowRig.Get<Control>(form,"butSlip").Text);
					B.DataCore.NonQ("UPDATE sheet SET IsDeleted=1 WHERE SheetNum="+sheetNum);
					WindowRig.Call(form,"butSlip_Click");
					Assert.AreEqual("New Slip",WindowRig.Get<Control>(form,"butSlip").Text);
				});
				StringAssert.Contains(listMessages.Single(),"The lab slip was deleted.");
			}
			finally {
				B.DataCore.NonQ("DELETE FROM sheetfield WHERE SheetNum="+sheetNum);
				B.DataCore.NonQ("DELETE FROM sheet WHERE SheetNum="+sheetNum);
			}
		}

		///<summary>With the Glidewell link on, on a computer without a database: its accounts and what was sent are not the API's. It asked the database three times, and the program ended.</summary>
		[TestMethod]
		public void EditLabCase_WithTheGlidewellLink_OpensWithoutADatabase() {
			using Rig rig=new Rig(isApi:true);
			LabCase labCase=Crud.LabCaseCrud.SelectOne(_dictLabCases["K1"].LabCaseNum);
			StoreLabCase(rig,labCase);
			List<OpenPmsDentalBusiness.Program> listPrograms=Programs.GetWhere(x => true);
			try {
				Programs.FillCacheFromTable(Crud.ProgramCrud.ListToTable(listPrograms.Where(x => x.ProgName!=ProgramName.Glidewell.ToString())
					.Append(new OpenPmsDentalBusiness.Program { ProgramNum=999,ProgName=ProgramName.Glidewell.ToString(),ProgDesc="Glidewell",Enabled=true }).ToList(),"Program"));
				StartWithoutDatabase.FuncIsOnOverride=() => true;
				List<string> listCommands=new List<string>();
				List<string> listMessages=WindowRig.Run(() => {
					using FormLabCaseEdit form=new FormLabCaseEdit { LabCaseNumToRead=labCase.LabCaseNum,FuncDictationHost=() => null };
					Assert.AreNotEqual(IntPtr.Zero,form.Handle);
					listCommands=ClaimWindowRig.Listen(() => WindowRig.Call(form,"FormLabCaseEdit_Load"));
					Assert.AreEqual("Sending to Glidewell can't be done here yet.",WindowRig.Get<Control>(form,"labelGwStatus").Text);
					Assert.IsFalse(WindowRig.Get<Control>(form,"butGwSend").Enabled);
					Assert.IsTrue(WindowRig.Get<Control>(form,"butGwProductAdd").Enabled);
				});
				Assert.AreEqual(0,listMessages.Count,string.Join("\n",listMessages));
				Assert.AreEqual("",string.Join("\n",listCommands.Where(x => x.Contains("glidewell",StringComparison.OrdinalIgnoreCase) || x.Contains("labcaseproduct",StringComparison.OrdinalIgnoreCase))));
			}
			finally {
				StartWithoutDatabase.FuncIsOnOverride=null;
				Programs.FillCacheFromTable(Crud.ProgramCrud.ListToTable(listPrograms,"Program"));
			}
		}

		///<summary>A new lab case that was stored for its slip or for Glidewell goes again with Cancel. Whether it was sent to Glidewell, the delete says: it stays then, without a word and without a read of glidewellmsg.</summary>
		[TestMethod]
		public void EditLabCase_CancelOfANewOne_ThatWasSent_LeavesIt() {
			foreach(bool isSent in new[] { false,true }) {
				using Rig rig=new Rig(isApi:true);
				LabCase labCase=Crud.LabCaseCrud.SelectOne(_dictLabCases["K1"].LabCaseNum);
				StoreLabCase(rig,labCase);
				int countDeletes=0;
				rig.Kit!.Api.Serve(ApiOperations.DeleteLabCase,call => {
					countDeletes++;
					return isSent ? throw new FakeSetupListsApi.Refusal(409,"in_use","Sent.") : (JsonNode?)null;
				},call => PathOfLabCase(labCase)+"/Whole");
				List<string> listCommands=new List<string>();
				List<string> listMessages=InLabCase(labCase,form => {
					form.IsNew=true;
					listCommands=ClaimWindowRig.Listen(() => WindowRig.CallWith(form,"FormLabCaseEdit_FormClosing",new FormClosingEventArgs(CloseReason.UserClosing,false)));
					form.IsNew=false;
				});
				Assert.AreEqual("1 0",countDeletes+" "+listMessages.Count,string.Join("\n",listMessages));
				Assert.IsFalse(listCommands.Any(x => x.Contains("glidewellmsg",StringComparison.OrdinalIgnoreCase)));
			}
		}
		#endregion Edit Lab Case

		///<summary>READS-APPT, 7 b: the row has the patient, the status and the time, so nothing is asked.</summary>
		[TestMethod]
		public void LabCases_GoToAppointment_TakesItFromTheRow() {
			foreach(bool isApi in new[] { false,true }) {
				using Rig rig=new Rig(isApi);
				if(isApi) {
					rig.Practice.DictLists[ListsPractice.LABCASES]=x => MakeLabCases(x,"K1","K2");
				}
				InWindow(() => new FormLabCases(),"FormLabCases_Load",form => {
					SetDays(form);
					WindowRig.Call(form,"FillGrid");
					GridOD grid=WindowRig.Get<GridOD>(form,"gridMain");
					WaitUntil(() => GetRows(grid).Exists(x => x.Contains("Ben")),"the list");
					grid.SetSelected(GetRows(grid).FindIndex(x => x.Contains("Ben")),true);
					if(isApi) {
						rig.TakeAsked();
					}
					WindowRig.Call(form,"menuItemGoTo_Click");
					Assert.AreEqual((_dictAppts["C2"].AptNum,_dictPatients["Ben"].PatNum,_dictAppts["C2"].AptDateTime),(form.GoToAptNum,form.GoToPatNum,form.GoToDateTime));
					if(isApi) {
						Assert.AreEqual("",rig.TakeAsked());
					}
				});
			}
		}

		///<summary>An unscheduled appointment that never had a date is in the list when no first day is asked for, also as old databases have it: 0000-00-00. It was missing there, and nobody called the patient.</summary>
		[TestMethod]
		public void UnscheduledAndPlanned_WithoutAFirstDay_HaveThoseThatNeverHadADate() {
			using Rig rig=new Rig(isApi:false);
			List<long> listAptNums=new List<long>();
			try {
				foreach(string date in new[] { "0000-00-00","0001-01-01" }) {
					long aptNum=Crud.AppointmentCrud.Insert(new Appointment { PatNum=_dictPatients["Cleo"].PatNum,AptStatus=ApptStatus.UnschedList,Pattern="/X/",ProvNum=_provNumDentist });
					listAptNums.Add(aptNum);
					B.DataCore.NonQ("UPDATE appointment SET AptDateTime='"+date+"' WHERE AptNum="+aptNum);
				}
				int Count(DateTime dateStart,DateTime dateEnd) => Appointments.RefreshUnsched("date",0,0,false,new List<long>(),"","",dateStart,dateEnd).Count(x => listAptNums.Contains(x.AptNum));
				foreach(DateTime dateEnd in new[] { DateTime.MinValue,DateTime.Today }) {
					B.DataCore.NonQ("UPDATE appointment SET AptStatus="+(int)ApptStatus.Planned+" WHERE AptNum IN("+string.Join(",",listAptNums)+")");
					Assert.AreEqual(2,Appointments.RefreshPlannedTracker("date",0,0,new List<long>(),"","",DateTime.MinValue,dateEnd).Count(x => listAptNums.Contains(x.AptNum)),"planned");
					B.DataCore.NonQ("UPDATE appointment SET AptStatus="+(int)ApptStatus.UnschedList+" WHERE AptNum IN("+string.Join(",",listAptNums)+")");
				}
				Assert.AreEqual(2,Count(DateTime.MinValue,DateTime.MinValue));
				Assert.AreEqual(2,Count(DateTime.MinValue,DateTime.Today));
				Assert.AreEqual(0,Count(DateTime.Today.AddYears(-1),DateTime.MinValue));
				Assert.AreEqual(0,Count(DateTime.Today.AddYears(-1),DateTime.Today));
			}
			finally {
				B.DataCore.NonQ("DELETE FROM appointment WHERE AptNum IN("+string.Join(",",listAptNums.Append(0))+")");
			}
		}

		///<summary>A practice that charts broken appointments and has only one of the codes D9986 and D9987, or none: the appointment is broken as the user said, and nothing is charted that they were not shown. The request
		///said Cancelled for one that was missed, and left it to the API to chart that, with its fee.</summary>
		[TestMethod]
		public void ABreak_WithoutTheCodeOfItsProcedure_ChartsNothing() {
			string brokenBefore=PrefC.GetString(PrefName.BrokenApptProcedure);
			try {
				foreach((BrokenApptProcedure brokenApptProcedure,string codes,string breakType) in new[] { (BrokenApptProcedure.Both,"D9987","Missed"),(BrokenApptProcedure.Both,"D9986","Cancelled"),
					(BrokenApptProcedure.Both,"","Missed"),(BrokenApptProcedure.Missed,"","Missed"),(BrokenApptProcedure.Missed,"D9987","Missed"),(BrokenApptProcedure.Cancelled,"D9986","Cancelled") })
				{
					using Rig rig=new Rig(isApi:true);
					B.DataCore.NonQ("UPDATE preference SET ValueString='"+(int)brokenApptProcedure+"' WHERE PrefName='BrokenApptProcedure'");
					Prefs.RefreshCache();
					ProcedureCodes.FillCacheFromTable(Crud.ProcedureCodeCrud.ListToTable(codes=="" ? new List<ProcedureCode>() : new List<ProcedureCode> { new ProcedureCode { CodeNum=1,ProcCode=codes,Descript="Example" } }));
					string what=brokenApptProcedure+", has "+codes;
					foreach(bool? isMissed in new bool?[] { null,breakType=="Missed" }) {//null: the schedule's Break and its menu, which give the code alone
						ProcedureCode procedureCode=ProcedureCodes.GetProcCode(breakType=="Missed" ? "D9986" : "D9987");
						Assert.IsTrue(AppointmentL.TryGatherBreak(new Appointment(),new Patient(),procedureCode,out AppointmentBreak? appointmentBreak,isMissed),what);
						Assert.AreEqual(breakType,appointmentBreak!.Broken.BreakType,what);
						Assert.AreEqual(false,appointmentBreak.Broken.IsProcedureCharted,what);
					}
				}
			}
			finally {
				B.DataCore.NonQ("UPDATE preference SET ValueString='"+POut.String(brokenBefore)+"' WHERE PrefName='BrokenApptProcedure'");
				Prefs.RefreshCache();
				ProcedureCodes.RefreshCache();
			}
		}

		///<summary>READS-APPT, 7 f: a missed appointment, where prepayments are not given back: its procedure opens with what was prepaid. Through the API with one question; without an answer nothing is broken.</summary>
		[TestMethod]
		public void AMissedAppointment_OpensWithWhatWasPrepaid_InBothWaysToRead() {
			Appointment appointment=_dictAppts["C2"];
			long codeNum=ProcedureCodes.GetProcCode(CODE).CodeNum;
			ProcedureCode procedureCode=new ProcedureCode { CodeNum=codeNum,ProcCode="D9986",Descript="missed appointment" };
			long procNum=0;
			long splitNum=0;
			List<double> listFees=new List<double>();
			try {
				foreach(bool isApi in new[] { false,true }) {
					using Rig rig=new Rig(isApi);
					if(procNum==0) {
						Prefs.UpdateBoolNoCache(PrefName.TpPrePayIsNonRefundable,true);
						B.DataCore.NonQ("UPDATE preference SET ValueString='1' WHERE PrefName='PrePayAllowedForTpProcs'");
						Prefs.RefreshCache();
						procNum=Crud.ProcedureCrud.Insert(new Procedure { PatNum=appointment.PatNum,ProcStatus=ProcStat.TP,CodeNum=codeNum,ProcDate=DateTime.Today,ProvNum=_provNumDentist,AptNum=appointment.AptNum,ProcFee=90 });
						splitNum=Crud.PaySplitCrud.Insert(new PaySplit { PatNum=appointment.PatNum,ProcNum=procNum,SplitAmt=40.5,ProvNum=_provNumDentist,DatePay=DateTime.Today });
					}
					if(isApi) {
						rig.Kit!.Api.Documents["/appointments/"+appointment.AptNum+"/Edit"]=new JsonObject { ["PrepaidAmount"]=40.5 };
						rig.TakeAsked();
					}
					AppointmentL.FuncShowBrokenOverride=x => {
						listFees.Add(x.ProcFee);
						return true;
					};
					List<string> listMessages=WindowRig.Run(() => {
						Assert.IsTrue(AppointmentL.TryGatherBreak(appointment,Patients.GetPat(appointment.PatNum),procedureCode,out AppointmentBreak? appointmentBreak));
						Assert.IsTrue(appointmentBreak!.IsNonRefundable);
					});
					Assert.AreEqual(0,listMessages.Count,string.Join("\n",listMessages));
					if(isApi) {
						Assert.AreEqual("/appointments/"+appointment.AptNum+"/Edit?Parts=Prepaid",rig.TakeAsked());
						rig.Kit!.Api.Documents.Clear();
						Assert.AreEqual(1,WindowRig.Run(() => Assert.IsFalse(AppointmentL.TryGatherBreak(appointment,Patients.GetPat(appointment.PatNum),procedureCode,out AppointmentBreak? _))).Count);
					}
				}
				CollectionAssert.AreEqual(new[] { 40.5,40.5 },listFees);
			}
			finally {
				AppointmentL.FuncShowBrokenOverride=null;
				B.DataCore.NonQ("DELETE FROM paysplit WHERE SplitNum="+splitNum);
				B.DataCore.NonQ("DELETE FROM procedurelog WHERE ProcNum="+procNum);
				B.DataCore.NonQ("UPDATE preference SET ValueString='0' WHERE PrefName IN('PrePayAllowedForTpProcs','TpPrePayIsNonRefundable')");
				Prefs.RefreshCache();
			}
		}

		#region Other Appointments
		private static JsonObject ToNames(Patient patient) {
			return new JsonObject { ["PatNum"]=patient.PatNum,["LName"]=patient.LName,["FName"]=patient.FName,["MiddleI"]=patient.MiddleI,["Preferred"]=patient.Preferred };
		}

		private static JsonNode? ToKey(long num) {
			return num==0 ? null : JsonValue.Create(num);
		}

		private static JsonNode? ToDay(DateTime date) {
			return date.Year<1880 ? null : JsonValue.Create(date.ToString("yyyy-MM-dd"));
		}

		private static JsonObject ToShown(Appointment appointment) {
			JsonObject jsonObject=new JsonObject { ["AptNum"]=appointment.AptNum,["ETag"]="\"e"+appointment.AptNum+"\"",["AptStatus"]=appointment.AptStatus.ToString(),["AptDateTime"]=ToApi(appointment.AptDateTime),
				["Pattern"]=appointment.Pattern,["ProvNum"]=ToKey(appointment.ProvNum),["ProvHyg"]=ToKey(appointment.ProvHyg),["IsHygiene"]=appointment.IsHygiene,["ClinicNum"]=null,["Op"]=null,
				["NextAptNum"]=ToKey(appointment.NextAptNum),["ItemOrderPlanned"]=appointment.ItemOrderPlanned,["ProcDescript"]=appointment.ProcDescript,["Note"]=appointment.Note,
				["UnschedStatus"]=ToKey(appointment.UnschedStatus) };
			if(appointment.AptStatus==ApptStatus.Planned) {
				jsonObject["Procedures"]=new JsonArray(Procedures.GetProcsMultApts(new List<long> { appointment.AptNum }).Where(x => x.PlannedAptNum==appointment.AptNum)
					.Select(x => (JsonNode?)new JsonObject { ["ProcNum"]=x.ProcNum,["ProcStatus"]=x.ProcStatus.ToString() }).ToArray());
			}
			return jsonObject;
		}

		///<summary>getPatientAppointments, from the scratch database as it is now.</summary>
		private static JsonObject MakePatientAppointments(long patNum) {
			Family family=Patients.GetFamily(patNum);
			Patient patient=family.GetPatient(patNum);
			JsonObject jsonObjectPatient=ToNames(patient);
			foreach((string name,JsonNode? value) in new (string,JsonNode?)[] { ("PatStatus",patient.PatStatus.ToString()),("ApptModNote",patient.ApptModNote),("PlannedIsDone",patient.PlannedIsDone),
				("AskToArriveEarly",patient.AskToArriveEarly),("PriProv",patient.PriProv),("SecProv",null),("ClinicNum",null),("DateFirstVisit",null),("HasCompletedProcedures",false),("IsScheduleRestricted",false),
				("MergedInto",new JsonArray()) })
			{
				jsonObjectPatient[name]=value;
			}
			List<Recall> listRecalls=Recalls.GetList(family.ListPats.ToList()).FindAll(x => x.RecallTypeNum==RecallTypes.ProphyType || x.RecallTypeNum==RecallTypes.PerioType);
			return new JsonObject { ["Patient"]=jsonObjectPatient,["FamFinUrgNote"]=family.ListPats[0].FamFinUrgNote,["Covers"]=new JsonObject { ["PatNums"]=new JsonArray(patNum) },
				["Items"]=new JsonArray(Appointments.GetForPat(patNum).Select(x => (JsonNode?)ToShown(x)).ToArray()),
				["Undated"]=new JsonArray(Appointments.GetUnschedApptsForPat(patNum).Where(x => x.AptDateTime.Year<1880).Select(x => (JsonNode?)ToShown(x)).ToArray()),
				["Family"]=new JsonArray(family.ListPats.Select(x => {
					JsonObject jsonObject=ToNames(x);
					jsonObject["Position"]=x.Position.ToString();
					jsonObject["Gender"]=x.Gender.ToString();
					jsonObject["AgeYears"]=x.Age;
					Recall? recall=listRecalls.LastOrDefault(y => y.PatNum==x.PatNum);
					jsonObject["Recall"]=recall==null ? null : new JsonObject { ["RecallNum"]=recall.RecallNum,["DateDue"]=ToDay(recall.DateDue),["DateScheduled"]=ToDay(recall.DateScheduled),
						["IsDisabled"]=recall.IsDisabled };
					return (JsonNode?)jsonObject;
				}).ToArray()) };
		}

		private static string PathOfAppointments(long patNum) {
			return "/patients/"+patNum+"/AppointmentsShown";
		}

		///<summary>The same in both ways to read, through the API with one question for all of it. A row that was chosen stays chosen when the list is drawn again.</summary>
		[TestMethod]
		public void OtherAppointments_ShowTheSame_InBothWaysToRead() {
			foreach(string fName in new[] { "Anna","Ben","Cleo" }) {
				long patNum=_dictPatients[fName].PatNum;
				List<string> listShown=new List<string>();
				foreach(bool isApi in new[] { false,true }) {
					using Rig rig=new Rig(isApi);
					if(isApi) {
						rig.Kit!.Api.Documents[PathOfAppointments(patNum)]=MakePatientAppointments(patNum);
						rig.TakeAsked();
					}
					List<string> listCommands=new List<string>();
					List<string> listMessages=WindowRig.Run(() => listCommands=ClaimWindowRig.Listen(() => {
						using FormApptsOther form=new FormApptsOther(patNum,null);
						Assert.AreNotEqual(IntPtr.Zero,form.Handle);
						WindowRig.Call(form,"FormApptsOther_Load");
						GridOD grid=WindowRig.Get<GridOD>(form,"gridMain");
						string shown=form.Text+"\n"+string.Join("\n",GetRows(grid))+"\n"+string.Join("\n",WindowRig.Get<ListView>(form,"listViewFamily").Items.Cast<ListViewItem>().Select(x => x.ForeColor+" "+x.BackColor+" "
							+string.Join("|",x.SubItems.Cast<ListViewItem.ListViewSubItem>().Select(y => y.Text))))+"\n"+WindowRig.Get<Control>(form,"textApptModNote").Text+"\n"+WindowRig.Get<Control>(form,"textFinUrg").Text;
						Assert.IsTrue(grid.ListGridRows.Count>0,fName);
						grid.SetSelected(grid.ListGridRows.Count-1,true);
						form.RefreshView();
						Assert.AreEqual(grid.ListGridRows.Count-1,grid.GetSelectedIndex(),"chosen");
						form.IsShowCompletePlanned=true;
						form.RefreshView();
						listShown.Add(shown+"\n"+string.Join("\n",GetRows(grid)));
					}));
					Assert.AreEqual(0,listMessages.Count,string.Join("\n",listMessages));
					if(isApi) {
						Assert.AreEqual(PathOfAppointments(patNum),TakePaths(rig));
						Assert.AreEqual("",string.Join("\n",listCommands.Where(x => System.Text.RegularExpressions.Regex.IsMatch(x,@"FROM (appointment|patient|patientlink|patrestriction|recall|procedurelog)\b",
							System.Text.RegularExpressions.RegexOptions.IgnoreCase))));
					}
				}
				Assert.AreEqual(listShown[0],listShown[1],fName);
			}
		}

		///<summary>What Make Appt asks before it opens the list first: also of an appointment that never had a date, which the list does not show.</summary>
		[TestMethod]
		public void PatientAppointments_HasOutstanding_AsTheDatabaseSays() {
			using Rig rig=new Rig(isApi:false);
			long aptNum=0;
			try {
				foreach(bool isWithUndated in new[] { false,true }) {
					if(isWithUndated) {
						aptNum=Crud.AppointmentCrud.Insert(new Appointment { PatNum=_dictPatients["Cleo"].PatNum,AptStatus=ApptStatus.UnschedList,Pattern="/X/",ProvNum=_provNumDentist });
					}
					foreach(Patient patient in _dictPatients.Values) {
						AppointmentsOfPatient patientAppointments=AppointmentsOfPatient.FromAnswer(MakePatientAppointments(patient.PatNum));
						foreach(bool isWithoutPlanned in new[] { false,true }) {
							Assert.AreEqual(Appointments.HasOutstandingAppts(patient.PatNum,isWithoutPlanned),patientAppointments.HasOutstanding(DateTime.Today,isWithoutPlanned),
								patient.FName+" "+isWithoutPlanned+" "+isWithUndated);
						}
						CollectionAssert.AreEqual(Appointments.GetUnschedApptsForPat(patient.PatNum).Select(x => x.AptNum).ToArray(),patientAppointments.ListUnscheduled.Select(x => x.AptNum).ToArray(),patient.FName);
					}
				}
			}
			finally {
				B.DataCore.NonQ("DELETE FROM appointment WHERE AptNum="+aptNum);
			}
		}

		///<summary>It showed the number of the status.</summary>
		[TestMethod]
		public void UnscheduledAppointmentsOfAPatient_NameTheirStatus() {
			using Rig rig=new Rig(isApi:false);
			InWindow(() => new FormUnschedListPatient(_dictPatients["Anna"]),"FormPatientUnschedList_Load",form => {
				string row=GetRows(WindowRig.Get<GridOD>(form,"gridMain")).Single();
				StringAssert.Contains(row,"Zulu");
				Assert.IsFalse(row.Contains(_defNumZulu.ToString()),row);
			});
		}

		[TestMethod]
		public void OtherAppointments_ARestrictedPatient_IsTold_WithoutAnotherQuestion() {
			using Rig rig=new Rig(isApi:true);
			long patNum=_dictPatients["Anna"].PatNum;
			JsonObject jsonObject=MakePatientAppointments(patNum);
			jsonObject["Patient"]!["IsScheduleRestricted"]=true;
			rig.Kit!.Api.Documents[PathOfAppointments(patNum)]=jsonObject;
			List<string> listMessages=InWindow(() => new FormApptsOther(patNum,null),"FormApptsOther_Load",form => {
				rig.TakeAsked();
				WindowRig.Call(form,"butNew_Click");
				WindowRig.Call(form,"butRecall_Click");
				WindowRig.Call(form,"butNote_Click");
				Assert.AreEqual("",rig.TakeAsked());
			});
			Assert.AreEqual(3,listMessages.Count,string.Join("\n",listMessages));
			listMessages.ForEach(x => StringAssert.Contains(x,"Not allowed due to patient restriction"));
		}

		///<summary>One save for the family, which says who gets none and why; the schedule goes to the day when the last one is due.</summary>
		[TestMethod]
		public void OtherAppointments_RecallsOfTheFamily_InOneSave() {
			using Rig rig=new Rig(isApi:true);
			long patNum=_dictPatients["Anna"].PatNum;
			rig.Kit!.Api.Documents[PathOfAppointments(patNum)]=MakePatientAppointments(patNum);
			DateTime dateDue=DateTime.Today.AddDays(20);
			rig.Kit.Api.Serve(ApiOperations.CreateFamilyRecallAppointments,call => new JsonObject {
				["Items"]=new JsonArray(new JsonObject { ["Appointment"]=new JsonObject { ["AptNum"]=701 },["RecallNum"]=5,["DateDue"]=ToDay(dateDue) }),
				["Skipped"]=new JsonArray(new JsonObject { ["PatNum"]=_dictPatients["Ben"].PatNum,["Reason"]="no_recall_due" }) });
			rig.TakeAsked();
			List<string> listMessages=WindowRig.Run(() => {
				using FormApptsOther form=new FormApptsOther(patNum,null);//not shown
				form.MakeRecallFamily();
				Assert.AreEqual(DialogResult.OK,form.DialogResult);
				CollectionAssert.AreEqual(new[] { 701L },form.ListAptNumsSelected);
				Assert.AreEqual(dateDue.ToShortDateString(),form.StringDateJumpTo);
				Assert.AreEqual(OtherResult.PinboardAndSearch,form.GetOtherResult());
			});
			StringAssert.Contains(listMessages.Single(),"Family members skipped because recall disabled: 1.");
			Assert.AreEqual(PathOfAppointments(patNum)+" POST /appointments/RecallFamily",TakePaths(rig));
		}

		///<summary>The patient's note of this window, refused: another member of the family is not shown while it is in the box, and at the window's closing it is shown to be copied. When the
		///answer of a save was lost, the note may be stored, also when the save after it is refused.</summary>
		[TestMethod]
		[Timeout(240000)]
		[DataRow("refused")]
		[DataRow("lost")]
		[DataRow("lost, then refused")]
		public void OtherAppointments_ANoteThatIsRefused_IsNotLost(string answers) {
			bool isAnswerLost=answers!="refused";
			using Rig rig=new Rig(isApi:true);
			long patNum=_dictPatients["Anna"].PatNum;
			long patNumBen=_dictPatients["Ben"].PatNum;
			rig.Kit!.Api.Documents[PathOfAppointments(patNum)]=MakePatientAppointments(patNum);
			rig.Kit.Api.Documents[PathOfAppointments(patNumBen)]=MakePatientAppointments(patNumBen);
			Func<ApiArea,bool>? funcRouted=ApiRouting.FuncIsRoutedOverride;
			ApiRouting.FuncIsRoutedOverride=x => x==ApiArea.Patients || funcRouted!(x);
			if(isAnswerLost) {
				rig.Kit.Api.Documents["/patients/"+patNum]=ApiRowValues.ToJson(ApiRowTables.Get<Patient>(),_dictPatients["Anna"]);
				rig.Kit.Server.FuncRaw=x => x.Method=="GET" ? null : new FakeRawAnswer { IsAnswerLost=true };
			}
			else {
				rig.Kit.Api.Delete("/patients/"+patNum);//every save of the patient's row is refused
			}
			List<string> listRefusals=new List<string>();
			List<string> listShown=new List<string>();
			SetupListsL.ActionShowOverride=listRefusals.Add;
			PatientNoteL.ActionShowOverride=listShown.Add;
			try {
				InWindow(() => new FormApptsOther(patNum,null),"FormApptsOther_Load",form => {
					TextBox textApptModNote=WindowRig.Get<TextBox>(form,"textApptModNote");
					ListView listViewFamily=WindowRig.Get<ListView>(form,"listViewFamily");
					Assert.AreNotEqual(IntPtr.Zero,listViewFamily.Handle);
					textApptModNote.Text="Likes mornings";
					listViewFamily.Items.Cast<ListViewItem>().Single(x => ((Patient)x.Tag!).PatNum==patNumBen).Selected=true;
					WindowRig.Call(form,"listFamily_Click");
					Assert.AreEqual(patNum,WindowRig.Get<Patient>(form,"_patient").PatNum);
					Assert.AreEqual("Likes mornings",textApptModNote.Text);
					Assert.AreEqual(1,listRefusals.Count);
					Assert.AreEqual(0,listShown.Count);
					if(answers=="lost, then refused") {
						rig.Kit.Server.FuncRaw=x => x.Method=="GET" ? null : new FakeRawAnswer { Status=403,ContentType="application/problem+json",
							Body=System.Text.Encoding.UTF8.GetBytes("{\"type\":\"about:blank\",\"title\":\"Not allowed.\",\"status\":403,\"code\":\"permission_denied\"}") };
					}
					WindowRig.CallWith(form,"FormApptsOther_Closing",new System.ComponentModel.CancelEventArgs());
					Assert.AreEqual(2,listRefusals.Count);
					StringAssert.Contains(listShown.Single(),"Likes mornings");
					StringAssert.Contains(listShown[0],isAnswerLost ? "This note may have been saved, or not." : "This note was not saved:");
					//Without a note of its own nothing keeps the window from the other member
					textApptModNote.Text=WindowRig.Get<Patient>(form,"_patient").ApptModNote;
					WindowRig.Call(form,"listFamily_Click");
					Assert.AreEqual(patNumBen,WindowRig.Get<Patient>(form,"_patient").PatNum);
				});
				Assert.AreEqual(2,listRefusals.Count,string.Join("\n",listRefusals));
				Assert.AreEqual(1,listShown.Count);
			}
			finally {
				SetupListsL.ActionShowOverride=null;
				PatientNoteL.ActionShowOverride=null;
				ApiRouting.FuncIsRoutedOverride=funcRouted;
			}
		}

		///<summary>Make Recall for a patient who was merged into another goes on with the other, and the box has the other's note: it kept the first one's, which the closing then saved as the other's.</summary>
		[TestMethod]
		public void OtherAppointments_AfterAMerge_TheNoteIsThatOfTheOtherPatient() {
			using Rig rig=new Rig(isApi:true);
			long patNum=_dictPatients["Anna"].PatNum;
			Patient patientCleo=_dictPatients["Cleo"];
			JsonObject jsonObject=MakePatientAppointments(patNum);
			jsonObject["Patient"]!["ApptModNote"]="Likes mornings";
			JsonObject jsonObjectInto=ToNames(patientCleo);
			jsonObjectInto["PatStatus"]=patientCleo.PatStatus.ToString();
			jsonObject["Patient"]!["MergedInto"]=new JsonArray(jsonObjectInto);
			rig.Kit!.Api.Documents[PathOfAppointments(patNum)]=jsonObject;
			JsonObject jsonObjectCleo=MakePatientAppointments(patientCleo.PatNum);
			jsonObjectCleo["Patient"]!["ApptModNote"]="Wheelchair";
			rig.Kit.Api.Documents[PathOfAppointments(patientCleo.PatNum)]=jsonObjectCleo;
			Func<ApiArea,bool>? funcRouted=ApiRouting.FuncIsRoutedOverride;
			ApiRouting.FuncIsRoutedOverride=x => x==ApiArea.Patients || funcRouted!(x);
			try {
				WindowRig.Run(() => {
					using FormApptsOther form=new FormApptsOther(patNum,null);
					Assert.AreNotEqual(IntPtr.Zero,form.Handle);
					WindowRig.Call(form,"FormApptsOther_Load");
					TextBox textApptModNote=WindowRig.Get<TextBox>(form,"textApptModNote");
					Assert.AreEqual("Likes mornings",textApptModNote.Text);
					WindowRig.Call(form,"butRecall_Click");//the stand-in makes no recall appointment, and the window says so
					Assert.AreEqual(patientCleo.PatNum,WindowRig.Get<Patient>(form,"_patient").PatNum);
					Assert.AreEqual("Wheelchair",textApptModNote.Text);
					rig.TakeAsked();
					WindowRig.CallWith(form,"FormApptsOther_Closing",new System.ComponentModel.CancelEventArgs());
					Assert.AreEqual("",rig.TakeAsked(),"Nothing is saved.");
				},form => {
					IButtonControl? buttonYes=form.Controls.OfType<IButtonControl>().FirstOrDefault(x => ((Control)x).Text.Replace("&","")=="Yes");
					if(buttonYes==null) {
						return false;
					}
					buttonYes.PerformClick();
					return true;
				});
			}
			finally {
				ApiRouting.FuncIsRoutedOverride=funcRouted;
			}
		}

		[TestMethod]
		public void OtherAppointments_WithoutAnAnswer_SaysSo_AndCloses() {
			using Rig rig=new Rig(isApi:true);//the stand-in has nothing for the patient
			List<string> listMessages=InWindow(() => new FormApptsOther(_dictPatients["Anna"].PatNum,null),"FormApptsOther_Load",form => Assert.AreEqual(DialogResult.Cancel,form.DialogResult));
			StringAssert.Contains(listMessages.Single(),"Selected patient has been deleted by another workstation.");
		}
		#endregion Other Appointments

		///<summary>READS-APPT, 7 e: Advanced Appointment Search asks the API and no database, shows what comes, and without an answer keeps what was found and says why.</summary>
		[TestMethod]
		public void AdvancedSearch_AsksTheApi_AndSaysWhenThereIsNoAnswer() {
			using Rig rig=new Rig(isApi:true);
			List<JsonObject> listBodies=new List<JsonObject>();
			rig.Kit!.Api.Serve(ApiOperations.SearchAppointmentOpenings,call => {
				listBodies.Add((JsonObject)call.Body.DeepClone());
				if(listBodies.Count==2) {
					throw new FakeSetupListsApi.Refusal(404,"not_found","No such item.");//somebody deleted it meanwhile
				}
				return new JsonObject { ["Items"]=new JsonArray(new JsonObject { ["DateTimeAvail"]=new DateTimeOffset(_date.AddHours(9)),["ProvNum"]=_provNumDentist,["OperatoryNum"]=1,["BlockoutType"]=null }),
					["DateSearchedTo"]=_date.ToString("yyyy-MM-dd"),["HasMore"]=true };
			});
			List<string> listMessages=WindowRig.Run(() => {
				using FormApptSearchAdvanced form=new FormApptSearchAdvanced(_dictAppts["U1"].AptNum);
				WindowRig.CallThis(form,"SetSearchArgs",_dictAppts["U1"].AptNum,new List<long> { _provNumDentist },"","8:30",_date.AddDays(-3));
				Assert.AreNotEqual(IntPtr.Zero,form.Handle);
				WindowRig.Call(form,"FormApptSearchAdvanced_Load");
				WindowRig.Get<RadioButton>(form,"radioAfterAM").Checked=true;//PM is the window's own choice
				WindowRig.Call(form,"DoSearch");
				Assert.AreEqual(_date.ToShortDateString(),WindowRig.Get<GridOD>(form,"gridMain").ListGridRows.Single().Cells[1].Text);
			});
			Assert.AreEqual(1,listMessages.Count,string.Join("\n",listMessages));
			Assert.AreEqual(_dictAppts["U1"].AptNum,(long)listBodies[0]["AptNum"]!);
			Assert.AreEqual(_date.AddDays(-3).ToString("yyyy-MM-dd")+" 15 ["+_provNumDentist+"] 08:30",listBodies[0]["DateFrom"]+" "+listBodies[0]["MaxResults"]+" "+listBodies[0]["ProvNums"]!.ToJsonString()+" "+listBodies[0]["StartsAfter"]);
			Assert.AreEqual(_date.AddDays(1).ToString("yyyy-MM-dd")+" 14",listBodies[1]["DateFrom"]+" "+listBodies[1]["MaxResults"]);
		}

		///<summary>READS-APPT, 7: it stopped with an error. The window stays open, and the list is read again.</summary>
		[TestMethod]
		public void LabCases_GoToAnAppointmentThatIsGone_SaysSo() {
			using Rig rig=new Rig(isApi:false);
			long aptNum=0;
			try {
				List<string> listMessages=InWindow(() => new FormLabCases(),"FormLabCases_Load",form => {
					SetDays(form);
					WindowRig.Call(form,"FillGrid");
					GridOD grid=WindowRig.Get<GridOD>(form,"gridMain");
					int row=grid.ListGridRows.ToList().FindIndex(x => ((System.Data.DataRow)x.Tag)["AptNum"].ToString()!="0");
					aptNum=long.Parse(((System.Data.DataRow)grid.ListGridRows[row].Tag)["AptNum"].ToString()!);
					B.DataCore.NonQ("UPDATE appointment SET AptNum=AptNum+900000 WHERE AptNum="+aptNum);
					grid.SetSelected(row,true);
					WindowRig.Call(form,"menuItemGoTo_Click");
					Assert.AreEqual(0L,form.GoToAptNum);
					Assert.IsFalse(grid.ListGridRows.Any(x => ((System.Data.DataRow)x.Tag)["AptNum"].ToString()==aptNum.ToString()));
				});
				StringAssert.Contains(string.Join("\n",listMessages),"Appointment no longer exists.");
			}
			finally {
				B.DataCore.NonQ("UPDATE appointment SET AptNum=AptNum-900000 WHERE AptNum="+(aptNum+900000));
			}
		}

		///<summary>G7: the program's word for a patient who is gone, and no blank.</summary>
		[TestMethod]
		public void UnscheduledList_APatientWhoIsGone_IsUnknown() {
			using Rig rig=new Rig(isApi:true);
			rig.Practice.DictLists[ListsPractice.WORKLIST]=x => {
				JsonObject jsonObject=MakeWorklist(x,1000,"U2");
				jsonObject["Patients"]=new JsonArray();
				return jsonObject;
			};
			InWindow(() => new FormUnsched(),"FormUnsched_Load",form => {
				WindowRig.Call(form,"FillGrid");
				GridOD grid=WindowRig.Get<GridOD>(form,"grid");
				WaitUntil(() => grid.ListGridRows.Count==1,"the list");
				Assert.AreEqual("UNKNOWN",GetRows(grid)[0].Split('|')[0]);
			});
		}
		#endregion Faults, in the database's way to read
	}
}
