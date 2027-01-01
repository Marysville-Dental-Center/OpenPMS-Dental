// READS-RECALLS, sections 1 to 3 (docs/port-notes/READS-RECALLS.md): the three tabs of the Recall List, each read once from a scratch database and once from the stand-in of the API: the same cells; what each asks;
// the addresses for the letters; one list after a status for several; and LB2, who stays chosen in the Reactivations. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Data;
using System.IO;
using System.Linq;
using System.Text.Json.Nodes;
using System.Windows.Forms;
using BPROCTests;
using CodeBase;
using GroupNoteTests;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.AppointmentsArea;
using OpenPmsDentalBusiness.Api.RecallsArea;
using static OpenPmsApi.Tests.ListWindowRig;
using B=OpenPmsDentalBusiness;
using Crud=OpenPmsDentalBusiness.Crud;
using Recall=OpenPmsDentalBusiness.Recall;
using RecallType=OpenPmsDentalBusiness.RecallType;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class RecallListWindowTests {
		private const string UNDO="/api/v1/commlogs/RecallUndoCount";
		private const string COMMLOGS="/api/v1/commlogs";
		private static readonly string _dbName=ScratchDb.NewName();
		private static readonly DateTime _dateSeen=DateTime.Today.AddYears(-2);
		private static string? _skipReason;
		private static string _folderTemp="";
		private static long _provNum;
		private static long _defNumStatus;
		private static RecallType _recallType=null!;
		private static readonly Dictionary<string,Patient> _dictPatients=new Dictionary<string,Patient>();
		private static readonly Dictionary<string,Recall> _dictRecalls=new Dictionary<string,Recall>();
		private static Reactivation _reactivation=null!;
		private static Commlog _commlogRecall=null!;
		private static Commlog _commlogReact=null!;

		private sealed class Rig:ListWindowRig {
			public Rig(bool isApi):base(_dbName,ApiArea.Recalls,isApi) {
			}
		}

		#region The practice
		private static void AddPatient(string fName,string guarantor,Action<Patient> action) {
			Patient patient=new Patient { LName="Sampleton",FName=fName,PatStatus=PatientStatus.Patient,PriProv=_provNum,Birthdate=new DateTime(1980,3,4),HmPhone="555-0101",WkPhone="555-0102",WirelessPhone="555-0103",
				Email=fName.ToLowerInvariant()+"@example.com",Address="1 "+fName+" St",City="Sampleville",State="CA",Zip="90001",BillingType=Defs.GetDefsForCategory(DefCat.BillingTypes,true)[0].DefNum };
			action(patient);
			patient.PatNum=Crud.PatientCrud.Insert(patient);
			patient.Guarantor=guarantor=="" ? patient.PatNum : _dictPatients[guarantor].PatNum;
			Crud.PatientCrud.Update(patient);
			_dictPatients[fName]=Patients.GetPat(patient.PatNum);
		}

		private static void AddRecall(string fName,int days,long recallStatus=0) {
			Recall recall=new Recall { PatNum=_dictPatients[fName].PatNum,RecallTypeNum=_recallType.RecallTypeNum,DateDue=DateTime.Today.AddDays(days),DateDueCalc=DateTime.Today.AddDays(days),
				RecallInterval=new B.Interval(0,0,6,0),RecallStatus=recallStatus,Note="Note "+fName,TimePatternOverride="" };
			recall.RecallNum=Crud.RecallCrud.Insert(recall);
			_dictRecalls[fName]=recall;
		}

		private static Commlog AddCommlog(string fName,CommItemTypeAuto commItemTypeAuto,DateTime dateTime) {
			Commlog commlog=new Commlog { PatNum=_dictPatients[fName].PatNum,CommDateTime=dateTime,CommType=Commlogs.GetTypeAuto(commItemTypeAuto),Mode_=CommItemMode.Phone,SentOrReceived=CommSentOrReceived.Sent,Note="Called" };
			commlog.CommlogNum=Crud.CommlogCrud.Insert(commlog);
			return commlog;
		}

		private static void AddProc(string fName,DateTime date) {
			Crud.ProcedureCrud.Insert(new Procedure { PatNum=_dictPatients[fName].PatNum,ProcStatus=ProcStat.C,CodeNum=ProcedureCodes.GetProcCode("Z0120").CodeNum,ProcDate=date,ProvNum=_provNum });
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
			_folderTemp=Directory.CreateTempSubdirectory("OpmsRecalls").FullName;
			LocalWindowSizes.PathOverride=Path.Combine(_folderTemp,"WindowSizes.txt");//not this computer's own
			ScratchDb.Create(_dbName);
			foreach(PrefName prefName in new[] { PrefName.EasyNoClinics,PrefName.ShowFeatureReactivations,PrefName.EasyHidePublicHealth }) {
				Prefs.UpdateBoolNoCache(prefName,true);
			}
			Cache.Refresh(InvalidType.AllLocal);
			_provNum=Crud.ProviderCrud.Insert(new Provider { Abbr="DocS",LName="Sample",FName="Dana" });
			_defNumStatus=Crud.DefCrud.Insert(new Def { Category=DefCat.RecallUnschedStatus,ItemName="Alpha",ItemValue="",ItemOrder=90 });
			string itemValueReact=CommItemTypeAuto.REACT.GetDescription(true);
			if(!Defs.GetDefsForCategory(DefCat.CommLogTypes,true).Any(x => x.ItemValue==itemValueReact)) {
				Crud.DefCrud.Insert(new Def { Category=DefCat.CommLogTypes,ItemName="Reactivation",ItemValue=itemValueReact,ItemOrder=90 });
			}
			Crud.ProcedureCodeCrud.Insert(new ProcedureCode { ProcCode="Z0120",Descript="Sample exam",AbbrDesc="Exam",ProcCat=Defs.GetDefsForCategory(DefCat.ProcCodeCats,true)[0].DefNum });
			_recallType=new RecallType { Description="Sample recall",DefaultInterval=new B.Interval(0,0,6,0),TimePattern="/XX/",Procedures="Z0120" };
			_recallType.RecallTypeNum=Crud.RecallTypeCrud.Insert(_recallType);
			Cache.Refresh(InvalidType.AllLocal);
			foreach((PrefName prefName,string value) in new[] { (PrefName.RecallTypesShowingInList,""),(PrefName.RecallDaysPast,"30"),(PrefName.RecallDaysFuture,"30"),(PrefName.RecallMaxNumberReminders,"-1"),
				(PrefName.RecallShowIfDaysFirstReminder,"0"),(PrefName.RecallShowIfDaysSecondReminder,"0"),(PrefName.ReactivationDaysPast,"30"),(PrefName.ReactivationContactInterval,"-1"),
				(PrefName.ReactivationCountContactMax,"-1") })
			{
				Prefs.UpdateString(prefName,value);
			}
			Cache.Refresh(InvalidType.AllLocal);
			AddPatient("Anna","",x => { x.PreferRecallMethod=ContactMethod.Email;x.Preferred="Annie"; });
			AddPatient("Ben","Anna",x => { x.PreferRecallMethod=ContactMethod.Email;x.Birthdate=new DateTime(2012,7,8); });
			AddPatient("Cleo","",x => { x.PreferRecallMethod=ContactMethod.WkPhone;x.Address2="Unit 2"; });
			AddRecall("Anna",3,_defNumStatus);
			AddRecall("Ben",5);
			AddRecall("Cleo",7);
			foreach(string fName in _dictPatients.Keys) {
				AddProc(fName,_dateSeen.AddDays(_dictPatients.Keys.ToList().IndexOf(fName)));
			}
			_commlogRecall=AddCommlog("Cleo",CommItemTypeAuto.RECALL,DateTime.Today.AddHours(8).AddMinutes(15));
			_commlogReact=AddCommlog("Cleo",CommItemTypeAuto.REACT,DateTime.Today.AddDays(-40).AddHours(14).AddMinutes(5));
			_reactivation=new Reactivation { PatNum=_dictPatients["Cleo"].PatNum,ReactivationStatus=_defNumStatus,ReactivationNote="Moved" };
			_reactivation.ReactivationNum=Crud.ReactivationCrud.Insert(_reactivation);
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
		private static Patient GetPatient(long patNum) => _dictPatients.Values.First(x => x.PatNum==patNum);

		private static JsonObject WithCovers(JsonObject jsonObject,IEnumerable<long> patNums) {
			jsonObject["Covers"]=new JsonObject { ["PatNums"]=AppointmentCalls.ToArray(patNums.ToList()) };
			return jsonObject;
		}

		private static JsonObject MakeRecalls(Dictionary<string,string> dictQuery) {
			List<Recall> listRecalls=dictQuery.TryGetValue("RecallNums",out string? recallNums) ? recallNums.Split(',').Select(x => _dictRecalls.Values.First(y => y.RecallNum==long.Parse(x))).ToList()
				: _dictRecalls.Values.ToList();
			bool isWithAddresses=dictQuery.ContainsKey("Parts");
			return WithCovers(ListsPractice.MakePage(dictQuery,listRecalls.Select(x => {
				Patient patient=GetPatient(x.PatNum);
				Patient guarantor=GetPatient(patient.Guarantor);
				bool isReminded=x.PatNum==_commlogRecall.PatNum;
				return ScreenPractice.ToNode(new RecallListRow { RecallNum=x.RecallNum,PatNum=x.PatNum,LName=patient.LName,FName=patient.FName,MiddleI=patient.MiddleI,Preferred=patient.Preferred,
					AgeYears=Patients.DateToAge(patient.Birthdate),DateDue=DateOnly.FromDateTime(x.DateDue),RecallTypeNum=x.RecallTypeNum,RecallStatus=x.RecallStatus==0 ? (long?)null : x.RecallStatus,Note=x.Note,
					Priority=x.Priority.ToString(),RecallInterval=new OpenPmsDentalBusiness.Api.Interval { Months=6 },HmPhone=patient.HmPhone,WkPhone=patient.WkPhone,WirelessPhone=patient.WirelessPhone,
					Email=patient.Email,PreferRecallMethod=patient.PreferRecallMethod.ToString(),Guarantor=guarantor.PatNum,GuarantorEmail=guarantor.Email,GuarantorFName=guarantor.FName,GuarantorLName=guarantor.LName,
					NumReminders=isReminded ? 1 : 0,DateLastReminder=isReminded ? DateOnly.FromDateTime(_commlogRecall.CommDateTime) : (DateOnly?)null,BillingType=patient.BillingType,ETag="\"r"+x.RecallNum+"\"",
					PatientAddress=!isWithAddresses ? null : new RecallListRowPatientAddress { Address=patient.Address,Address2=patient.Address2,City=patient.City,State=patient.State,Zip=patient.Zip,
						Language=patient.Language },
					GuarantorAddress=!isWithAddresses ? null : new RecallListRowGuarantorAddress { Address=guarantor.Address,Address2=guarantor.Address2,City=guarantor.City,State=guarantor.State,Zip=guarantor.Zip,
						Language=guarantor.Language } });
			}).ToList()),listRecalls.Select(x => x.PatNum));
		}

		private static JsonObject MakeReminders(Dictionary<string,string> dictQuery) {
			Patient patient=GetPatient(_commlogRecall.PatNum);
			return WithCovers(ListsPractice.MakePage(dictQuery,new List<JsonObject> { ScreenPractice.ToNode(new RecallReminder { DateTimeSent=new DateTimeOffset(_commlogRecall.CommDateTime),PatNum=patient.PatNum,
				LName=patient.LName,FName=patient.FName,MiddleI=patient.MiddleI,Preferred=patient.Preferred,AgeYears=Patients.DateToAge(patient.Birthdate),Way="Commlog",Mode="Phone",CommSource="User",
				CommlogNum=_commlogRecall.CommlogNum }) }),new[] { patient.PatNum });
		}

		private static JsonObject MakeReactivations(Dictionary<string,string> dictQuery) {
			List<Patient> listPatients=dictQuery.TryGetValue("PatNums",out string? patNums) ? patNums.Split(',').Select(x => GetPatient(long.Parse(x))).ToList() : _dictPatients.Values.ToList();
			bool isWithAddresses=dictQuery.ContainsKey("Parts");
			return WithCovers(ListsPractice.MakePage(dictQuery,listPatients.Select(x => {
				Patient guarantor=GetPatient(x.Guarantor);
				bool isContacted=x.PatNum==_reactivation.PatNum;
				return ScreenPractice.ToNode(new ReactivationListRow { PatNum=x.PatNum,LName=x.LName,FName=x.FName,MiddleI=x.MiddleI,Preferred=x.Preferred,PatStatus=x.PatStatus.ToString(),
					AgeYears=Patients.DateToAge(x.Birthdate),PriProv=x.PriProv,BillingType=x.BillingType,PreferRecallMethod=x.PreferRecallMethod.ToString(),Email=x.Email,GuarantorEmail=guarantor.Email,
					HmPhone=x.HmPhone,WkPhone=x.WkPhone,WirelessPhone=x.WirelessPhone,Guarantor=x.Guarantor,GuarantorLName=guarantor.LName,GuarantorFName=guarantor.FName,
					GuarantorPreferred=guarantor.Preferred,DateLastSeen=DateOnly.FromDateTime(_dateSeen.AddDays(_dictPatients.Values.ToList().FindIndex(y => y.PatNum==x.PatNum))),NumContacts=isContacted ? 1 : 0,
					DateTimeLastContact=isContacted ? new DateTimeOffset(_commlogReact.CommDateTime) : (DateTimeOffset?)null,ReactivationNum=isContacted ? _reactivation.ReactivationNum : (long?)null,
					ReactivationStatus=isContacted ? _defNumStatus : (long?)null,DoNotContact=isContacted ? false : (bool?)null,ReactivationNote=isContacted ? _reactivation.ReactivationNote : null,
					PatientAddress=!isWithAddresses ? null : new ReactivationListRowPatientAddress { Address=x.Address,Address2=x.Address2,City=x.City,State=x.State,Zip=x.Zip,Language=x.Language },
					GuarantorAddress=!isWithAddresses ? null : new ReactivationListRowGuarantorAddress { Address=guarantor.Address,Address2=guarantor.Address2,City=guarantor.City,State=guarantor.State,Zip=guarantor.Zip,
						Language=guarantor.Language } });
			}).ToList()),listPatients.Select(x => x.PatNum));
		}
		#endregion The answers

		private static void SelectTab(FormRecallList formRecallList,string nameTab) {
			OpenPmsDental.UI.TabControl tabControl=WindowRig.Get<OpenPmsDental.UI.TabControl>(formRecallList,"tabControl");
			tabControl.SelectedTab=WindowRig.Get<OpenPmsDental.UI.TabPage>(formRecallList,nameTab);
		}

		private static void SetDays(FormRecallList formRecallList,string name,DateTime dateFrom,DateTime dateTo) {
			ODDateRangePicker odDateRangePicker=WindowRig.Get<ODDateRangePicker>(formRecallList,name);
			odDateRangePicker.SetDateTimeFrom(dateFrom);
			odDateRangePicker.SetDateTimeTo(dateTo);
		}

		private static string ToText(DateTime date) => date.ToString("yyyy-MM-dd");

		#region The same in both ways to read
		[TestMethod]
		public void Recalls_AreTheSame_AlsoByFamily() {
			foreach(bool isGrouped in new[] { false,true }) {
				(List<string> listRows,string asked)=CompareBoth(x => new Rig(x),() => new FormRecallList(),"FormRecallList_Load","gridRecalls","FillRecalls",
					x => WindowRig.Get<OpenPmsDental.UI.CheckBox>(x,"checkGroupFamiliesRecalls").Checked=isGrouped,ListsPractice.RECALLS,MakeRecalls);
				Assert.AreEqual(3,listRows.Count);
				StringAssert.StartsWith(listRows[0],DateTime.Today.AddDays(3).ToShortDateString()+"|Sampleton, 'Annie' Anna|");
				StringAssert.EndsWith(listRows[0],"|anna@example.com|Alpha|Note Anna");
				StringAssert.Contains(listRows[1],isGrouped ? "|anna@example.com|" : "|ben@example.com|");
				StringAssert.Contains(listRows[2],"|1|"+DateTime.Today.ToShortDateString()+"|Wk:555-0102|");
				StringAssert.StartsWith(asked,"/recalls/List?DateStart="+ToText(DateTime.Today.AddDays(-30))+"&DateEnd="+ToText(DateTime.Today.AddDays(30)));
				Assert.AreEqual(isGrouped,asked.Contains("&GroupByFamily=true"),asked);
				Assert.IsFalse(asked.Contains('\n'),asked);
			}
		}

		[TestMethod]
		public void Reminders_AreTheSame() {
			(List<string> listRows,string asked)=CompareBoth(x => new Rig(x),() => new FormRecallList(),"FormRecallList_Load","gridReminders","FillGridReminders",
				x => {
					SelectTab(x,"tabPageReminders");
					SetDays(x,"datePickerRemind",DateTime.Today.AddDays(-3),DateTime.Today);
				},ListsPractice.REMINDERS,MakeReminders);
			StringAssert.Contains(listRows.Single(),"Sampleton, Cleo");
			Assert.AreEqual("/recalls/Reminders?DateFrom="+ToText(DateTime.Today.AddDays(-3))+"&DateTo="+ToText(DateTime.Today),asked);
		}

		[TestMethod]
		public void Reactivations_AreTheSame_AlsoByFamily() {
			foreach(bool isGrouped in new[] { false,true }) {
				(List<string> listRows,string asked)=CompareBoth(x => new Rig(x),() => new FormRecallList(),"FormRecallList_Load","gridReactivations","FillReactivationGrid",
					x => {
						SelectTab(x,"tabPageReactivations");
						SetDays(x,"datePickerReact",DateTime.Today.AddYears(-3),DateTime.Today.AddDays(-30));
						OpenPmsDental.UI.ComboBox comboSort=WindowRig.Get<OpenPmsDental.UI.ComboBox>(x,"comboSortReact");
						comboSort.SetSelectedEnum(ReactivationListSort.LastSeen);
						WindowRig.Get<OpenPmsDental.UI.CheckBox>(x,"checkGroupFamiliesReact").Checked=isGrouped;
					},ListsPractice.REACTIVATIONS,MakeReactivations);
				Assert.AreEqual(3,listRows.Count);
				StringAssert.StartsWith(listRows[0],_dateSeen.ToShortDateString()+"|Sampleton, 'Annie' Anna|");
				StringAssert.Contains(listRows[1],isGrouped ? "|anna@example.com|" : "|ben@example.com|");
				StringAssert.EndsWith(listRows[2],"|1|"+_commlogReact.CommDateTime+"|Wk:555-0102|Alpha|Moved");
				StringAssert.StartsWith(asked,"/reactivations/List?");
				Assert.AreEqual(isGrouped,asked.Contains("GroupByFamily=true"),asked);
				Assert.IsFalse(asked.Contains('\n'),asked);
			}
		}

		private static string WriteTable(DataTable table) {
			return string.Join("\n",table.Rows.Cast<DataRow>().Select(x => string.Join("|",table.Columns.Cast<DataColumn>().Select(y => y.ColumnName+"="+x[y]))));
		}

		///<summary>For the labels, postcards and e-mails, in the order in which the grid shows the rows.</summary>
		[TestMethod]
		public void TheAddresses_AreTheSame_InOneCall() {
			List<long> listRecallNums=new[] { "Cleo","Ben","Anna" }.Select(x => _dictRecalls[x].RecallNum).ToList();
			List<long> listPatNums=new[] { "Cleo","Ben","Anna" }.Select(x => _dictPatients[x].PatNum).ToList();
			foreach(bool isGrouped in new[] { false,true }) {
				string recalls;
				string reactivations;
				using(new Rig(isApi:false)) {
					DataTable tableRecalls=Recalls.GetAddrTable(listRecallNums,isGrouped);
					Assert.AreEqual(isGrouped ? 2 : 3,tableRecalls.Rows.Count);
					recalls=WriteTable(tableRecalls);
					reactivations=WriteTable(Reactivations.GetAddrTable(listPatNums,isGrouped));
				}
				using Rig rig=new Rig(isApi:true);
				rig.Practice.DictLists[ListsPractice.RECALLS]=MakeRecalls;
				rig.Practice.DictLists[ListsPractice.REACTIVATIONS]=MakeReactivations;
				Assert.AreEqual(recalls,WriteTable(RecallListReads.GetRecallAddresses(listRecallNums,isGrouped)));
				Assert.AreEqual("/recalls/List?RecallNums="+string.Join(",",listRecallNums)+"&Parts=Addresses&Limit=3",rig.TakeAsked());
				Assert.AreEqual(reactivations,WriteTable(RecallListReads.GetReactivationAddresses(listPatNums,isGrouped)));
				Assert.AreEqual("/reactivations/List?PatNums="+string.Join(",",listPatNums)+"&Parts=Addresses&Limit=3",rig.TakeAsked());
			}
		}

		///<summary>Two children are chosen and their guarantor is not: the letter to the family greets the guarantor by the preferred name, which only the answer's rows of the children have.</summary>
		[TestMethod]
		public void TheFamilysLetter_GreetsTheGuarantorWhoIsNotChosen_ByThePreferredName() {
			AddPatient("Dora","Anna",x => x.Birthdate=new DateTime(2014,9,10));
			long patNumDora=_dictPatients["Dora"].PatNum;
			try {
				List<long> listPatNums=new List<long> { _dictPatients["Ben"].PatNum,patNumDora };
				string reactivations;
				using(new Rig(isApi:false)) {
					reactivations=WriteTable(Reactivations.GetAddrTable(listPatNums,true));
				}
				StringAssert.Contains(reactivations,"patientNameF=Annie|");
				using Rig rig=new Rig(isApi:true);
				rig.Practice.DictLists[ListsPractice.REACTIVATIONS]=MakeReactivations;
				Assert.AreEqual(reactivations,WriteTable(RecallListReads.GetReactivationAddresses(listPatNums,true)));
			}
			finally {
				_dictPatients.Remove("Dora");
				Crud.PatientCrud.Delete(patNumDora);
			}
		}

		[TestMethod]
		public void TheUndoCount_AndTodaysEntry_AreAsked() {
			int count;
			using(new Rig(isApi:false)) {
				count=Commlogs.GetRecallUndoCount(DateTime.Today);
			}
			Assert.AreEqual(1,count);
			using Rig rig=new Rig(isApi:true);
			rig.Practice.DictLists[UNDO]=x => new JsonObject { ["Count"]=count };
			rig.Practice.DictLists[COMMLOGS]=x => new JsonObject { ["Items"]=x["PatNum"]==_commlogRecall.PatNum.ToString() ? new JsonArray(new JsonObject()) : new JsonArray(),["Next"]=null };
			Assert.AreEqual(count,RecallListReads.GetUndoCount(DateTime.Today));
			Assert.AreEqual("/commlogs/RecallUndoCount?Date="+ToText(DateTime.Today),rig.TakeAsked());
			Assert.IsTrue(RecallListReads.HasRecallCommlogToday(_commlogRecall.PatNum));
			Assert.AreEqual("/commlogs?PatNum="+_commlogRecall.PatNum+"&CommType="+_commlogRecall.CommType+"&DateStart="+ToText(DateTime.Today)+"&Limit=1",rig.TakeAsked());
			Assert.IsFalse(RecallListReads.HasRecallCommlogToday(_dictPatients["Ben"].PatNum));
		}

		///<summary>The API tells the number only to whoever may undo. Asked for somebody else, its refusal stood before the window at each date.</summary>
		[TestMethod]
		public void Undo_AsksTheCountOnlyOfWhoMayUndo() {
			using Rig rig=new Rig(isApi:true);
			rig.Practice.DictLists[UNDO]=x => new JsonObject { ["Count"]=7 };
			string Open(DateTime dateBoxBegins) {
				rig.TakeAsked();
				string shown="";
				List<string> listMessages=InWindow(() => {
					FormRecallListUndo formRecallListUndo=new FormRecallListUndo();
					WindowRig.Get<OpenPmsDental.UI.ODDatePicker>(formRecallListUndo,"odDatePicker").DefaultDateTime=dateBoxBegins;
					WindowRig.Call(WindowRig.Get<Control>(formRecallListUndo,"odDatePicker"),"ODDatePicker_Load");//as in a window that is shown: the picker is loaded first, and listens to its text from then on
					return formRecallListUndo;
				},"FormRecallListUndo_Load",form => shown=WindowRig.Get<Control>(form,"labelCount").Text);
				return shown+"|"+rig.TakeAsked()+"|"+string.Join(";",listMessages);
			}
			Assert.IsTrue(Security.IsAuthorized(EnumPermType.SecurityAdmin,true),"The practice's first user is its administrator.");
			DateTime dateOther=DateTime.Today.AddDays(-40);
			Assert.AreEqual("7|/commlogs/RecallUndoCount?Date="+ToText(DateTime.Today)+"|",Open(dateOther));
			Assert.AreEqual("7|/commlogs/RecallUndoCount?Date="+ToText(DateTime.Today)+"|",Open(DateTime.Today),"On January 1 the box begins with today.");
			Userod userodBefore=Security.CurUser;
			try {
				Security.CurUser=new Userod { UserNum=987654321,UserName="Frontdesk" };
				Assert.AreEqual("||",Open(dateOther));
			}
			finally {
				Security.CurUser=userodBefore;
			}
		}
		#endregion The same in both ways to read

		#region The windows of one patient
		private static JsonObject ToAnswer(Recall recall) {
			return ScreenPractice.ToNode(new OpenPmsDentalBusiness.Api.Recall { RecallNum=recall.RecallNum,PatNum=recall.PatNum,RecallTypeNum=recall.RecallTypeNum,DateDue=DateOnly.FromDateTime(recall.DateDue),
				DateDueCalc=DateOnly.FromDateTime(recall.DateDueCalc),RecallInterval=new OpenPmsDentalBusiness.Api.RecallRecallInterval { Months=recall.RecallInterval.Months },RecallStatus=recall.RecallStatus,Note=recall.Note,
				IsDisabled=false,DisableUntilBalance=0,Priority="Normal",TimePatternOverride=recall.TimePatternOverride,DateTStamp=DateTimeOffset.Now });
		}

		///<summary>READS-RECALLS, section 3a: the same rows; read in the background, with Set Perio off until they are there. Without an answer it is said.</summary>
		[TestMethod]
		public void RecallsOfAPatient_AreTheSame_InBothWaysToRead() {
			ApiOperation apiOperationList=new ApiOperation("listRecalls","GET","/recalls","1.0",needsToken:true,takesIdempotencyKey:false,requiresIfMatch:false,permission:"AppointmentsModule,FamilyModule",
				typeRequest:null,typeResponse:typeof(RecallList));
			long patNum=_dictPatients["Anna"].PatNum;
			List<string> listShown=new List<string>();
			foreach(bool isApi in new[] { false,true }) {
				using Rig rig=new Rig(isApi);
				rig.Kit?.Api.Serve(apiOperationList,call => new JsonObject { ["Items"]=new JsonArray((JsonNode)ToAnswer(_dictRecalls["Anna"])),["Next"]=null,["ServerDateTime"]=DateTimeOffset.Now });
				List<string> listMessages=InWindow(() => new FormRecallsPat { PatNum=patNum },"FormRecallsPat_Load",form => {
					GridOD grid=WindowRig.Get<GridOD>(form,"gridMain");
					Control butPerio=WindowRig.Get<Control>(form,"butPerio");
					Assert.AreEqual(!isApi,butPerio.Enabled);
					WaitUntil(() => butPerio.Enabled,"the recalls");
					Pump(300);//the sync, and the recalls after it
					listShown.Add(string.Join("\n",GetRows(grid)));
					if(isApi) {
						string[] arrayAsked=rig.TakeAsked().Split('\n');
						Assert.AreEqual("/recalls?PatNum="+patNum+"&Limit=1000",arrayAsked[0]);
						Assert.IsTrue(arrayAsked.All(x => x==arrayAsked[0] || x=="POST /recalls/Synch"),string.Join("\n",arrayAsked));
					}
				});
				Assert.AreEqual(0,listMessages.Count,string.Join("\n",listMessages));
			}
			Assert.AreEqual(listShown[0],listShown[1]);
			StringAssert.Contains(listShown[0],"Sample recall|");
			using Rig rigAway=new Rig(isApi:true);
			rigAway.Kit!.Api.Serve(apiOperationList,call => throw new FakeSetupListsApi.Refusal(403,"forbidden","Not allowed."));
			Assert.AreEqual(1,InWindow(() => new FormRecallsPat { PatNum=patNum },"FormRecallsPat_Load",form => {
				Pump(500);
				Assert.IsFalse(WindowRig.Get<Control>(form,"butPerio").Enabled,"Nobody knows whether the patient is a perio patient.");
			}).Count);
		}

		///<summary>READS-RECALLS, section 3: Edit Reactivation has the name, the last contact and, through the API, the reactivation itself from the row: nothing is asked. One that was deleted meanwhile is said; it stopped with an error.</summary>
		[TestMethod]
		public void EditReactivation_TakesWhatTheRowShows() {
			List<string> listShown=new List<string>();
			foreach(bool isApi in new[] { false,true }) {
				using Rig rig=new Rig(isApi);
				if(isApi) {
					rig.Practice.DictLists[ListsPractice.REACTIVATIONS]=MakeReactivations;
				}
				string asked="";
				WindowRig.Run(() => {
					using FormRecallList form=new FormRecallList();
					Assert.AreNotEqual(IntPtr.Zero,form.Handle);
					WindowRig.Call(form,"FormRecallList_Load");
					GridOD grid=OpenReactivations(form);
					rig.Kit?.Server.ClearRequests();
					WindowRig.CallWith(form,"gridReactivations_CellDoubleClick",new ODGridClickEventArgs(0,GetRows(grid).FindIndex(x => x.Contains("Cleo")),MouseButtons.Left));
					asked=isApi ? rig.TakeAsked() : "";
				},form => {
					listShown.Add(form is FormReactivationEdit ? WindowRig.Get<Control>(form,"textPatName").Text+"|"+WindowRig.Get<Control>(form,"textDateLastContacted").Text+"|"+WindowRig.Get<Control>(form,"textNote").Text
						: form.GetType().Name);
					return false;//closed, as with Cancel
				});
				Assert.AreEqual("",asked);
			}
			Assert.AreEqual(2,listShown.Count,string.Join("\n",listShown));
			Assert.AreEqual(listShown[0],listShown[1]);
			StringAssert.StartsWith(listShown[0],"Cleo Sampleton|");
			StringAssert.EndsWith(listShown[0],"|Moved");
			StringAssert.Contains(listShown[0],_commlogReact.CommDateTime.ToString());
			using Rig rigDatabase=new Rig(isApi:false);
			try {
				List<string> listMessages=InWindow(() => new FormRecallList(),"FormRecallList_Load",form => {
					GridOD grid=OpenReactivations(form);
					int row=GetRows(grid).FindIndex(x => x.Contains("Cleo"));
					DataCore.NonQ("DELETE FROM reactivation WHERE ReactivationNum="+_reactivation.ReactivationNum);
					WindowRig.CallWith(form,"gridReactivations_CellDoubleClick",new ODGridClickEventArgs(0,row,MouseButtons.Left));
				});
				StringAssert.Contains(listMessages.Single(),"This reactivation was deleted.");
			}
			finally {
				Crud.ReactivationCrud.Insert(_reactivation,true);
			}
		}

		private static GridOD OpenReactivations(FormRecallList form) {
			SelectTab(form,"tabPageReactivations");
			SetDays(form,"datePickerReact",DateTime.Today.AddYears(-3),DateTime.Today.AddDays(-30));
			WindowRig.Call(form,"FillReactivationGrid");
			GridOD grid=WindowRig.Get<GridOD>(form,"gridReactivations");
			WaitUntil(() => GetRows(grid).Exists(x => x.Contains("Cleo")),"the list");
			Pump(300);
			return grid;
		}
		#endregion The windows of one patient

		#region An open list
		[TestMethod]
		public void WhileAListLoads_NothingIsPrintedOrSentOfIt() {
			using Rig rig=new Rig(isApi:true);
			rig.Practice.DictLists[ListsPractice.RECALLS]=MakeRecalls;
			rig.Practice.DictLists[ListsPractice.REACTIVATIONS]=MakeReactivations;
			rig.AssertWaitsForItsList(() => new FormRecallList(),"FormRecallList_Load",x => { },"_apiListRecalls","FillRecalls","butPrint_Click","butReport_Click","butLabels_Click");
			rig.AssertWaitsForItsList(() => new FormRecallList(),"FormRecallList_Load",x => {
				SelectTab(x,"tabPageReactivations");
				SetDays(x,"datePickerReact",DateTime.Today.AddYears(-3),DateTime.Today.AddDays(-30));
			},"_apiListReact","FillReactivationGrid","butPrint_Click","butLabels_Click");
		}

		///<summary>One save for all; the list is asked for once, with the same rows chosen. A recall that somebody deleted meanwhile is said with the patient's name, and the others are set.</summary>
		[TestMethod]
		[DataRow(false)]
		[DataRow(true)]
		public void AStatusForTwo_IsOneSave_AndBringsTheListOnce(bool isOneGone) {
			using Rig rig=new Rig(isApi:true);
			rig.Practice.PathInSaves=ListsPractice.RECALLS;
			rig.Practice.DictLists[ListsPractice.RECALLS]=MakeRecalls;
			rig.Kit!.Api.Serve(ApiOperations.SetRecallStatuses,call => {
				CollectionAssert.AreEquivalent(new[] { _dictRecalls["Ben"].RecallNum,_dictRecalls["Cleo"].RecallNum },call.Body["RecallNums"]!.AsArray().Select(x => (long)x!).ToArray());
				_dictRecalls["Ben"].RecallStatus=_defNumStatus;
				JsonArray jsonArrayNotSet=new JsonArray();
				if(isOneGone) {
					jsonArrayNotSet.Add((JsonNode)new JsonObject { ["RecallNum"]=_dictRecalls["Cleo"].RecallNum,["Reason"]="not_found" });
				}
				else {
					_dictRecalls["Cleo"].RecallStatus=_defNumStatus;
				}
				rig.Practice.Change();
				return new JsonObject { ["Set"]=new JsonArray(_dictRecalls["Ben"].RecallNum),["Unchanged"]=new JsonArray(),["NotSet"]=jsonArrayNotSet };
			});
			try {
				List<string> listMessages=InWindow(() => new FormRecallList(),"FormRecallList_Load",form => {
					WindowRig.Call(form,"FillRecalls");
					GridOD grid=WindowRig.Get<GridOD>(form,"gridRecalls");
					WaitUntil(() => grid.ListGridRows.Count==3,"the list");
					grid.SetSelected(1,true);
					grid.SetSelected(2,true);
					rig.TakeAsked();
					WindowRig.Get<OpenPmsDental.UI.ComboBox>(form,"comboSetStatusRecalls").SetSelectedDefNum(_defNumStatus);
					WindowRig.Call(form,"butSetStatusRecalls_Click");
					WaitUntil(() => GetRows(grid).Count(x => x.Contains("|Alpha|"))==(isOneGone ? 2 : 3),"the new status");
					Pump(300);
					string[] arrayAsked=rig.TakeAsked().Split('\n');
					Assert.AreEqual(1,arrayAsked.Count(x => x.StartsWith("POST /recalls/")),string.Join("\n",arrayAsked));
					Assert.IsTrue(arrayAsked.Count(x => x.StartsWith("/recalls/List"))<=1,string.Join("\n",arrayAsked));
				});
				Assert.AreEqual(isOneGone,listMessages.Exists(x => x.Contains("deleted meanwhile") && x.Contains("Cleo") && !x.Contains("Ben")),string.Join("\n",listMessages));
			}
			finally {
				_dictRecalls["Ben"].RecallStatus=0;
				_dictRecalls["Cleo"].RecallStatus=0;
			}
		}

		///<summary>LB2: the rows chosen were looked for by the number of the reactivation, 0 for most patients, and lost anyway when the grid was filled: nobody was chosen after a status or a letter.</summary>
		[TestMethod]
		public void Reactivations_WhoIsChosenStaysChosen_AndNobodyElse() {
			using Rig rig=new Rig(isApi:false);
			InWindow(() => new FormRecallList(),"FormRecallList_Load",form => {
				SelectTab(form,"tabPageReactivations");
				SetDays(form,"datePickerReact",DateTime.Today.AddYears(-3),DateTime.Today.AddDays(-30));
				WindowRig.Call(form,"FillReactivationGrid");
				GridOD grid=WindowRig.Get<GridOD>(form,"gridReactivations");
				int row=GetRows(grid).FindIndex(x => x.Contains("Sampleton, Ben"));
				Assert.AreEqual(3,grid.ListGridRows.Count);
				grid.SetSelected(row,true);
				WindowRig.Call(form,"FillReactivationGrid");
				CollectionAssert.AreEqual(new[] { row },grid.SelectedIndices);
			});
		}
		#endregion An open list
	}
}
