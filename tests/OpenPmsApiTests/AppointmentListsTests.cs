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
