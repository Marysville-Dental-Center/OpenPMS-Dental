// READS-CLINICAL (docs/port-notes/READS-CLINICAL.md, section 10): the patient dashboard in the real panel, over a scratch database and the stand-in of the API: it looks the same read from either, one answer
// fills it, only events of the parts that its layout has make it ask again, and what cannot be read is told. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text.Json.Nodes;
using System.Threading;
using System.Windows.Forms;
using BPROCTests;
using CodeBase;
using GroupNoteTests;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.PatientsArea;
using OpenPmsDentalBusiness.Api.Rows;
using B=OpenPmsDentalBusiness;
using Crud=OpenPmsDentalBusiness.Crud;

namespace OpenPmsApi.Tests {
	///<summary>getPatientDashboard's stand-in.</summary>
	internal sealed class DashboardPractice:ScreenPractice {
		public Func<long,Dictionary<string,string>,JsonObject?> FuncMake=(patNum,dictQuery) => null;

		public DashboardPractice(FakeApiServer fakeApiServer):base(fakeApiServer) {
		}

		protected override bool IsOfScreen(string path) {
			return path.EndsWith("/Dashboard");
		}

		protected override JsonObject? Make(string path,Dictionary<string,string> dictQuery,JsonObject? jsonObjectSaved) {
			return FuncMake(long.Parse(path.Split('/')[^2]),dictQuery);
		}
	}

	[TestClass]
	public class DashboardWindowTests {
		private static readonly string _dbName=ScratchDb.NewName();
		private static string? _skipReason;
		private static B.Patient _patient=null!;
		private static B.Patient _patientOther=null!;
		private static B.SheetDef _sheetDefAll=null!;
		private static B.SheetDef _sheetDefTeeth=null!;
		///<summary>By layout and patient, made before a test asks: the server's threads have no database.</summary>
		private static readonly Dictionary<(long sheetDefNum,long patNum),JsonObject> _dictAnswers=new Dictionary<(long,long),JsonObject>();

		#region The practice
		private static B.SheetDef AddLayout(string description,params B.SheetFieldDef[] arraySheetFieldDefs) {
			B.SheetDef sheetDef=new B.SheetDef { SheetFieldDefs=new List<B.SheetFieldDef>(),SheetType=B.SheetTypeEnum.PatientDashboardWidget,Description=description,Width=600,Height=700,FontName="Arial",FontSize=8,IsNew=true };
			sheetDef.SheetFieldDefs.AddRange(arraySheetFieldDefs);
			B.SheetDefs.InsertOrUpdate(sheetDef);
			return sheetDef;
		}

		private static B.Patient AddPatient(string fName) {
			B.Patient patient=new B.Patient { LName="Sampleton",FName=fName,PatStatus=B.PatientStatus.Patient,Birthdate=new DateTime(1985,6,7),HmPhone="555-0111" };
			patient.PatNum=Crud.PatientCrud.Insert(patient);
			patient.Guarantor=patient.PatNum;
			Crud.PatientCrud.Update(patient);
			return B.Patients.GetPat(patient.PatNum);
		}

