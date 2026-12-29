// READS-ACCOUNTPAY (docs/port-notes/READS-ACCOUNTPAY.md): the Recurring Charges History, read from a scratch database and from the stand-in of the OpenPMS API over the same rows, in pages: the same texts and
// the same picture; the filters, a refresh and what is gone. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json.Nodes;
using System.Windows.Forms;
using BPROCTests;
using GroupNoteTests;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Ledger;
using OpenPmsDentalBusiness.Api.Rows;
using OpenPmsDentalBusiness.Api.Workflow;
using B=OpenPmsDentalBusiness;
using Crud=OpenPmsDentalBusiness.Crud;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class RecurringHistoryReadTests {
		private const long PATNUM_GONE=990001;
		private const long PAYNUM_GONE=990002;
		private static readonly string _dbName=ScratchDb.NewName();
		private static string? _skipReason;
		private static string _folderTemp="";
		private static long _chargeNumPending;

		#region The practice
		[ClassInitialize]
		public static void ClassInitialize(TestContext testContext) {
			_skipReason=ScratchDb.GetSkipReason();
			if(_skipReason!=null) {
				return;
			}
			if(!B.Prefs.DictIsNull()) {
				B.Prefs.ClearCache();//the tests without a database may have filled it with a few values
			}
			_folderTemp=Directory.CreateTempSubdirectory("OpmsRecurring").FullName;
			B.LocalWindowSizes.PathOverride=Path.Combine(_folderTemp,"WindowSizes.txt");//not this computer's own
			ScratchDb.Create(_dbName);
			B.Cache.Refresh(B.InvalidType.AllLocal);
			Fill();
		}

		[ClassCleanup]
		public static void ClassCleanup() {
			PracticeClock.FuncGetPracticeTimeOverride=null;
			if(_skipReason==null) {
				ScratchDb.Drop(_dbName);
				B.LocalWindowSizes.PathOverride=null;
				Directory.Delete(_folderTemp,recursive:true);
			}
			B.Prefs.ClearCache();//the other tests of this assembly have no database
			B.Security.CurUser=null;
		}

		[TestInitialize]
		public void TestInitialize() {
			if(_skipReason!=null) {
				Assert.Inconclusive(_skipReason);
			}
			ClaimWindowRig.UsePracticeTime();
		}

		private static long AddPatient(string fName,string middleI) {
			return Crud.PatientCrud.Insert(new B.Patient { LName="Sampleton",FName=fName,MiddleI=middleI,PatStatus=B.PatientStatus.Patient,PriProv=B.Providers.GetFirstOrDefault(x => !x.IsHidden).ProvNum });
		}

		private static long AddCharge(long patNum,int daysAgo,B.RecurringChargeStatus recurringChargeStatus,double amount,long userNum=0,long payNum=0,string errorMsg="") {
			return Crud.RecurringChargeCrud.Insert(new B.RecurringCharge { PatNum=patNum,DateTimeCharge=DateTime.Today.AddDays(-daysAgo).AddHours(9),ChargeStatus=recurringChargeStatus,FamBal=amount*2,PayPlanDue=1.25,
				TotalDue=amount*2+1.25,RepeatAmt=amount,ChargeAmt=amount,UserNum=userNum,PayNum=payNum,CreditCardNum=1,ErrorMsg=errorMsg });
		}

		private static void Fill() {
			long patNumBen=AddPatient("Ben","Q");
			long patNumCara=AddPatient("Cara","");
			long userNum=B.Userods.GetFirstOrDefault(x => !x.IsHidden).UserNum;
			long payNum=Crud.PaymentCrud.Insert(new B.Payment { PatNum=patNumBen,PayDate=DateTime.Today.AddDays(-9),PayAmt=50,DateEntry=DateTime.Today });
			AddCharge(patNumBen,9,B.RecurringChargeStatus.ChargeSuccessful,50,userNum,payNum);
			AddCharge(patNumCara,8,B.RecurringChargeStatus.ChargeDeclined,60.5,errorMsg:"Sample: declined");
			AddCharge(PATNUM_GONE,7,B.RecurringChargeStatus.ChargeSuccessful,61,payNum:PAYNUM_GONE);
			AddCharge(patNumBen,6,B.RecurringChargeStatus.ChargeFailed,62,errorMsg:"Sample: no answer");
			_chargeNumPending=AddCharge(patNumCara,5,B.RecurringChargeStatus.NotYetCharged,63,userNum);
			AddCharge(patNumBen,70,B.RecurringChargeStatus.ChargeSuccessful,64);
		}
		#endregion The practice

		#region The stand-in
		///<summary>listRecurringChargeHistory over the rows that the database had when it was told last, two to a page.</summary>
		private sealed class HistoryPractice:ScreenPractice {
			private const int ROWS_PAGE=2;
			private readonly object _lockFacts=new object();
			///<summary>Its own questions to the database, when it is made.</summary>
			public static readonly string[] Commands={ "SELECT * FROM recurringcharge ORDER BY DateTimeCharge,RecurringChargeNum","SELECT * FROM patient ORDER BY PatNum","SELECT * FROM payment" };
			private readonly List<B.RecurringCharge> _listRecurringCharges;
			private readonly List<B.Patient> _listPatients;
			private readonly HashSet<long> _hashSetPayNums;
			public volatile string PartMissing="";

			public HistoryPractice(FakeApiServer fakeApiServer):base(fakeApiServer) {
				_listRecurringCharges=Crud.RecurringChargeCrud.SelectMany(Commands[0]);
				_listPatients=Crud.PatientCrud.SelectMany(Commands[1]);
				_hashSetPayNums=Crud.PaymentCrud.SelectMany(Commands[2]).Select(x => x.PayNum).ToHashSet();
			}

			public void Delete(long recurringChargeNum) {
				lock(_lockFacts) {
					_listRecurringCharges.RemoveAll(x => x.RecurringChargeNum==recurringChargeNum);
				}
				Change();
			}

			protected override bool IsOfScreen(string path) {
				return path=="/api/v1/workflow/billingcharges/RecurringChargeHistory";
			}

			protected override JsonObject? Make(string path,Dictionary<string,string> dictQuery,JsonObject? jsonObjectSaved) {
				DateTime GetDay(string name) => DateTime.ParseExact(dictQuery[name],"yyyy-MM-dd",CultureInfo.InvariantCulture);
				int offset=dictQuery.TryGetValue("Offset",out string? text) ? int.Parse(text,CultureInfo.InvariantCulture) : 0;
				List<B.RecurringCharge> listAll;
				lock(_lockFacts) {
					listAll=_listRecurringCharges.FindAll(x => x.DateTimeCharge>=GetDay("DateFrom") && x.DateTimeCharge<GetDay("DateTo").AddDays(1));
				}
				List<B.RecurringCharge> listPage=listAll.Skip(offset).Take(ROWS_PAGE).ToList();
				JsonObject jsonObject=new JsonObject { ["Items"]=ToArray(listPage.Select(MakeRow)),["Count"]=listAll.Count,["Offset"]=offset,
					["Next"]=offset+listPage.Count<listAll.Count ? path+"?Offset="+(offset+listPage.Count) : null,["ServerDateTime"]=DateTimeOffset.Now,
					["Covers"]=new JsonObject { ["PatNums"]=new JsonArray(listPage.Select(x => (JsonNode)x.PatNum).ToArray()) } };
				if(PartMissing!="") {
					jsonObject.Remove(PartMissing);
				}
				return jsonObject;
			}

			private JsonObject MakeRow(B.RecurringCharge recurringCharge) {
				B.Patient? patient=_listPatients.Find(x => x.PatNum==recurringCharge.PatNum);
				return ToNode(new WorkflowRecurringChargeHistoryRow { RecurringChargeNum=recurringCharge.RecurringChargeNum,CreditCardNum=recurringCharge.CreditCardNum,PatNum=recurringCharge.PatNum,
					PatientName=patient==null ? null : new WorkflowPatientName { LName=patient.LName,FName=patient.FName,MiddleI=patient.MiddleI,Preferred=patient.Preferred },ClinicNum=recurringCharge.ClinicNum,
					DateTimeCharge=new DateTimeOffset(recurringCharge.DateTimeCharge),ChargeStatus=recurringCharge.ChargeStatus.ToString(),InDoubt=false,UserNum=recurringCharge.UserNum==0 ? (long?)null : recurringCharge.UserNum,
					FamBal=(decimal)recurringCharge.FamBal,PayPlanDue=(decimal)recurringCharge.PayPlanDue,TotalDue=(decimal)recurringCharge.TotalDue,RepeatAmt=(decimal)recurringCharge.RepeatAmt,
					ChargeAmt=(decimal)recurringCharge.ChargeAmt,PayNum=recurringCharge.PayNum==0 ? (long?)null : recurringCharge.PayNum,PaymentExists=_hashSetPayNums.Contains(recurringCharge.PayNum),ErrorMsg=recurringCharge.ErrorMsg });
			}
		}

		private sealed class Rig:ClaimWindowRig {
			public HistoryPractice? Practice;

			public Rig(bool isApi):base(_dbName,isApi) {
				if(isApi) {
					Route(x => Practice=new HistoryPractice(x));
					ApiRouting.FuncIsReadRoutedOverride=x => x==ApiArea.Ledger;
				}
				SignIn();
				ShowAway(new FormRecurringChargesHistory());
			}

			public GridOD Grid => WindowRig.Get<GridOD>(WindowShown!,"gridMain");
			public ApiListWindow<RecurringChargeHistoryData> List => WindowRig.Get<ApiListWindow<RecurringChargeHistoryData>>(WindowShown!,"_apiListWindow");

			public void WaitFilled() {
				if(IsApi) {
					WaitUntil(() => List.Shown!=null,"the list");
				}
				Pump(100);
			}

			public List<string> GetNames() {
				return Grid.ListGridRows.Select(x => x.Cells[1].Text).ToList();
			}
		}
		#endregion The stand-in

		private static void AssertSame(Action<Rig> action,string what,int countRows) {
			List<(string text,Bitmap bitmap)> listShown=new List<(string,Bitmap)>();
			foreach(bool isApi in new[] { false,true }) {
				using Rig rig=new Rig(isApi);
				rig.WaitFilled();
				action(rig);
				rig.WaitFilled();
				Assert.AreEqual(countRows,rig.Grid.ListGridRows.Count,what+(isApi ? ", API" : ", database"));
				rig.Draw().Dispose();//the first picture of a process can differ from its own second one
				listShown.Add((rig.GetText(),rig.Draw()));
			}
			Assert.AreEqual(listShown[0].text,listShown[1].text,what);
			Assert.AreEqual("",ClaimWindowRig.Compare(listShown[0].bitmap,listShown[1].bitmap),what);
			listShown.ForEach(x => x.bitmap.Dispose());
		}

		private static void SetFilter(Rig rig,string name,int index) {
			OpenPmsDental.UI.ComboBox comboBox=WindowRig.Get<OpenPmsDental.UI.ComboBox>(rig.WindowShown!,name);
			if(name=="comboStatuses") {
				comboBox.SetAll(false);
				comboBox.SetSelected(index,true);
			}
			else {
				comboBox.SelectedIndex=index;
			}
			WindowRig.CallWith(rig.WindowShown!,"FilterChanged",EventArgs.Empty);
		}

		[TestMethod]
		[Timeout(300000)]
		public void TheHistory_LooksTheSame() {
			WindowRig.Run(() => {
				AssertSame(_ => { },"as it opens",5);
				AssertSame(x => SetFilter(x,"comboAutomated",1),"by the automatic run",3);
				AssertSame(x => SetFilter(x,"comboAutomated",2),"by a person",2);
				AssertSame(x => SetFilter(x,"comboStatuses",(int)B.RecurringChargeStatus.ChargeDeclined),"declined",1);
				AssertSame(x => {
					SetDateFrom(x,DateTime.Today.AddDays(-80));
					WindowRig.CallWith(x.WindowShown!,"FilterChanged",EventArgs.Empty);
				},"from earlier",6);
			});
		}

		private static void SetDateFrom(Rig rig,DateTime dateFrom) {
			WindowRig.Get<ODDateRangePicker>(rig.WindowShown!,"datePicker").SetDateTimeFrom(dateFrom);
		}

		[TestMethod]
		[Timeout(180000)]
		public void AFilter_AsksNothing_AndTheWindowAsksNoDatabase() {
			WindowRig.Run(() => {
				List<string> listCommands=ClaimWindowRig.Listen(() => {
					using Rig rig=new Rig(isApi:true);
					rig.WaitFilled();
					CollectionAssert.AreEqual(new[] { "Sampleton, Ben Q","Sampleton, Cara","UNKNOWN","Sampleton, Ben Q","Sampleton, Cara" },rig.GetNames());
					Assert.HasCount(3,rig.TakeCalls().Where(x => x.Contains("RecurringChargeHistory",StringComparison.Ordinal)).ToList(),"its pages");
					SetFilter(rig,"comboAutomated",1);
					rig.Pump(200);
					Assert.HasCount(3,rig.Grid.ListGridRows);
					Assert.IsEmpty(rig.TakeCalls(),"a filter");
				});
				listCommands.RemoveAll(x => HistoryPractice.Commands.Contains(x));
				Assert.AreEqual("",string.Join("\r\n",listCommands.Where(x => x.Contains("recurringcharge",StringComparison.OrdinalIgnoreCase) || x.Contains("FROM patient",StringComparison.OrdinalIgnoreCase)
					|| x.Contains("FROM payment",StringComparison.OrdinalIgnoreCase))));
			});
		}

		[TestMethod]
		[Timeout(180000)]
		public void ACharge_ThatIsGone_IsOffTheList_AfterRefresh_AndAPaymentThatIsGone_IsSaid() {
			List<string> listMessages=WindowRig.Run(() => {
				using Rig rig=new Rig(isApi:true);
				rig.WaitFilled();
				rig.Grid.SetSelected(2,true);
				WindowRig.CallWith(rig.WindowShown!,"menuItemOpenPayment_Click",EventArgs.Empty);
				rig.Practice!.Delete(_chargeNumPending);
				WindowRig.CallWith(rig.WindowShown!,"butRefresh_Click",EventArgs.Empty);
				rig.WaitUntil(() => rig.List.Shown!=null && rig.Grid.ListGridRows.Count==4,"without it");
				CollectionAssert.AreEqual(new[] { "Sampleton, Ben Q","Sampleton, Cara","UNKNOWN","Sampleton, Ben Q" },rig.GetNames());
			});
			Assert.HasCount(1,listMessages);
			StringAssert.StartsWith(listMessages[0].Trim(),"This payment no longer exists.");
		}

		[TestMethod]
		[Timeout(180000)]
		public void AnAnswerWithoutItsRows_IsNoEmptyList() {
			WindowRig.Run(() => {
				using Rig rig=new Rig(isApi:true);
				rig.WaitFilled();
				rig.Practice!.PartMissing="Items";
				rig.Practice.Change();
				WindowRig.CallWith(rig.WindowShown!,"butRefresh_Click",EventArgs.Empty);
				rig.WaitUntil(() => HasNotice(rig),"said");
				StringAssert.Contains(string.Join(" ",ClaimWindowRig.ListNotices(rig.WindowShown!)),"Items is missing");
				rig.Practice.PartMissing="";
				WindowRig.CallWith(rig.WindowShown!,"butRefresh_Click",EventArgs.Empty);
				rig.WaitUntil(() => rig.Grid.ListGridRows.Count==5,"the list");
			});
		}

		///<summary>The patients whose finance or late charge stays after an undo, and the names of the due recurring charges: as from the database, and nobody for a patient who is gone.</summary>
		[TestMethod]
		[Timeout(120000)]
		public void TheNames_OfThePatientsThatARunLeftOut_AreTheSame() {
			List<B.Patient> listPatientsStored=Crud.PatientCrud.SelectMany("SELECT * FROM patient ORDER BY PatNum");
			List<string> listNames=B.Patients.GetLimForPats(listPatientsStored.Select(x => x.PatNum).ToList()).OrderBy(x => x.PatNum).Select(x => x.GetNameFL()+", "+x.GetNameLF()).ToList();
			WindowRig.Run(() => {
				using Rig rig=new Rig(isApi:true);
				rig.WaitFilled();
				FakeRowsApi fakeRowsApi=new FakeRowsApi(ApiRowTables.All.ToArray());
				ApiRowTable apiRowTable=ApiRowTables.Get(typeof(B.Patient));
				List<long> listPatNums=listPatientsStored.Select(x => fakeRowsApi.Add(apiRowTable,ApiRowValues.ToJson(apiRowTable,x))).Append(PATNUM_GONE).ToList();//with numbers of its own
				rig.Kit!.Server.Rows=fakeRowsApi;
				rig.TakeCalls();
				List<B.Patient> listPatients=new List<B.Patient>();
				List<string> listCommands=ClaimWindowRig.Listen(() => listPatients=AccountChargeRuns.GetPatients(listPatNums));
				CollectionAssert.AreEqual(listNames,listPatients.Select(x => x.GetNameFL()+", "+x.GetNameLF()).ToList());
				Assert.HasCount(1,rig.TakeCalls());
				Assert.IsEmpty(listCommands);
			});
			foreach(B.Patient patient in listPatientsStored) {
				Assert.AreEqual(patient.GetNameLF(),RecurringChargeReads.GetName(new WorkflowPatientName { LName=patient.LName,FName=patient.FName,MiddleI=patient.MiddleI,Preferred=patient.Preferred }));
			}
			Assert.IsNull(RecurringChargeReads.GetName(null));
		}

		private static bool HasNotice(Rig rig) {
			return ClaimWindowRig.ListNotices(rig.WindowShown!).Any(x => x!="");
		}
	}
}
