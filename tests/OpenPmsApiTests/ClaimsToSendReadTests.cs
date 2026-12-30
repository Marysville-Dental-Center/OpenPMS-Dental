// READS-RD6 (docs/port-notes/READS-RD6.md, part 2): Insurance Claims read through the OpenPMS API, with a scratch database and the stand-in of the API: both lists look the same, read from either; opening is
// one call for each; what the checks found stays only on a claim that nobody changed; nothing is sent, printed or drawn over while the list is not known or a message is open; and the history goes on
// where the newest thousand ends. Nothing is sent or printed here. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Data;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Reflection;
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
using OpenPmsDentalBusiness.Api.ClaimsArea;
using OpenPmsDentalBusiness.Eclaims;
using ClaimsToSendData=OpenPmsDentalBusiness.Api.ClaimsArea.ClaimsToSendData;
using Crud=OpenPmsDentalBusiness.Crud;
using Etrans=OpenPmsDentalBusiness.Etrans;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class ClaimsToSendReadTests {
		private static readonly string _dbName=ScratchDb.NewName();
		private static string? _skipReason;
		private static string _folderTemp="";
		private static ClaimEditDb _claimEditDb=null!;

		#region The practice
		[ClassInitialize]
		public static void ClassInitialize(TestContext testContext) {
			_skipReason=ScratchDb.GetSkipReason();
			if(_skipReason!=null) {
				return;
			}
			if(!Prefs.DictIsNull()) {
				Prefs.ClearCache();//the tests without a database may have filled it with a few values
			}
			_folderTemp=Directory.CreateTempSubdirectory("OpmsClaimsToSend").FullName;
			LocalWindowSizes.PathOverride=Path.Combine(_folderTemp,"WindowSizes.txt");//not this computer's own
			ScratchDb.Create(_dbName);
			Cache.Refresh(InvalidType.AllLocal);
			_claimEditDb=ClaimEditDb.Fill();
			AddRest();
			Cache.Refresh(InvalidType.AllLocal);
		}

		///<summary>A clearinghouse, a claim that is probably sent, one to a payer on paper, and transactions of each kind.</summary>
		private static void AddRest() {
			long clearinghouseNum=Crud.ClearinghouseCrud.Insert(new OpenPmsDentalBusiness.Clearinghouse { Description="Sample Clearing",Eformat=ElectronicClaimFormat.x837D_5010_dental,ClinicNum=0 });
			Prefs.UpdateLong(PrefName.ClearinghouseDefaultDent,clearinghouseNum);
			OpenPmsDentalBusiness.Claim claim=Crud.ClaimCrud.SelectOne(_claimEditDb.ClaimNumSecond);
			Crud.ClaimCrud.Insert(new OpenPmsDentalBusiness.Claim { PatNum=claim.PatNum,DateService=new DateTime(2026,10,1),ClaimType="P",ClaimStatus="P",PlanNum=claim.PlanNum,InsSubNum=claim.InsSubNum,
				ProvTreat=claim.ProvTreat,ProvBill=claim.ProvBill,SecDateTEdit=new DateTime(2026,10,2,9,0,0) });
			long carrierNum=Crud.InsPlanCrud.SelectOne(Crud.ClaimCrud.SelectOne(_claimEditDb.ClaimNumPreAuth).PlanNum).CarrierNum;
			OpenPmsDentalBusiness.Carrier carrier=Crud.CarrierCrud.SelectOne(carrierNum);
			carrier.NoSendElect=NoSendElectType.NoSendElect;
			Crud.CarrierCrud.Update(carrier);
			long userNum=Userods.GetFirstOrDefault(x => !x.IsHidden).UserNum;
			int day=0;
			foreach((EtransType etransType,string ackCode) in new[] { (EtransType.ClaimSent,"A"),(EtransType.ClaimPrinted,""),(EtransType.StatusNotify_277,"Recd"),(EtransType.ERA_835,""),(EtransType.TextReport,"R") }) {
				bool isOfClaim=etransType==EtransType.ClaimSent || etransType==EtransType.ClaimPrinted;
				Crud.EtransCrud.Insert(new Etrans { DateTimeTrans=DateTime.Today.AddDays(-4+day++).AddHours(9),ClearingHouseNum=etransType==EtransType.ClaimPrinted ? 0 : clearinghouseNum,Etype=etransType,
					ClaimNum=isOfClaim ? _claimEditDb.ClaimNumSent : 0,PatNum=isOfClaim ? claim.PatNum : 0,CarrierNum=isOfClaim ? carrierNum : 0,AckCode=ackCode,Note="Sample note "+day,UserNum=isOfClaim ? userNum : 0,
					TranSetId835="",CarrierNameRaw=isOfClaim ? "" : "Raw Carrier",PatientNameRaw=isOfClaim ? "" : "Raw, Name",OfficeSequenceNumber=day,CarrierTransCounter=1 });
			}
		}

		[ClassCleanup]
		public static void ClassCleanup() {
			PracticeClock.FuncGetPracticeTimeOverride=null;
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
			ClaimWindowRig.UsePracticeTime();
		}
		#endregion The practice

		#region The rig
		private sealed class ListRig:ClaimWindowRig {
			public ClaimsToSendPractice Practice=null!;
			public FormClaimsSend Window=null!;

			public ListRig(bool isApi):base(_dbName,isApi) {
				if(isApi) {
					List<ClaimToSend> listToSend=ClaimsToSendPractice.ReadToSend();//while the program still reads the database
					List<ClaimHistoryItem> listHistory=ClaimsToSendPractice.ReadHistory();
					Route(x => Practice=new ClaimsToSendPractice(x) { ListToSend=listToSend,ListHistory=listHistory });
				}
				SignIn();
			}

			public ListRig Open() {
				Window=new FormClaimsSend();
				ShowAway(Window);
				return this;
			}

			public ListRig Show() {
				Open();
				if(IsApi) {
					WaitUntil(() => Screen.State==ScreenLoadState.Shown && ScreenHistory.State==ScreenLoadState.Shown,"both lists");
				}
				Pump(200);
				return this;
			}

			private ApiScreen<ClaimsToSendQuestion,ClaimsToSendData> Screen => WindowRig.Get<ApiScreen<ClaimsToSendQuestion,ClaimsToSendData>>(Window,"_apiScreenClaims");
			private ApiScreen<ClaimHistoryQuestion,ClaimHistoryData> ScreenHistory => WindowRig.Get<ApiScreen<ClaimHistoryQuestion,ClaimHistoryData>>(Window,"_apiScreenHistory");
			public GridOD Grid => WindowRig.Get<GridOD>(Window,"gridMain");
			public GridOD GridHistory => WindowRig.Get<GridOD>(Window,"gridHistory");
			public List<ClaimSendQueueItem> Shown => Grid.ListGridRows.Select(x => (ClaimSendQueueItem)x.Tag).ToList();
			public List<long> Selected => Grid.SelectedTags<ClaimSendQueueItem>().Select(x => x.ClaimNum).ToList();

			public void Select(params long[] arrayClaimNums) {
				typeof(FormClaimsSend).GetMethod("SelectClaims",BindingFlags.Instance|BindingFlags.NonPublic)!.Invoke(Window,new object[] { arrayClaimNums.ToList() });
			}

			public void Click(string toolBar,string tag) {
				typeof(FormClaimsSend).GetMethod(toolBar+"_ButtonClick",BindingFlags.Instance|BindingFlags.NonPublic)!.Invoke(Window,
					new object?[] { null,new ODToolBarButtonClickEventArgs(new ODToolBarButton("",-1,"",tag)) });
			}

			///<summary>As another computer changes a claim.</summary>
			public void Change(long claimNum,Action<ClaimToSend> action) {
				Practice.ListToSend=Practice.ListToSend.Select(x => {
					if(x.ClaimNum!=claimNum) {
						return x;
					}
					ClaimToSend claimToSend=System.Text.Json.JsonSerializer.Deserialize<ClaimToSend>(ScreenPractice.ToNode(x).ToJsonString(),ApiJson.Options)!;
					action(claimToSend);
					return claimToSend;
				}).ToList();
				Practice.Change();
			}

			public void Leave(long claimNum) {
				Practice.ListToSend=Practice.ListToSend.FindAll(x => x.ClaimNum!=claimNum);
				Practice.Change();
			}
		}

		private static long ClaimNumWaiting => _claimEditDb.ClaimNumSecond;

		private static void AssertOnly(List<string> listMessages,params string[] arrayStarts) {
			listMessages.RemoveAll(x => x.Contains("Retriev",StringComparison.Ordinal) || x.Contains("FormClaimReports",StringComparison.Ordinal));//of the reports on opening, as before
			string text=string.Join("\r\n---\r\n",listMessages);
			Assert.AreEqual(arrayStarts.Length,listMessages.Count,text);
			for(int i=0;i<arrayStarts.Length;i++) {
				StringAssert.Contains(listMessages[i],arrayStarts[i],text);
			}
		}
		#endregion The rig

		#region Both ways
		[TestMethod]
		[Timeout(240000)]
		public void BothLists_LookTheSame_FromTheDatabase_AndFromTheApi() {
			string[] arrayTexts=new string[2];
			Bitmap[] arrayBitmaps=new Bitmap[2];
			WindowRig.Run(() => {
				foreach(bool isApi in new[] { false,true }) {
					using ListRig listRig=new ListRig(isApi).Show();
					listRig.Draw().Dispose();//the first picture of a process can differ from its own second one
					arrayTexts[isApi ? 1 : 0]=string.Join("\n",listRig.GetText().Split('\n').Where(x => !x.StartsWith("butShowOlder:",StringComparison.Ordinal)));
					arrayBitmaps[isApi ? 1 : 0]=listRig.Draw();
				}
			});
			Assert.AreEqual(arrayTexts[0],arrayTexts[1]);
			Assert.AreEqual("",ClaimWindowRig.Compare(arrayBitmaps[0],arrayBitmaps[1]));
			//That it is no comparison of nothing
			foreach(string text in new[] { "Paper","Sample Clearing","D2391, D2740","(validated when sending)","Raw Carrier","Raw, Name","Accepted","Rejected","Received","Sample note 1" }) {
				StringAssert.Contains(arrayTexts[1],text);
			}
			arrayBitmaps.ToList().ForEach(x => x.Dispose());
		}

		[TestMethod]
		public void EveryMemberOfARow_IsTheSame() {
			ScratchDb.Connect(_dbName);
			ClaimSendQueueItem[] array=Claims.GetQueueList(0,0,0);
			using PatientsKit patientsKit=new PatientsKit();
			ClaimsToSendPractice practice=new ClaimsToSendPractice(patientsKit.Server) { ListToSend=ClaimsToSendPractice.ReadToSend(),ListHistory=ClaimsToSendPractice.ReadHistory() };
			IReadOnlyList<ClaimSendQueueItem> listApi=new ClaimsToSendData(practice.MakeToSend()).ListItems;
			Assert.IsTrue(array.Length>=3);
			Assert.AreEqual(array.Length,listApi.Count);
			foreach(FieldInfo fieldInfo in typeof(ClaimSendQueueItem).GetFields(BindingFlags.Instance|BindingFlags.Public)) {
				for(int i=0;i<array.Length;i++) {
					Assert.AreEqual(fieldInfo.GetValue(array[i]),fieldInfo.GetValue(listApi[i]),fieldInfo.Name+" of row "+i);
				}
			}
			List<EtransType> listTypes=new List<EtransType> { EtransType.ClaimSent,EtransType.ClaimPrinted,EtransType.StatusNotify_277,EtransType.ERA_835,EtransType.TextReport };
			DataTable table=Etranss.RefreshHistory(DateTime.Today.AddDays(-7),DateTime.Today,listTypes);
			ClaimHistoryQuestion question=new ClaimHistoryQuestion(DateTime.Today.AddDays(-7),DateTime.Today,listTypes);
			DataTable tableApi=ClaimHistoryData.MakeTable(new ClaimHistoryData(question,practice.MakeHistory(question.MakeCall().Query!.ToDictionary(x => x.Key,x => x.Value))).ListItems);
			Assert.AreEqual(5,table.Rows.Count);
			Assert.AreEqual(table.Rows.Count,tableApi.Rows.Count);
			for(int i=0;i<table.Rows.Count;i++) {
				for(int j=0;j<table.Columns.Count;j++) {
					Assert.AreEqual(table.Rows[i][j].ToString(),tableApi.Rows[i][j].ToString(),table.Columns[j].ColumnName+" of row "+i);
				}
			}
		}

		[TestMethod]
		[Timeout(180000)]
		public void Opening_IsOneCallForEachList_AndNoneToTheDatabaseForThem() {
			List<string> listCommands=new List<string>();
			WindowRig.Run(() => {
				using ListRig listRig=new ListRig(isApi:true);
				listCommands=ClaimWindowRig.Listen(() => listRig.Show());
				List<string> listCalls=listRig.TakeCalls();
				Assert.AreEqual(1,listCalls.Count(x => x=="GET /claims/ToSend"),string.Join("\n",listCalls));
				Assert.AreEqual(1,listCalls.Count(x => x.StartsWith("GET /claims/History?",StringComparison.Ordinal)),string.Join("\n",listCalls));
				listRig.Window.Close();
			});
			Assert.IsFalse(listCommands.Any(x => x.Contains("FROM claim",StringComparison.OrdinalIgnoreCase) || x.Contains("FROM etrans",StringComparison.OrdinalIgnoreCase)),string.Join("\n",listCommands));
		}

		///<summary>Missing is not empty: with one of these the list would seem to be complete.</summary>
		[TestMethod]
		[DataRow("Items")]
		[DataRow("Items.PatName")]
		[DataRow("Items.ClearinghouseNum")]
		[DataRow("Items.LegacySend")]
		[DataRow("Items.SecDateTEdit")]
		public void AnAnswerThatLacksSomething_IsRefused(string partMissing) {
			ScratchDb.Connect(_dbName);
			using PatientsKit patientsKit=new PatientsKit();
			ClaimsToSendPractice practice=new ClaimsToSendPractice(patientsKit.Server) { ListToSend=ClaimsToSendPractice.ReadToSend(),PartMissing=partMissing };
			ApiException ex=Assert.ThrowsExactly<ApiException>(() => new ClaimsToSendData(practice.MakeToSend()));
			StringAssert.Contains(ex.Message+ex.ToLogLine(),"Items");
		}
		#endregion Both ways

		///<summary>Claims.GetQueueList of claims that are named: of any status, one that is gone is not in the list, and no answer is no empty list.</summary>
		[TestMethod]
		public void ClaimsThatAreNamed_AreAskedForByTheirNumbers() {
			using PatientsKit patientsKit=new PatientsKit();
			ApiRouting.FuncIsReadRoutedOverride=x => x==ApiArea.Claims;
			try {
				patientsKit.Lists.Serve(ApiOperations.GetClaimsToSend,call => {
					ClaimToSend claimToSend=MakeClaim(1);
					claimToSend.ClaimStatus="S";
					claimToSend.CarrierNum=31;
					claimToSend.ClinicNum=2;
					return new JsonObject { ["Items"]=ScreenPractice.ToArray(new[] { ScreenPractice.ToNode(claimToSend) }) };
				});
				ClaimSendQueueItem claimSendQueueItem=Claims.GetQueueList(new List<long> { 5,6,5 },0,0).Single();
				Assert.AreEqual((5L,"S",31L),(claimSendQueueItem.ClaimNum,claimSendQueueItem.ClaimStatus,claimSendQueueItem.CarrierNum));
				Assert.AreEqual("GET /claims/ToSend?ClaimNums=5,6",Uri.UnescapeDataString(patientsKit.TakeRequests().Single()));
				Assert.AreEqual(1,Claims.GetQueueList(5,2,0).Length);
				Assert.AreEqual(0,Claims.GetQueueList(5,3,0).Length,"of another clinic");
				patientsKit.TakeRequests();
				Assert.AreEqual(1,Claims.GetQueueList(0,0,0).Length);
				Assert.AreEqual("GET /claims/ToSend",patientsKit.TakeRequests().Single(),"without numbers all that wait");
				patientsKit.Lists.RefusalNextRead=new FakeSetupListsApi.Refusal(403,"forbidden","");
				Assert.ThrowsExactly<ApiForbiddenException>(() => Claims.GetQueueList(5,0,0));
			}
			finally {
				ApiRouting.FuncIsReadRoutedOverride=null;
			}
		}

		#region What the checks found
		private static ClaimToSend MakeClaim(int minuteEdited) {
			return new ClaimToSend { ClaimNum=5,PatNum=1,PatName="Sample, Anna",ClaimStatus="W",CarrierName="Fictional Dental",MedType="Dental",NoSendElect="SendElect",CanSendElect=true,Ordinal=1,
				SecDateTEdit=new DateTimeOffset(new DateTime(2026,11,5,9,minuteEdited,0)) };
		}

		private static ClaimsToSendData MakeData(params ClaimToSend[] arrayClaims) {
			return new ClaimsToSendData(new JsonObject { ["Items"]=ScreenPractice.ToArray(arrayClaims.Select(x => ScreenPractice.ToNode(x))) });
		}

		///<summary>E2: the row that was shown stayed as it was for as long as the window was open.</summary>
		[TestMethod]
		public void WhatTheChecksFound_StaysUntilTheClaimIsChanged_AndTheRestIsAlwaysNew() {
			ClaimSendQueueItem itemShown=MakeData(MakeClaim(1)).TakeOver(new ClaimSendQueueItem[0]).Single();
			Assert.AreEqual(ClaimsToSendData.TextNotValidated,itemShown.MissingData);
			itemShown.MissingData="";
			itemShown.IsValid=true;
			itemShown.Warnings="Sample warning";
			ClaimToSend claimToSend=MakeClaim(1);
			claimToSend.CarrierName="Example Mutual";//of the plan: the claim's own time stays
			claimToSend.UnconfirmedSend=new DateTimeOffset(new DateTime(2026,11,6,8,0,0));
			ClaimSendQueueItem itemSame=MakeData(claimToSend).TakeOver(new[] { itemShown }).Single();
			Assert.AreEqual("",itemSame.MissingData);
			Assert.IsTrue(itemSame.IsValid);
			Assert.AreEqual("Example Mutual",itemSame.Carrier);
			Assert.AreEqual(UnconfirmedSends.GetWarning(new DateTime(2026,11,6,8,0,0))+", Sample warning",itemSame.Warnings);
			Assert.AreEqual("Sample warning",MakeData(MakeClaim(1)).TakeOver(new[] { itemSame }).Single().Warnings,"It is known that it did not go.");
			ClaimSendQueueItem itemChanged=MakeData(MakeClaim(2)).TakeOver(new[] { itemShown }).Single();
			Assert.AreEqual(ClaimsToSendData.TextNotValidated,itemChanged.MissingData);
			Assert.IsFalse(itemChanged.IsValid);
			Assert.IsTrue(string.IsNullOrEmpty(itemChanged.Warnings));
		}
		#endregion What the checks found

		#region The window
		[TestMethod]
		[Timeout(180000)]
		public void Refresh_ShowsWhatAColleagueDid_AndTheOthersStaySelected() {
			WindowRig.Run(() => {
				using ListRig listRig=new ListRig(isApi:true).Show();
				listRig.Select(ClaimNumWaiting,_claimEditDb.ClaimNumPreAuth);
				listRig.Change(ClaimNumWaiting,x => x.CarrierName="Example Mutual");
				listRig.Leave(_claimEditDb.ClaimNumPreAuth);
				listRig.Click("ToolBarMain","Refresh");
				listRig.WaitUntil(() => listRig.Shown.All(x => x.ClaimNum!=_claimEditDb.ClaimNumPreAuth),"the claim gone");
				Assert.AreEqual("Example Mutual",listRig.Shown.Single(x => x.ClaimNum==ClaimNumWaiting).Carrier);
				CollectionAssert.AreEqual(new[] { ClaimNumWaiting },listRig.Selected);
				listRig.Window.Close();
			});
		}

		///<summary>Behind a send the rows and the selection are gone through while messages come and go.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void WhileAMessageIsOpen_TheListIsNotDrawnOver_ButAfterIt() {
			WindowRig.Run(() => {
				using ListRig listRig=new ListRig(isApi:true).Show();
				listRig.Leave(_claimEditDb.ClaimNumPreAuth);
				int count=listRig.Shown.Count;
				int countUnder=-1;
				using Form formOver=new Form { StartPosition=FormStartPosition.Manual,Location=new Point(-6000,0),ShowInTaskbar=false };
				formOver.Shown+=(sender,e) => {
					listRig.Click("ToolBarMain","Refresh");
					listRig.WaitUntil(() => WindowRig.Get<ClaimsToSendData?>(listRig.Window,"_claimsToSendDataPending")!=null,"the answer kept");
					listRig.Pump(100);
					countUnder=listRig.Shown.Count;
					formOver.Close();
				};
				formOver.ShowDialog(listRig.Window);
				Assert.AreEqual(count,countUnder);
				WindowRig.Call(listRig.Window,"Reads_DrawPending");
				Assert.AreEqual(count-1,listRig.Shown.Count);
				listRig.Window.Close();
			});
		}

		[TestMethod]
		[Timeout(180000)]
		[DataRow("Print")]
		[DataRow("Eclaims")]
		public void AClaimThatAColleagueSent_IsNotSentOrPrintedAgain(string tag) {
			List<string> listMessages=WindowRig.Run(() => {
				using ListRig listRig=new ListRig(isApi:true).Show();
				listRig.Select(ClaimNumWaiting);
				listRig.Leave(ClaimNumWaiting);
				listRig.TakeCalls();
				listRig.Click("ToolBarMain",tag);
				listRig.Pump(300);
				Assert.IsFalse(listRig.Shown.Any(x => x.ClaimNum==ClaimNumWaiting));
				Assert.IsFalse(listRig.TakeCalls().Any(x => x.StartsWith("POST",StringComparison.Ordinal)));
				listRig.Window.Close();
			});
			AssertOnly(listMessages,tag=="Print" ? new[] { "not waiting to be sent any more" } : new[] { "not waiting to be sent any more","No claims to send." });
		}

		[TestMethod]
		[Timeout(180000)]
		[DataRow("Print")]
		[DataRow("Eclaims")]
		public void TheListCannotBeReadAgain_NothingIsSentOrPrinted_AndTheSelectionStays(string tag) {
			List<string> listMessages=WindowRig.Run(() => {
				using ListRig listRig=new ListRig(isApi:true).Show();
				listRig.Select(ClaimNumWaiting);
				listRig.TakeCalls();
				listRig.Practice.IsDown=true;
				listRig.Click("ToolBarMain",tag);
				listRig.Pump(300);
				CollectionAssert.AreEqual(new[] { ClaimNumWaiting },listRig.Selected);
				Assert.IsFalse(listRig.TakeCalls().Any(x => x.StartsWith("POST",StringComparison.Ordinal)));
				listRig.Window.Close();
			});
			AssertOnly(listMessages,"nothing was sent or printed");
		}

		[TestMethod]
		[Timeout(180000)]
		public void NoAnswerOnOpening_IsSaidInTheLists_AndTheyComeByThemselves() {
			List<string> listMessages=WindowRig.Run(() => {
				using ListRig listRig=new ListRig(isApi:true);
				listRig.Practice.IsDown=true;
				listRig.Open();
				ScreenNoticePanel panel=listRig.Grid.Parent!.Controls.OfType<ScreenNoticePanel>().Single();
				listRig.WaitUntil(() => panel.Visible && panel.Text.StartsWith("The claims to send cannot be shown now.",StringComparison.Ordinal),"the reason");
				listRig.Click("ToolBarMain","Eclaims");
				listRig.Practice.IsDown=false;
				listRig.Click("ToolBarMain","Refresh");
				listRig.WaitUntil(() => !panel.Visible && listRig.Shown.Count>=3,"the claims");
				listRig.Window.Close();
			});
			AssertOnly(listMessages,"The claims to send cannot be shown now.");
		}

		[TestMethod]
		[Timeout(180000)]
		public void TheHistory_IsNotPrintedBeforeItIsThere() {
			List<string> listMessages=WindowRig.Run(() => {
				using ListRig listRig=new ListRig(isApi:true);
				listRig.Practice.IsDown=true;
				listRig.Open();
				WindowRig.Call(listRig.Window,"PrintHistory_Click");
				listRig.Practice.IsDown=false;
				listRig.Click("ToolBarMain","Refresh");
				listRig.WaitUntil(() => listRig.Shown.Count>=3,"the claims");
				listRig.Window.Close();
			});
			AssertOnly(listMessages,"The history ");
		}

		///<summary>LEGACY-SEND: with the list, not beside it.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void AClaimThatMayHaveGone_SaysSoFromTheList() {
			WindowRig.Run(() => {
				using ListRig listRig=new ListRig(isApi:true).Show();
				listRig.Change(ClaimNumWaiting,x => x.LegacySend=new ClaimLegacySend { LegacySendNum=3,State=LegacyFinish.StateUnknown,DateTimeBegun=DateTimeOffset.Now,DateTimeExpected=DateTimeOffset.Now,UserNum=1,
					ComputerName="FRONT-2" });
				listRig.Click("ToolBarMain","Refresh");
				listRig.WaitUntil(() => listRig.GetText().Contains("Settle it before sending again.",StringComparison.Ordinal),"the state");
				listRig.Window.Close();
			});
		}
		#endregion The window

		#region The history
		private static List<ClaimHistoryItem> MakeHistoryItems(int count) {
			return Enumerable.Range(0,count).Select(x => new ClaimHistoryItem { EtransNum=x+1,Etype="ClaimSent",PatName="Sample, Anna",Note="Number "+x,DateTimeTrans=new DateTimeOffset(DateTime.Today.AddDays(-(count-1-x)/2).AddHours(8)) }).ToList();
		}

		[TestMethod]
		[Timeout(180000)]
		public void MoreThanOneAnswerHolds_TheOlderComeOnRequest_AndNothingTwice() {
			WindowRig.Run(() => {
				using ListRig listRig=new ListRig(isApi:true);
				listRig.Practice.ListHistory=MakeHistoryItems(9);
				listRig.Practice.CountHistoryMax=3;
				listRig.Show();
				Control butShowOlder=WindowRig.Get<Control>(listRig.Window,"_butShowOlder");
				List<string> GetNotes() => listRig.GridHistory.ListGridRows.Select(x => x.Cells[7].Text).ToList();
				List<string> GetNumbers(int first) => Enumerable.Range(first,9-first).Select(x => "Number "+x).ToList();
				CollectionAssert.AreEqual(GetNumbers(5),GetNotes());
				Assert.IsTrue(butShowOlder.Visible);
				WindowRig.Call(listRig.Window,"Reads_ShowOlder");
				CollectionAssert.AreEqual(GetNumbers(1),GetNotes());
				WindowRig.Call(listRig.Window,"Reads_ShowOlder");
				CollectionAssert.AreEqual(GetNumbers(0),GetNotes());
				Assert.IsFalse(butShowOlder.Visible);
				listRig.Window.Close();
			});
		}

		///<summary>After an Undo of an older one it must not stay.</summary>
		[TestMethod]
		public void AfterAChange_TheOlderAreAskedForAnew() {
			ClaimHistoryQuestion question=new ClaimHistoryQuestion(DateTime.Today.AddDays(-7),DateTime.Today,new[] { EtransType.ClaimSent });
			ClaimHistoryData MakeHistory(ClaimHistoryQuestion claimHistoryQuestion,string? next,int number) => new ClaimHistoryData(claimHistoryQuestion,
				new JsonObject { ["Items"]=ScreenPractice.ToArray(new[] { ScreenPractice.ToNode(new ClaimHistoryItem { EtransNum=number,Etype="ClaimSent" }) }),["ItemsNext"]=next });
			ClaimHistoryList claimHistoryList=new ClaimHistoryList();
			claimHistoryList.Take(MakeHistory(question,"2026-12-20",2));
			ClaimHistoryQuestion questionOlder=claimHistoryList.GetQuestionOlder()!;
			Assert.AreEqual("2026-12-20",questionOlder.MakeCall().Query!.Single(x => x.Key=="ItemsBefore").Value);
			Assert.IsTrue(claimHistoryList.TakeOlder(MakeHistory(questionOlder,null,1)));
			CollectionAssert.AreEqual(new long[] { 1,2 },claimHistoryList.GetItems().Select(x => x.EtransNum).ToList());
			claimHistoryList.Take(MakeHistory(question,"2026-12-20",3));//by an event: they still follow
			CollectionAssert.AreEqual(new long[] { 1,3 },claimHistoryList.GetItems().Select(x => x.EtransNum).ToList());
			claimHistoryList.Take(MakeHistory(question,"2026-12-21",3));//a gap would be between them
			CollectionAssert.AreEqual(new long[] { 3 },claimHistoryList.GetItems().Select(x => x.EtransNum).ToList());
			Assert.IsFalse(claimHistoryList.TakeOlder(MakeHistory(questionOlder,null,1)),"Of what was shown before.");
			claimHistoryList.TakeOlder(MakeHistory(claimHistoryList.GetQuestionOlder()!,null,1));
			claimHistoryList.ForgetOlder();
			CollectionAssert.AreEqual(new long[] { 3 },claimHistoryList.GetItems().Select(x => x.EtransNum).ToList());
		}
		#endregion The history
	}
}
