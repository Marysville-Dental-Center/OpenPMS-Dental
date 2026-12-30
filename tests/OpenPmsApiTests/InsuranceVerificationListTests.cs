// READS-INS, piece 6 (docs/port-notes/READS-INS.md): the Insurance Verification List, read once from a scratch database and once from the stand-in of the API: the same cells and the same text beside the list; what
// each of its lists asks; the users to choose from; a save whose answer brings the list. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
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
using OpenPmsDentalBusiness.Api.InsuranceSetup;
using OpenPmsDentalBusiness.Api.Rows;
using static OpenPmsApi.Tests.ListWindowRig;
using Crud=OpenPmsDentalBusiness.Crud;
using InsPlan=OpenPmsDentalBusiness.InsPlan;
using PatientFieldShown=OpenPmsDentalBusiness.PatientFieldShown;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class InsuranceVerificationListTests {
		private const string WORKLIST="/api/v1/insverifies/Worklist";
		private const string LOAD="FormInsVerificationList_Load";
		private const string REFRESH="butRefresh_Click";
		private static readonly string _dbName=ScratchDb.NewName();
		private static readonly DateTime _dateTimeAssigned=DateTime.Today.AddDays(-1).AddHours(15);
		private static string? _skipReason;
		private static long _carrierNum;
		///<summary>May work with the list; is hidden; has lost the right.</summary>
		private static long _userNumVerifier;
		private static long _userNumHidden;
		private static long _userNumWithout;
		private static long _defNum;
		private static readonly Dictionary<string,Covered> _dictCovered=new Dictionary<string,Covered>();

		private sealed class Covered {
			public Patient Pat=null!;
			public PatPlan PatPlan=null!;
			public InsSub InsSub=null!;
			public InsPlan InsPlan=null!;
			public Appointment Appointment=null!;
			public InsVerify InsVerifyPat=null!;
			public InsVerify InsVerifyPlan=null!;
		}

		#region The practice
		private static long AddUser(string userName,bool isHidden,params EnumPermType[] arrayPermTypes) {
			long userGroupNum=Crud.UserGroupCrud.Insert(new UserGroup { Description=userName });
			foreach(EnumPermType permType in arrayPermTypes) {
				Crud.GroupPermissionCrud.Insert(new GroupPermission { UserGroupNum=userGroupNum,PermType=permType });
			}
			long userNum=Crud.UserodCrud.Insert(new Userod { UserName=userName,IsHidden=isHidden });
			Crud.UserGroupAttachCrud.Insert(new UserGroupAttach { UserNum=userNum,UserGroupNum=userGroupNum });
			return userNum;
		}

		///<summary>A patient who is their own subscriber, with one appointment. Nothing is verified yet.</summary>
		private static void AddCovered(string fName,string preferred,int hours,InsPlan insPlan,Action<InsVerify> actionPat,Action<InsVerify> actionPlan) {
			Patient patient=new Patient { LName="Sampleton",FName=fName,Preferred=preferred,PatStatus=PatientStatus.Patient,Birthdate=new DateTime(1980,2,3),SSN="000123456" };
			patient.PatNum=Crud.PatientCrud.Insert(patient);
			patient.Guarantor=patient.PatNum;
			DataCore.NonQ("UPDATE patient SET Guarantor=PatNum WHERE PatNum="+patient.PatNum);
			InsSub insSub=new InsSub { PlanNum=insPlan.PlanNum,Subscriber=patient.PatNum,SubscriberID="ID"+fName,BenefitNotes="",SubscNote="" };
			insSub.InsSubNum=Crud.InsSubCrud.Insert(insSub);
			PatPlan patPlan=new PatPlan { PatNum=patient.PatNum,InsSubNum=insSub.InsSubNum,Ordinal=1,PatID="" };
			patPlan.PatPlanNum=Crud.PatPlanCrud.Insert(patPlan);
			Appointment appointment=new Appointment { PatNum=patient.PatNum,AptDateTime=DateTime.Today.AddDays(1).AddHours(hours),AptStatus=ApptStatus.Scheduled,Pattern="//",PatternSecondary="",Note="",ProcDescript="" };
			appointment.AptNum=Crud.AppointmentCrud.Insert(appointment);
			InsVerify Verify(VerifyTypes verifyTypes,long fKey,Action<InsVerify> action) {
				InsVerify insVerify=InsVerifies.GetOneByFKey(fKey,verifyTypes)??new InsVerify { VerifyType=verifyTypes,FKey=fKey,Note="" };
				action(insVerify);
				if(insVerify.InsVerifyNum==0) {
					insVerify.InsVerifyNum=Crud.InsVerifyCrud.Insert(insVerify);
				}
				else {
					Crud.InsVerifyCrud.Update(insVerify);
				}
				return insVerify;
			}
			_dictCovered[fName]=new Covered { Pat=patient,PatPlan=patPlan,InsSub=insSub,InsPlan=insPlan,Appointment=appointment,
				InsVerifyPat=Verify(VerifyTypes.PatientEnrollment,patPlan.PatPlanNum,actionPat),InsVerifyPlan=Verify(VerifyTypes.InsuranceBenefit,insPlan.PlanNum,actionPlan) };
		}

		private static InsPlan AddPlan(string groupNum,long employerNum) {
			InsPlan insPlan=new InsPlan { CarrierNum=_carrierNum,EmployerNum=employerNum,GroupNum=groupNum,GroupName="Group "+groupNum,PlanType="",PlanNote="Note "+groupNum,TrojanID="",DivisionNo="" };
			insPlan.PlanNum=Crud.InsPlanCrud.Insert(insPlan);
			return insPlan;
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
			ScratchDb.Create(_dbName);
			Cache.Refresh(InvalidType.AllLocal);
			_userNumVerifier=AddUser("Verifier",false,EnumPermType.InsPlanVerifyList,EnumPermType.InsuranceVerification,EnumPermType.PatientDOBView,EnumPermType.PatientSSNView);
			_userNumHidden=AddUser("Leaver",true,EnumPermType.InsPlanVerifyList);
			_userNumWithout=AddUser("Mover",false);
			_carrierNum=Crud.CarrierCrud.Insert(new Carrier { CarrierName="Verified Alpha",Address="",Address2="",City="",State="",Zip="",Phone="(555)555-0101",ElectID="",CDAnetVersion="",TIN="" });
			_defNum=Crud.DefCrud.Insert(new Def { Category=DefCat.InsuranceVerificationStatus,ItemName="Called",ItemValue="" });
			long employerNum=Crud.EmployerCrud.Insert(new Employer { EmpName="Example Works",Address="",Address2="",City="",State="",Zip="",Phone="" });
			InsPlan insPlanShared=AddPlan("20",0);
			AddCovered("Anna","Annie",9,AddPlan("10",employerNum),x => Assign(x,_userNumVerifier,""),x => Assign(x,_userNumVerifier,""));//one line for both
			AddCovered("Bob","",11,insPlanShared,x => Assign(x,_userNumWithout,"Called them."),x => Assign(x,_userNumHidden,"Fax sent."));//a line for each
			AddCovered("Ada","",11,insPlanShared,x => { },x => Assign(x,_userNumHidden,"Fax sent."));//alike in all that the list is sorted by but the name
			Cache.Refresh(InvalidType.AllLocal);
		}

		private static void Assign(InsVerify insVerify,long userNum,string note) {
			insVerify.UserNum=userNum;
			insVerify.Note=note;
			insVerify.DefNum=_defNum;
			insVerify.DateLastAssigned=_dateTimeAssigned;
		}

		[ClassCleanup]
		public static void ClassCleanup() {
			if(_skipReason==null) {
				ScratchDb.Drop(_dbName);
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

		private static ListWindowRig MakeRig(bool isApi) {
			ListWindowRig listWindowRig=new ListWindowRig(_dbName,ApiArea.InsuranceSetup,isApi);
			Security.CurUser=Userods.GetFirstOrDefault(x => x.UserNum==_userNumVerifier);
			if(isApi) {
				listWindowRig.Practice.DictLists[WORKLIST]=MakeWorklist;
				listWindowRig.Practice.PathInSaves=WORKLIST;
				listWindowRig.Kit!.Api.Serve(ApiOperations.ClearExpiredInsVerifies,x => new JsonObject { ["Count"]=0 });
			}
			return listWindowRig;
		}
		#endregion The practice

		#region The answer
		private static ApiInsVerify ToApi(InsVerify insVerify) {
			return new ApiInsVerify { InsVerifyNum=insVerify.InsVerifyNum,FKey=insVerify.FKey,VerifyType=insVerify.VerifyType.ToString(),UserNum=insVerify.UserNum==0 ? (long?)null : insVerify.UserNum,
				DefNum=insVerify.DefNum==0 ? (long?)null : insVerify.DefNum,Note=insVerify.Note,DateLastAssigned=insVerify.DateLastAssigned.Year<1880 ? (DateTimeOffset?)null : new DateTimeOffset(insVerify.DateLastAssigned) };
		}

		private static JsonObject MakeItem(string fName,bool isPat,bool isPlan) {
			Covered covered=_dictCovered[fName];
			return ScreenPractice.ToNode(new InsVerifyWorklistItem { InsVerify=ToApi(isPat ? covered.InsVerifyPat : covered.InsVerifyPlan),PlanInsVerify=isPat && isPlan ? ToApi(covered.InsVerifyPlan) : null,ETag="\"v\"",
				PatNum=covered.Pat.PatNum,AptNum=covered.Appointment.AptNum,AptDateTime=new DateTimeOffset(covered.Appointment.AptDateTime),PatPlanNum=covered.PatPlan.PatPlanNum,InsSubNum=covered.InsSub.InsSubNum,
				PlanNum=covered.InsPlan.PlanNum,CarrierNum=_carrierNum,CarrierName="Verified Alpha",CarrierPhone="(555)555-0101",IsMedicaid=false,LName=covered.Pat.LName,FName=fName,MiddleI="",
				Preferred=covered.Pat.Preferred,Birthdate="1980-02-03",Subscriber=covered.Pat.PatNum,SubscriberID=covered.InsSub.SubscriberID,SubscriberLName=covered.Pat.LName,SubscriberFName=fName,
				SubscriberMiddleI="",SubscriberPreferred=covered.Pat.Preferred,SubscriberBirthdate="1980-02-03",SubscriberSSN=covered.Pat.SSN,GroupName=covered.InsPlan.GroupName,GroupNum=covered.InsPlan.GroupNum,
				PlanNote=covered.InsPlan.PlanNote,EmpName=covered.InsPlan.EmployerNum==0 ? "" : "Example Works" });
		}

		private static JsonObject MakeWorklist(params JsonObject[] arrayItems) {
			return new JsonObject { ["Items"]=new JsonArray(arrayItems),["ServerDateTime"]="2026-12-29T09:00:00Z",["Covers"]=new JsonObject { ["PatNums"]=new JsonArray() } };
		}

		///<summary>By the time of the appointment, those of the same time by its number.</summary>
		private static JsonObject MakeWorklist(Dictionary<string,string> dictQuery) {
			if(dictQuery.ContainsKey("PastDue") || dictQuery.GetValueOrDefault("Filing")=="Medicaid") {
				return MakeWorklist();
			}
			return MakeWorklist(MakeItem("Anna",isPat:true,isPlan:true),MakeItem("Bob",isPat:false,isPlan:true),MakeItem("Bob",isPat:true,isPlan:false),MakeItem("Ada",isPat:true,isPlan:false));
		}
		#endregion The answer

		private static string DayText(int days) => DateTime.Today.AddDays(days).ToString("yyyy-MM-dd");

		[TestMethod]
		public void TheList_IsTheSame_BothWays() {
			(List<string> listRows,string asked)=CompareBoth(MakeRig,() => new FormInsVerificationList(),LOAD,"gridMain",REFRESH,form => SetDays(form),WORKLIST,MakeWorklist);
			Assert.AreEqual(4,listRows.Count);
			StringAssert.StartsWith(listRows[0],"Pat/Ins|Sampleton, 'Annie' Anna|");
			StringAssert.EndsWith(listRows[0],"|Called|"+FormInsVerificationList.GetDateLastAssignedText(_dateTimeAssigned)+"|Verifier");
			StringAssert.StartsWith(listRows[1],"Pat|Sampleton, Ada|","alike but for the name, so by the name");
			StringAssert.EndsWith(listRows[2],"|Mover","without the right now, but the line is theirs");
			StringAssert.EndsWith(listRows[3],"|Leaver (hidden)");
			Assert.AreEqual("/insverifies/Worklist?DateFrom="+DayText(0)+"&DateTo="+DayText(7)+"&PatientEnrollmentDays=30&BenefitEligibilityDays=90&DateFromMedicaid="+DayText(2)+"&DateToMedicaid="+DayText(5)
				+"&PatientEnrollmentDaysMedicaid=20&BenefitEligibilityDaysMedicaid=60",asked);
		}

		private static void SetDays(FormInsVerificationList form) {
			foreach((string name,int value) in new[] { ("textAppointmentScheduledDaysMinStandard",0),("textAppointmentScheduledDaysStandard",7),("textPatientEnrollmentDaysStandard",30),
				("textInsBenefitEligibilityDaysStandard",90),("textAppointmentScheduledDaysMinMedicaid",2),("textAppointmentScheduledDaysMedicaid",5),("textPatientEnrollmentDaysMedicaid",20),
				("textInsBenefitEligibilityDaysMedicaid",60) })
			{
				WindowRig.Get<Control>(form,name).Text=value.ToString();
			}
		}

		///<summary>What stands beside the list for a line, with what is behind a mask.</summary>
		private static string GetBeside(FormInsVerificationList form) {
			return string.Join("|",new[] { "textSubscriberName","textSubscriberID","textInsPlanGroupName","textInsPlanGroupNumber","textInsPlanNote","textInsPlanEmployer","textCarrierName","textCarrierPhoneNumber",
				"textInsVerifyReadOnlyNote" }.Select(x => WindowRig.Get<Control>(form,x).Text).Concat(new[] { "_patientFieldBoxPatBirthdate","_patientFieldBoxSubscriberBirthdate","_patientFieldBoxSubscriberSSN" }
				.Select(x => WindowRig.Get<PatientFieldBox>(form,x).PatientFieldShown).Select(x => x==null ? "" : x.Text+"("+x.TextFull+")")));
		}

		[TestMethod]
		public void WhatStandsBesideTheList_IsTheSame_BothWays_AndAsksNothing() {
			List<string>[] arrayTexts={ new List<string>(),new List<string>() };
			for(int i=0;i<2;i++) {
				using ListWindowRig rig=MakeRig(i==1);
				InWindow(() => new FormInsVerificationList(),LOAD,form => {
					SetDays(form);
					WindowRig.Call(form,REFRESH);
					GridOD grid=WindowRig.Get<GridOD>(form,"gridMain");
					WaitUntil(() => grid.ListGridRows.Count==4,"the list");
					rig.Kit?.Server.ClearRequests();
					for(int row=0;row<4;row++) {
						grid.SetAll(false);
						grid.SetSelected(row,true);
						WindowRig.CallWith(form,"gridMain_CellClick",new ODGridClickEventArgs(0,row,MouseButtons.Left));
						arrayTexts[i].Add(GetBeside(form)+"|"+WindowRig.Get<Control>(form,"butVerifyPat").Enabled+WindowRig.Get<Control>(form,"butVerifyPlan").Enabled);
					}
					if(i==1) {
						Pump();
						Assert.AreEqual("",rig.TakeAsked());
					}
				});
			}
			CollectionAssert.AreEqual(arrayTexts[0],arrayTexts[1],"Database:\n"+string.Join("\n",arrayTexts[0])+"\nAPI:\n"+string.Join("\n",arrayTexts[1]));
			StringAssert.Contains(arrayTexts[1][0],"|IDAnna|Group 10|10|Note 10|Example Works|Verified Alpha|(555)555-0101|");
			StringAssert.Contains(arrayTexts[1][0],"(000123456)");
		}

		[TestMethod]
		public void WhatIsMasked_IsShownSo_AndAskedForByView() {
			using ListWindowRig rig=MakeRig(isApi:true);
			JsonObject jsonObjectItem=MakeItem("Anna",isPat:true,isPlan:true);
			jsonObjectItem["SubscriberSSN"]="xxxxx3456";
			jsonObjectItem["SubscriberBirthdate"]="xx/xx/xxxx";
			jsonObjectItem["Birthdate"]="";
			VerifyWorklistRow verifyWorklistRow=(VerifyWorklistRow)VerifyWorklists.Read(MakeWorklist(jsonObjectItem)).Single();
			Assert.AreEqual("",verifyWorklistRow.Birthdate.Text,"not known");
			Assert.IsFalse(verifyWorklistRow.Birthdate.IsHidden);
			PatientFieldShown patientFieldShownSsn=verifyWorklistRow.SubscriberSSN;
			Assert.AreEqual("xxx-xx-3456",patientFieldShownSsn.Text);
			Assert.AreEqual("xxxxx3456",patientFieldShownSsn.TextFull,"the mask, as it came");
			PatientFieldShown patientFieldShownBirthdate=verifyWorklistRow.SubscriberBirthdate;
			Assert.AreEqual(Patients.GetBirthdateMask(),patientFieldShownBirthdate.Text);
			List<string> listFields=new List<string>();
			rig.Kit!.Api.Serve(ApiOperations.ShowPatientField,call => {
				listFields.Add((string)call.Body["Field"]!+" "+(string)call.Body["Place"]!);
				return listFields.Count==1 ? new JsonObject { ["SSN"]="000123456" } : new JsonObject { ["Birthdate"]="1980-02-03" };
			});
			patientFieldShownSsn.View();
			patientFieldShownBirthdate.View();
			Assert.AreEqual("000123456",patientFieldShownSsn.Text,"as from the database");
			Assert.AreEqual(Patients.DOBFormatHelper(new DateTime(1980,2,3),false),patientFieldShownBirthdate.Text);
			CollectionAssert.AreEqual(new[] { "SSN InsVerificationList","Birthdate InsVerificationList" },listFields);
		}

		[TestMethod]
		public void EachList_AsksItsOwn_AndOnlyTheOneThatIsSeen() {
			using ListWindowRig rig=MakeRig(isApi:true);
			InWindow(() => new FormInsVerificationList(),LOAD,form => {
				SetDays(form);
				rig.TakeAsked();
				void See(string tabControl,string tab,string expected) {
					WindowRig.Get<OpenPmsDental.UI.TabControl>(form,tabControl).SelectedTab=WindowRig.Get<OpenPmsDental.UI.TabPage>(form,tab);
					WindowRig.Call(form,tabControl+"_Selected");//a window that is not shown doesn't raise it
					Pump(300);
					rig.TakeAsked();
					WindowRig.Call(form,REFRESH);
					Pump(300);
					Assert.AreEqual("/insverifies/Worklist?"+expected,rig.TakeAsked());
				}
				See("tabControlVerificationList","tabPastDue","PatientEnrollmentDays=30&BenefitEligibilityDays=90&PatientEnrollmentDaysMedicaid=20&BenefitEligibilityDaysMedicaid=60&PastDue=true");
				See("tabControl1","tabAssignStandard","DateFrom="+DayText(0)+"&DateTo="+DayText(7)+"&PatientEnrollmentDays=30&BenefitEligibilityDays=90&Filing=Standard&UserNum=0");
				See("tabControl1","tabAssignMedicaid","DateFromMedicaid="+DayText(2)+"&DateToMedicaid="+DayText(5)+"&PatientEnrollmentDaysMedicaid=20&BenefitEligibilityDaysMedicaid=60&Filing=Medicaid&UserNum=0");
				WindowRig.Get<Control>(form,"textPatientEnrollmentDaysMedicaid").Text="x";
				WindowRig.Call(form,REFRESH);
				Pump(300);
				Assert.AreEqual("",rig.TakeAsked(),"a box that is not valid");
			});
		}

		///<summary>Clearing the old assignments took most of the second that the window needed to open.</summary>
		[TestMethod]
		public void OldAssignments_AreClearedBehindTheWindow_AndTheListIsReadAgainOnlyWhenThereWereAny() {
			foreach(int count in new[] { 0,2 }) {
				using ListWindowRig rig=MakeRig(isApi:true);
				using System.Threading.ManualResetEventSlim holdClear=new System.Threading.ManualResetEventSlim();
				rig.Kit!.Api.Serve(ApiOperations.ClearExpiredInsVerifies,x => {
					holdClear.Wait(TimeSpan.FromSeconds(30));
					return new JsonObject { ["Count"]=count };
				});
				InWindow(() => new FormInsVerificationList(),LOAD,form => {
					SetDays(form);
					WindowRig.Call(form,"FormInsVerificationList_Shown");
					GridOD grid=WindowRig.Get<GridOD>(form,"gridMain");
					WaitUntil(() => grid.ListGridRows.Count==4,"the list, though nothing is cleared yet");
					WaitUntil(() => rig.Kit.Server.GetRequests().Any(x => x.Method=="POST"),"the call that clears them");
					string[] arrayAsked=rig.TakeAsked().Split('\n');
					Assert.AreEqual("POST /insverifies/ClearExpired",arrayAsked.Single(x => x.StartsWith("POST")));
					Assert.AreEqual(1,arrayAsked.Count(x => x.StartsWith("/insverifies/Worklist?")),string.Join("\n",arrayAsked));
					holdClear.Set();
					Pump(600);
					string asked=rig.TakeAsked();
					Assert.AreEqual(count==0 ? 0 : 1,asked.Split('\n').Count(x => x.StartsWith("/insverifies/Worklist?")),asked);
					Assert.AreEqual(4,grid.ListGridRows.Count);
				});
			}
		}

		///<summary>The question that a choice of clinics and regions makes. -1 is all, 0 no clinic.</summary>
		[TestMethod]
		public void ClinicsAndRegions_AreAskedFor_AsChosen() {
			VerifyDays verifyDays=new VerifyDays(new DateTime(2026,12,29),new DateTime(2027,1,5),30,90);
			string Ask(long[] arrayClinicNums,long[] arrayRegions) => string.Join("&",VerifyWorklists.Ask(InsVerifyListType.Standard,false,verifyDays,verifyDays,arrayClinicNums.ToList(),arrayRegions.ToList(),3,-1,
				new List<long> { 8,7 }).MakeCall().Query!.Skip(4).Select(x => x.Key+"="+x.Value));
			Assert.AreEqual("Filing=Standard&DefNum=3&CarrierNums=7,8",Ask(new long[] { -1 },new long[] { -1 }));
			Assert.AreEqual("Filing=Standard&DefNum=3&CarrierNums=7,8",Ask(new long[0],new long[] { 0 }));
			Assert.AreEqual("Filing=Standard&Regions=5,6&DefNum=3&CarrierNums=7,8",Ask(new long[] { -1 },new long[] { 6,5 }));
			Assert.AreEqual("Filing=Standard&ClinicNums=0,2&DefNum=3&CarrierNums=7,8",Ask(new long[] { 2,0 },new long[] { 5 }));
		}

		[TestMethod]
		public void TheUsersToChooseFrom_AreAllWhoMay_AndWhoeverALineIsAssignedTo() {
			using ListWindowRig rig=MakeRig(isApi:true);
			InWindow(() => new FormInsVerificationList(),LOAD,form => {
				SetDays(form);
				WindowRig.Call(form,REFRESH);
				WaitUntil(() => WindowRig.Get<GridOD>(form,"gridMain").ListGridRows.Count==4,"the list");
				OpenPmsDental.UI.ComboBox comboBox=WindowRig.Get<OpenPmsDental.UI.ComboBox>(form,"comboVerifyUser");
				List<string> listNames=Enumerable.Range(0,comboBox.Items.Count).Select(x => comboBox.Items.GetTextShowingAt(x)).ToList();
				CollectionAssert.AreEqual(new[] { "All Users","Unassigned" },listNames.Take(2).ToArray());
				CollectionAssert.IsSubsetOf(new[] { "Verifier","Mover","Leaver (hidden)" },listNames);
				Assert.AreEqual(listNames.Count,listNames.Distinct().Count());
				rig.TakeAsked();
				comboBox.SelectedIndex=listNames.IndexOf("Leaver (hidden)");
				WindowRig.Call(form,"comboVerifyUser_SelectionChangeCommitted");
				Pump(300);
				StringAssert.EndsWith(rig.TakeAsked(),"&UserNum="+_userNumHidden);
				Assert.AreEqual(listNames.IndexOf("Leaver (hidden)"),comboBox.SelectedIndex);
			});
		}

		///<summary>One call assigns the line, and the list comes with it, with the same line chosen; after a refusal it is read again.</summary>
		[TestMethod]
		public void ALineAssigned_IsOneCall_AndBringsTheList() {
			using ListWindowRig rig=MakeRig(isApi:true);
			InsVerify insVerify=_dictCovered["Ada"].InsVerifyPat;
			bool isRefused=false;
			rig.Kit!.Api.Serve(ApiOperations.AssignInsVerifies,call => {
				if(isRefused) {
					throw new FakeSetupListsApi.Refusal(409,"by_someone_else","Somebody else was faster.");
				}
				insVerify.UserNum=(long)call.Body["UserNum"]!;
				rig.Practice.Change();
				return new JsonObject { ["Count"]=1 };
			});
			List<string> listSaid=new List<string>();
			InsuranceL.ActionShowOverride=listSaid.Add;
			try {
				InWindow(() => new FormInsVerificationList(),LOAD,form => {
					SetDays(form);
					WindowRig.Call(form,REFRESH);
					GridOD grid=WindowRig.Get<GridOD>(form,"gridMain");
					WaitUntil(() => grid.ListGridRows.Count==4,"the list");
					grid.SetSelected(1,true);
					WindowRig.CallWith(form,"gridMain_CellClick",new ODGridClickEventArgs(0,1,MouseButtons.Left));
					rig.TakeAsked();
					using ToolStripMenuItem toolStripMenuItem=new ToolStripMenuItem { Tag=Userods.GetFirstOrDefault(x => x.UserNum==_userNumVerifier) };
					void Press() => form.GetType().GetMethod("menuItemAssignUserDropDown_Click",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic)!
						.Invoke(form,new object[] { toolStripMenuItem,EventArgs.Empty });
					Press();
					WaitUntil(() => GetRows(grid)[1].EndsWith("|Verifier"),"the new user");
					Pump(300);
					Assert.AreEqual("POST /insverifies/Assign",rig.TakeAsked());
					CollectionAssert.AreEqual(new[] { 1 },grid.SelectedIndices);
					Assert.AreEqual(insVerify.InsVerifyNum,WindowRig.Get<InsVerifyGridObject>(form,"_insVerifyGridObjectRowSelected").InsVerifyPat.InsVerifyNum);
					isRefused=true;
					Press();
					Pump(300);
					Assert.AreEqual(1,listSaid.Count);
					Assert.AreEqual(2,rig.TakeAsked().Split('\n').Length,"the save and the list");
					Assert.AreEqual(4,grid.ListGridRows.Count);
				});
			}
			finally {
				InsuranceL.ActionShowOverride=null;
				insVerify.UserNum=0;
			}
		}

		[TestMethod]
		public void WithoutAnAnswer_NothingIsChosen_AndTheListComesByItself() {
			using ListWindowRig rig=MakeRig(isApi:true);
			InWindow(() => new FormInsVerificationList(),LOAD,form => {
				SetDays(form);
				WindowRig.Call(form,REFRESH);
				GridOD grid=WindowRig.Get<GridOD>(form,"gridMain");
				WaitUntil(() => grid.ListGridRows.Count==4,"the list");
				grid.SetSelected(0,true);
				WindowRig.CallWith(form,"gridMain_CellClick",new ODGridClickEventArgs(0,0,MouseButtons.Left));
				Assert.AreNotEqual("",WindowRig.Get<Control>(form,"textSubscriberName").Text);
				rig.Practice.IsDown=true;
				WindowRig.Call(form,REFRESH);
				WaitUntil(() => grid.ListGridRows.Count==0,"the lines away");
				Assert.AreEqual("",WindowRig.Get<Control>(form,"textSubscriberName").Text);
				rig.Practice.IsDown=false;
				WaitUntil(() => grid.ListGridRows.Count==4,"the list by itself");
				Assert.AreNotEqual("",WindowRig.Get<Control>(form,"textSubscriberName").Text,"the same line is chosen again");
			});
		}
	}
}