		[ClassInitialize]
		public static void ClassInitialize(TestContext testContext) {
			_skipReason=ScratchDb.GetSkipReason();
			if(_skipReason!=null) {
				return;
			}
			if(!B.Prefs.DictIsNull()) {
				B.Prefs.ClearCache();
			}
			ScratchDb.Create(_dbName);
			B.Prefs.UpdateBoolNoCache(B.PrefName.EasyNoClinics,true);
			B.Cache.Refresh(B.InvalidType.AllLocal);
			_patient=AddPatient("Dora");
			_patientOther=AddPatient("Eli");
			_sheetDefAll=AddLayout("Sample dashboard",B.SheetFieldDef.NewStaticText("[nameFL], [HmPhone]",8,"Arial",false,0,0,300,20),B.SheetFieldDef.NewGrid(DashApptGrid.SheetFieldName,0,100,500,200),
				B.SheetFieldDef.NewSpecial(B.DashboardFacts.INDIVIDUAL_INSURANCE,0,300,193,160));
			_sheetDefTeeth=AddLayout("Sample teeth",B.SheetFieldDef.NewSpecial(B.DashboardFacts.TOOTH_CHART,0,0,410,307));
			long userGroupNum=Crud.UserGroupCrud.Insert(new B.UserGroup { Description="Sample group" });
			Crud.GroupPermissionCrud.Insert(new B.GroupPermission { UserGroupNum=userGroupNum,PermType=B.EnumPermType.DashboardWidget });
			long userNum=Crud.UserodCrud.Insert(new B.Userod { UserName="Sample user",Password="" });
			Crud.UserGroupAttachCrud.Insert(new B.UserGroupAttach { UserNum=userNum,UserGroupNum=userGroupNum });
			long carrierNum=Crud.CarrierCrud.Insert(new B.Carrier { CarrierName="Sample Carrier" });
			long planNum=Crud.InsPlanCrud.Insert(new B.InsPlan { CarrierNum=carrierNum,PlanType="" });
			long insSubNum=Crud.InsSubCrud.Insert(new B.InsSub { PlanNum=planNum,Subscriber=_patient.PatNum,SubscriberID="S1" });
			Crud.PatPlanCrud.Insert(new B.PatPlan { PatNum=_patient.PatNum,InsSubNum=insSubNum,Ordinal=1 });
			Crud.BenefitCrud.Insert(new B.Benefit { PlanNum=planNum,BenefitType=B.InsBenefitType.Limitations,MonetaryAmt=1000,Percent=-1,TimePeriod=B.BenefitTimePeriod.CalendarYear,
				CoverageLevel=B.BenefitCoverageLevel.Individual });
			void AddAppt(DateTime dateTime,B.ApptStatus apptStatus,string note) => Crud.AppointmentCrud.Insert(new B.Appointment { PatNum=_patient.PatNum,AptDateTime=dateTime,AptStatus=apptStatus,Note=note,Pattern="//XX//",
				ProcDescript=note,ProcsColored="",ProvBarText="",PatternSecondary="" });
			AddAppt(DateTime.Today.AddDays(5).AddHours(9),B.ApptStatus.Scheduled,"Next");
			AddAppt(DateTime.Today.AddDays(-50).AddHours(9),B.ApptStatus.Complete,"Before");
			AddAppt(new DateTime(1900,1,1),B.ApptStatus.Planned,"Planned");
			AddAppt(DateTime.MinValue,B.ApptStatus.UnschedList,"Never had a date");
			B.Cache.Refresh(B.InvalidType.AllLocal);
			PracticeClock.FuncGetPracticeTimeOverride=() => new ApiPracticeTime(TimeZoneInfo.Local,true);
			try {
				foreach(B.SheetDef sheetDef in new[] { _sheetDefAll,_sheetDefTeeth }) {
					foreach(B.Patient patient in new[] { _patient,_patientOther }) {
						_dictAnswers[(sheetDef.SheetDefNum,patient.PatNum)]=MakeAnswer(patient,B.SheetDefs.GetSheetDef(sheetDef.SheetDefNum));
					}
				}
			}
			finally {
				PracticeClock.FuncGetPracticeTimeOverride=null;
			}
		}

		[ClassCleanup]
		public static void ClassCleanup() {
			if(_skipReason==null) {
				ScratchDb.Drop(_dbName);
			}
			B.Prefs.ClearCache();//the other tests of this assembly have no database
			B.Security.CurUser=null;
		}

		[TestInitialize]
		public void TestInitialize() {
			if(_skipReason!=null) {
				Assert.Inconclusive(_skipReason);
			}
		}
		#endregion The practice

		#region The answer
		///<summary>As the API answers for the layout: made of what the database has.</summary>
		private static JsonObject MakeAnswer(B.Patient patient,B.SheetDef sheetDef) {
			B.DashboardFacts dashboardFacts=B.DashboardFacts.Read(patient,sheetDef);
			JsonArray jsonArrayParts=new JsonArray();
			JsonObject jsonObject=new JsonObject { ["PatNum"]=patient.PatNum,["PatStatus"]=patient.PatStatus.ToString(),["PriProv"]=null,["SheetDefNum"]=sheetDef.SheetDefNum,["Parts"]=jsonArrayParts,
				["Covers"]=new JsonObject { ["PatNums"]=new JsonArray(patient.PatNum) } };
			void Add(string part,JsonNode jsonNode) {
				jsonArrayParts.Add(part);
				jsonObject[part]=jsonNode;
			}
			if(sheetDef.SheetDefNum==_sheetDefTeeth.SheetDefNum) {
				Add("ToothChart",new JsonObject { ["Procedures"]=new JsonArray(),["ToothInitials"]=new JsonArray(),["OrthoHardwares"]=new JsonArray() });
				jsonObject["HasActivePlan"]=false;
				jsonObject["ProvNumsToday"]=new JsonArray();
				return jsonObject;
			}
			Add("Texts",ScreenPractice.ToArray(dashboardFacts.MakeSheet(sheetDef).SheetFields.Where(x => x.FieldType==B.SheetFieldType.StaticText)
				.Select(x => new JsonObject { ["SheetFieldDefNum"]=x.SheetFieldDefNum,["FieldValue"]=x.FieldValue })));
			Add("Appointments",ScreenPractice.ToArray(dashboardFacts.ListApptOthers.Select(x => {
				JsonObject jsonObjectAppointment=ApiRowValues.ToJson(ApiRowTables.Get<B.Appointment>(),B.Appointments.GetOneApt(x.AptNum));
				jsonObjectAppointment["ItemOrderPlanned"]=0;
				return jsonObjectAppointment;
			})));
			Add("Coverages",ScreenPractice.ToArray(dashboardFacts.ListCoverages.Select(x => ScreenPractice.ToNode(new PatPlanBenefitsLeft { PatPlanNum=x.PatPlanNum,AnnualMax=(decimal?)x.AnnualMax,
				Deductible=(decimal?)x.Deductible,DeductibleRemaining=(decimal?)x.DeductibleRemaining,FamilyAnnualMax=(decimal?)x.FamilyAnnualMax,FamilyDeductible=(decimal?)x.FamilyDeductible,InsUsed=(decimal)x.Used,
				PendingInsEst=(decimal)x.Pending,Remaining=(decimal?)x.Remaining }))));
			return jsonObject;
		}

		private static JsonObject? GetAnswer(long patNum,Dictionary<string,string> dictQuery) {
			return _dictAnswers.TryGetValue((long.Parse(dictQuery["SheetDefNum"]),patNum),out JsonObject? jsonObject) ? jsonObject.DeepClone().AsObject() : null;
		}
		#endregion The answer

		#region The rig
		private sealed class Rig:IDisposable {
			public readonly AreaKit? Kit;
			public readonly DashboardPractice Practice=null!;
			public readonly UserControlDashboard Dashboard;
			private readonly ApiEventStream? _apiEventStream;
			private readonly Form _form=new Form { Width=700,Height=800 };

			public Rig(bool isApi,B.SheetDef sheetDef,long patNum) {
				ScratchDb.Connect(_dbName);
				if(isApi) {
					Kit=new AreaKit(ApiArea.Patients);
					Practice=new DashboardPractice(Kit.Server) { FuncMake=GetAnswer };
					_apiEventStream=new ApiEventStream((x,y) => throw new InvalidOperationException(),TimeProvider.System,isPosition:true,_ => { });
					_apiEventStream.History.NotePosition(new ApiEventPosition("s1",Practice.Num,DateTimeOffset.Now),out _);
					ApiScreenSurroundings.FuncGetStreamOverride=_ => System.Threading.Tasks.Task.FromResult(_apiEventStream);
					PracticeClock.FuncGetPracticeTimeOverride=() => new ApiPracticeTime(TimeZoneInfo.Local,true);
					ApiRouting.FuncIsReadRoutedOverride=x => x==ApiArea.Patients;
				}
				B.Security.CurUser=B.Userods.GetFirstOrDefault(x => x.UserName=="Sample user");
				FormOpenDental.PatNumCur=patNum;
				Dashboard=new UserControlDashboard { Width=650,Height=750 };
				_form.Controls.Add(Dashboard);
				Assert.AreNotEqual(IntPtr.Zero,_form.Handle);
				Assert.AreNotEqual(IntPtr.Zero,Dashboard.Handle);
				Dashboard.Initialize(sheetDef,() => { },() => { });
			}

			public UserControlDashboardWidget Widget => Dashboard.ListOpenWidgets.Single();
			public long PatNumShown => WindowRig.Get<long>(Widget,"_patNumShown");
			public string Notice => WindowRig.Get<Label>(Widget,"_labelNotice").Text;

			public void Happens(string type,long patNum) {
				ApiEvent apiEvent=new ApiEvent { EventNum=Practice.Change(),Type=type,PatNum=patNum };
				if(_apiEventStream!.History.Add(apiEvent,out _)) {
					WindowRig.Get<List<IApiEventFollower>>(_apiEventStream,"_listFollowers").ToList().ForEach(x => x.Hear(new ApiEventNews(ApiEventNewsKind.Event,apiEvent,"s1")));
				}
			}

			///<summary>Waits until the patient is shown.</summary>
			public void WaitFor(long patNum) {
				WaitUntil(() => PatNumShown==patNum,"the dashboard of PatNum "+patNum,() => "Notice: "+Notice+"\nAsked: "+string.Join(", ",Kit?.Server.GetRequests().Select(x => x.PathAndQuery+" "+x.StatusAnswer)??new string[0])
					+"\n"+string.Join("\n",Kit?.ListLog??new List<string>()));
			}

			public int CountAsked => Kit!.Server.GetRequests().Count(x => x.PathAndQuery.Contains("/Dashboard?"));

			///<summary>What the boxes show.</summary>
			public string Describe() {
				List<string> listLines=new List<string>();
				foreach(Control control in Widget.Controls.Cast<Control>().OrderBy(x => x.Name,StringComparer.Ordinal)) {
					if(control is DashLabel) {
						listLines.Add(control.Text);
					}
					else if(control is DashApptGrid) {
						listLines.AddRange(WindowRig.Get<GridOD>(control,"gridMain").ListGridRows.Select(x => string.Join("|",x.Cells.Select(y => y.Text))));
					}
					else if(control is DashIndividualInsurance dashIndividualInsurance) {
						listLines.Add(dashIndividualInsurance.GetPriUsed()+" "+dashIndividualInsurance.GetPriRem());
					}
				}
				return string.Join("\n",listLines);
			}

			public void Dispose() {
				Dashboard.CloseDashboard(isLoggingOff:true);
				Pump(100);
				_form.Dispose();
				FormOpenDental.PatNumCur=0;
				ApiScreenSurroundings.FuncGetStreamOverride=null;
				PracticeClock.FuncGetPracticeTimeOverride=null;
				ApiRouting.FuncIsReadRoutedOverride=null;
				_apiEventStream?.Dispose();
				Kit?.Dispose();
			}
		}

		private static void WaitUntil(Func<bool> func,string what,Func<string>? funcDescribe=null) {
			DateTime dateTimeEnd=DateTime.Now.AddSeconds(30);
			while(!func()) {
				Assert.IsTrue(DateTime.Now<dateTimeEnd,"Did not happen: "+what+(DateTime.Now<dateTimeEnd ? "" : "\n"+funcDescribe?.Invoke()));
				Application.DoEvents();
				Thread.Sleep(5);
			}
		}

		private static void Pump(int ms=400) {
			DateTime dateTimeEnd=DateTime.Now.AddMilliseconds(ms);
			while(DateTime.Now<dateTimeEnd) {
				Application.DoEvents();
				Thread.Sleep(5);
			}
		}

		///<summary>A control's own visibility, without that of the window, which these tests do not show.</summary>
		private static bool IsShown(Control control) {
			return (bool)typeof(Control).GetMethod("GetState",BindingFlags.Instance|BindingFlags.NonPublic)!.Invoke(control,
				new[] { Enum.ToObject(typeof(Control).Assembly.GetType("System.Windows.Forms.Control+States")!,2) })!;
		}
		#endregion The rig

		[TestMethod]
		public void ItLooksTheSame_ReadFromEither_AndIsOneQuestion() {
			WindowRig.Run(() => {
				string shownDirect;
				using(Rig rig=new Rig(false,_sheetDefAll,_patient.PatNum)) {
					rig.WaitFor(_patient.PatNum);
					shownDirect=rig.Describe();
				}
				StringAssert.Contains(shownDirect,"Dora Sampleton, 555-0111");
				StringAssert.Contains(shownDirect,"Next");
				StringAssert.Contains(shownDirect,"Planned");
				StringAssert.Contains(shownDirect,"0.00 1000.00");
				Assert.IsFalse(shownDirect.Contains("Never had a date"),"The API leaves these out too.");
				using(Rig rig=new Rig(true,_sheetDefAll,_patient.PatNum)) {
					rig.WaitFor(_patient.PatNum);
					Assert.AreEqual(shownDirect,rig.Describe());
					Assert.AreEqual(1,rig.CountAsked);
					ODEvent.Fire(ODEventType.ModuleSelected,_patient);//a module was opened beside it
					Pump();
					Assert.AreEqual(1,rig.CountAsked);
					FormOpenDental.PatNumCur=_patientOther.PatNum;
					rig.WaitFor(_patientOther.PatNum);
					StringAssert.Contains(rig.Describe(),"Eli Sampleton");
					Assert.IsFalse(rig.Describe().Contains("Next"));
					Assert.AreEqual(2,rig.CountAsked);
					FormOpenDental.PatNumCur=0;
					rig.WaitFor(0);
					Assert.IsFalse(rig.Describe().Contains("Eli"));
					Assert.AreEqual(2,rig.CountAsked);
				}
			});
		}

		///<summary>The layout decides what counts: a claim's payment is nothing to a tooth chart, and a missing tooth is nothing to texts, appointments and insurance.</summary>
		[TestMethod]
		public void OnlyEventsOfItsParts_MakeItAskAgain() {
			WindowRig.Run(() => {
				using(Rig rig=new Rig(true,_sheetDefTeeth,_patient.PatNum)) {
					rig.WaitFor(_patient.PatNum);
					foreach(string type in new[] { "claim.updated","claimproc.updated","popup.created","document.created","benefit.updated" }) {
						rig.Happens(type,_patient.PatNum);
					}
					rig.Happens("toothinitial.created",_patientOther.PatNum);
					Pump(1500);
					Assert.AreEqual(1,rig.CountAsked,"Nothing of it is in a tooth chart.");
					rig.Happens("toothinitial.created",_patient.PatNum);
					WaitUntil(() => rig.CountAsked==2,"the question after a missing tooth");
				}
				using(Rig rig=new Rig(true,_sheetDefAll,_patient.PatNum)) {
					rig.WaitFor(_patient.PatNum);
					rig.Happens("toothinitial.created",_patient.PatNum);
					rig.Happens("document.created",_patient.PatNum);
					Pump(1500);
					Assert.AreEqual(1,rig.CountAsked);
					rig.Happens("claimproc.updated",_patient.PatNum);
					WaitUntil(() => rig.CountAsked==2,"the question after a payment of a claim");
				}
			});
		}

		[TestMethod]
		public void WhatCannotBeRead_IsTold_AndTheOtherPatientGoes() {
			WindowRig.Run(() => {
				using Rig rig=new Rig(true,_sheetDefAll,_patient.PatNum);
				rig.WaitFor(_patient.PatNum);
				DashLabel dashLabel=rig.Widget.Controls.OfType<DashLabel>().Single();
				Assert.IsTrue(IsShown(dashLabel));
				rig.Practice.FuncMake=(patNum,dictQuery) => {
					JsonObject jsonObject=GetAnswer(patNum,dictQuery)!;
					jsonObject.Remove("Coverages");//Parts names it
					return jsonObject;
				};
				FormOpenDental.PatNumCur=_patientOther.PatNum;
				WaitUntil(() => rig.Notice.StartsWith("The dashboard cannot be shown now."),"the line");
				Assert.IsFalse(IsShown(dashLabel));
				rig.Practice.FuncMake=GetAnswer;
				rig.Practice.CodeRefusal="patient_archived";
				WindowRig.CallThis(rig.Dashboard,"Reads_Ask",true);
				WaitUntil(() => rig.PatNumShown==0 && rig.Notice=="","the empty dashboard");
				Assert.AreEqual(1,rig.Dashboard.ListOpenWidgets.Count);
				rig.Practice.CodeRefusal="not_granted";
				FormOpenDental.PatNumCur=_patient.PatNum;
				WaitUntil(() => rig.Dashboard.ListOpenWidgets.Count==0,"the closed dashboard");
			});
		}

		///<summary>At sign-in: the user's dashboard is forgotten when it cannot be made, and not when the server was away for a moment.</summary>
		[TestMethod]
		public void AFailureOfTheServer_DoesNotCloseTheDashboardForGood() {
			ApiException apiException=new ApiUnavailableException("getPatientDashboard","The OpenPMS API cannot be reached.");
			Assert.IsFalse(DashboardReads.IsToStayClosed(apiException));
			Assert.IsFalse(DashboardReads.IsToStayClosed(new Exception("On the window's thread",apiException)));
			Assert.IsTrue(DashboardReads.IsToStayClosed(new NullReferenceException()));
		}

		[TestMethod]
		public void AnAnswerThatIsNotWhole_IsRefused() {
			JsonObject Make() {
				return JsonNode.Parse("{\"PatNum\":5,\"PatStatus\":\"Patient\",\"PriProv\":null,\"SheetDefNum\":8,\"Parts\":[],\"Covers\":{\"PatNums\":[5]}}")!.AsObject();
			}
			DashboardQuestion dashboardQuestion=new DashboardQuestion(5,8,0);
			Assert.AreEqual(5,DashboardReads.Read(dashboardQuestion,Make()).Patient!.PatNum);
			foreach(string part in new[] { "Texts","Pictures","Appointments","ToothChart","Coverages" }) {
				JsonObject jsonObject=Make();
				jsonObject["Parts"]=new JsonArray(part);
				Assert.AreEqual("invalid_answer",Assert.ThrowsExactly<ApiException>(() => DashboardReads.Read(dashboardQuestion,jsonObject)).Code,part);
			}
			JsonObject jsonObjectNoParts=Make();
			jsonObjectNoParts.Remove("Parts");
			Assert.ThrowsExactly<ApiException>(() => DashboardReads.Read(dashboardQuestion,jsonObjectNoParts));
			Assert.ThrowsExactly<ApiException>(() => DashboardReads.Read(new DashboardQuestion(6,8,0),Make()),"Another patient's.");
		}
	}
}
