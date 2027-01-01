// LEGACY-SEND, slice LS-4 (docs/specs/legacy-claims-sending.md, sections 8 and 14) on the scratch database, for a practice whose claims the OpenPMS API keeps while the program sends: each connection
// gets the very bytes it got before; the program writes none of the claims area's tables, neither in a send nor in a validation; what the API is told; Canada's messages are refused; and the setting's
// two rows. The API is a stand-in and no vendor is contacted. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Data;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using CodeBase;
using DataConnectionBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Eclaims;
using OpenPmsDentalBusiness.VendorDirect.DentalXChange;
using Shared.Tests;
using ApiArea=OpenPmsDentalBusiness.Api.ApiArea;
using ApiAreaUnavailableException=OpenPmsDentalBusiness.Api.ApiAreaUnavailableException;
using ApiClaims=OpenPmsDentalBusiness.Api.ApiClaims;
using ApiRouting=OpenPmsDentalBusiness.Api.ApiRouting;
using ClaimsSender=OpenPmsDentalBusiness.Api.ClaimsSender;
using FinishLegacyClaimSendRequest=OpenPmsDentalBusiness.Api.FinishLegacyClaimSendRequest;
using PredetCheck=OpenPmsDentalBusiness.Api.Workflow.PredetCheck;
using PredetReasons=OpenPmsDentalBusiness.Api.Workflow.PredetReasons;
using Task=System.Threading.Tasks.Task;

namespace BCLAIMTests {
	[TestClass]
	public class LegacySendAskingDbTests {
		private LegacySendKit _kit=null!;
		private FakeLegacySendApi _api=null!;
		private bool _isApiKeeping;
		private readonly List<string> _listShown=new List<string>();

		[TestInitialize]
		public void TestInitialize() {
			BClaimDb.Begin();
			_isApiKeeping=false;
			ApiRouting.FuncIsRoutedOverride=x => x==ApiArea.Claims && _isApiKeeping;
			ApiClaims.FuncIsSendingTheApisOverride=() => false;
			_kit=new LegacySendKit();
			_api=new FakeLegacySendApi(TimeProvider.System) { UserNum=Security.CurUser.UserNum };
			LegacySender.FuncMakeApiForTests=() => _api;
			LegacySender.FuncMakeJournalForTests=() => new LegacySendJournal(Path.Combine(_kit.Folder,"ClaimSends"),"api.example.com:8443",TimeProvider.System,x => { });
			_listShown.Clear();
			foreach(string key in new[] { DxcPartnerIdentity.KEY_CLIENT,DxcPartnerIdentity.KEY_SERVICE_ID }) {
				SetRow(key,"SyntheticPartner");
			}
		}

		[TestCleanup]
		public void TestCleanup() {
			ApiRouting.FuncIsRoutedOverride=null;
			ApiClaims.FuncIsSendingTheApisOverride=null;
			LegacySender.FuncMakeApiForTests=null;
			LegacySender.FuncMakeJournalForTests=null;
			SoapCaller.HttpHandlerForTests=null;
			_kit?.Dispose();
		}

		#region Synthetic data
		private static void SetRow(string key,string? value) {
			DataCore.NonQ("DELETE FROM forksetting WHERE SettingKey='"+key+"'");
			if(value!=null) {
				DataCore.NonQ("INSERT INTO forksetting (SettingKey,SettingValue) VALUES('"+key+"','"+value+"')");
			}
			ForkSettings.GetTableFromCache(true);
		}

		private Clearinghouse InsertClearinghouse(EclaimsCommBridge eclaimsCommBridge,ElectronicClaimFormat electronicClaimFormat=ElectronicClaimFormat.x837D_5010_dental) {
			Clearinghouse clearinghouse=_kit.NewClearinghouse(eclaimsCommBridge);
			clearinghouse.Eformat=electronicClaimFormat;
			clearinghouse.SenderTIN="ZZSYN0001";
			clearinghouse.SenderName="Synthetic Billing Service";
			clearinghouse.SenderTelephone="5035550199";
			clearinghouse.ISA05="ZZ";
			clearinghouse.ISA07="ZZ";
			clearinghouse.ISA15="T";
			clearinghouse.GS03="SYNRECEIVER";
			clearinghouse.ClientProgram="";
			clearinghouse.LastBatchNumber=40;
			clearinghouse.IsAttachmentSendAllowed=true;
			Clearinghouses.Insert(clearinghouse);
			Clearinghouses.RefreshCache();
			return Clearinghouses.OverrideFields(Clearinghouses.GetClearinghouse(clearinghouse.ClearinghouseNum),0);
		}

		private static Claim InsertClaim(string claimType="P",double feeOff=0) {
			ClaimScenario scenario=ClaimScenario.Create();
			Claim claim=BClaimDb.CreateClaim(scenario.Patient_,scenario.PlanDental,scenario.InsSubNumDental,claimType,EnumClaimMedType.Dental,"W",scenario.Procedure_.ProcDate);
			claim.ClaimIdentifier="SYN"+claim.ClaimNum;
			claim.ClaimFee=scenario.Procedure_.ProcFee+feeOff;
			Claims.Update(claim);
			BClaimDb.CreateClaimProc(scenario.Procedure_,scenario.PlanDental,scenario.InsSubNumDental,claim.ClaimNum,ClaimProcStatus.NotReceived);
			return Claims.GetClaim(claim.ClaimNum);
		}

		private static ClaimSendQueueItem GetQueueItem(long claimNum) {
			return Claims.GetQueueList(claimNum,0,0).Single();
		}

		private bool Send(Clearinghouse clearinghouse,ClaimLaunchReport? claimLaunchReport,params Claim[] arrayClaims) {
			return Eclaims.SendBatch(clearinghouse,arrayClaims.Select(x => GetQueueItem(x.ClaimNum)).ToList(),EnumClaimMedType.Dental,new FieldNamesStub(),
				(claimNum,patNum,listItems) => new[] { new[] { "","claim "+claimNum } },_listShown.Add,isAutomatic:true,claimLaunchReport:claimLaunchReport);
		}

		///<summary>What the database holds of the area, and the numbers and lines a send writes.</summary>
		private static string GetWritten() {
			List<string> listParts=new List<string>();
			foreach(string table in new[] { "claim","claimproc","claimattach","claimtracking","etrans","etransmessagetext","clearinghouse","securitylog" }) {
				listParts.Add(table+"="+DataCore.GetTable("SELECT COUNT(*) FROM "+table).Rows[0][0]+"/"+DataCore.GetTable("CHECKSUM TABLE "+table).Rows[0][1]);
			}
			return string.Join(" ",listParts);
		}

		///<summary>Runs action for a practice whose claims the API keeps, and checks that the program wrote nothing.</summary>
		private void WhileTheApiKeeps(Action action) {
			string written=GetWritten();
			_isApiKeeping=true;
			try {
				action();
			}
			finally {
				_isApiKeeping=false;
			}
			Assert.AreEqual(written,GetWritten(),"The OpenPMS API is the one writer.");
		}
		#endregion Synthetic data

		#region Every connection, the same bytes
		///<summary>What the receiver of the connection got, times taken out.</summary>
		private readonly List<string> _listReceived=new List<string>();

		private static string WithoutTimes(string text) {
			text=Regex.Replace(text,@"(ISA(\*[^*]*){8}\*)\d{6}\*\d{4}","$1DATE*TIME");
			text=Regex.Replace(text,@"(GS(\*[^*]*){3}\*)\d{8}\*\d{4,8}","$1DATE*TIME");
			return Regex.Replace(text,@"(BHT\*[^*]*\*[^*]*\*[^*]*\*)\d{8}\*\d{4,8}","$1DATE*TIME");
		}

		private void StandInForVendors(string answer) {
			ClaimHandOver.FuncPostForTests=(url,contentType,arrayBytes) => {
				string text=Encoding.ASCII.GetString(arrayBytes);
				if(text.StartsWith("Function=Auth",StringComparison.Ordinal)) {
					return "Status=0&GROUP=G&UserID=U&AuthenticationID=77&ErrorMessage=&AlertMessage=";
				}
				_listReceived.Add(url+" "+contentType+" "+WithoutTimes(text));
				return answer=="lost" ? throw new WebException("The operation has timed out.",WebExceptionStatus.Timeout) : answer;
			};
			ClaimHandOver.FuncSftpForTests=(host,port) => {
				FakeSftp fakeSftp=new FakeSftp();
				fakeSftp.ActionAfter=(step,path) => {
					if(step=="rename") {
						_listReceived.Add(host+" "+Regex.Replace(path,@"\d{14}","TIME")+" "+WithoutTimes(Encoding.ASCII.GetString(fakeSftp.DictFiles[path])));
					}
				};
				return fakeSftp;
			};
			WebMD.FuncRunForTests=x => {
				_listReceived.Add(x.Arguments+" "+string.Join("|",Directory.GetFiles(_kit.ExportPath).Select(y => Path.GetFileName(y)+" "+WithoutTimes(File.ReadAllText(y)))));
				return 0;
			};
		}

		public static IEnumerable<object[]> GetConnections() {
			yield return new object[] { EclaimsCommBridge.None,ElectronicClaimFormat.x837D_5010_dental,"FileWritten" };
			yield return new object[] { EclaimsCommBridge.PostnTrack,ElectronicClaimFormat.x837D_5010_dental,"FileWritten" };
			yield return new object[] { EclaimsCommBridge.NHS,ElectronicClaimFormat.x837D_5010_dental,"FileWritten" };
			yield return new object[] { EclaimsCommBridge.Renaissance,ElectronicClaimFormat.Renaissance,"FileWritten" };
			yield return new object[] { EclaimsCommBridge.None,ElectronicClaimFormat.Dutch,"FileWritten" };
			yield return new object[] { EclaimsCommBridge.RECS,ElectronicClaimFormat.x837D_5010_dental,"FileWritten" };
			yield return new object[] { EclaimsCommBridge.Inmediata,ElectronicClaimFormat.x837D_5010_dental,"FileWritten" };
			yield return new object[] { EclaimsCommBridge.AOS,ElectronicClaimFormat.x837D_5010_dental,"FileWritten" };
			yield return new object[] { EclaimsCommBridge.ClaimX,ElectronicClaimFormat.x837D_5010_dental,"FileWritten" };
			yield return new object[] { EclaimsCommBridge.ClaimConnect,ElectronicClaimFormat.x837D_5010_dental,"Answered" };
			yield return new object[] { EclaimsCommBridge.WebMD,ElectronicClaimFormat.x837D_5010_dental,"Answered" };
			yield return new object[] { EclaimsCommBridge.MercuryDE,ElectronicClaimFormat.x837D_5010_dental,"Answered" };
			yield return new object[] { EclaimsCommBridge.DentiCal,ElectronicClaimFormat.x837D_5010_dental,"Answered" };
			yield return new object[] { EclaimsCommBridge.EDS,ElectronicClaimFormat.x837D_5010_dental,"Answered" };
			yield return new object[] { EclaimsCommBridge.EdsMedical,ElectronicClaimFormat.x837D_5010_dental,"Answered" };
		}

		[TestMethod]
		[DynamicData(nameof(GetConnections))]
		public void EveryConnection_GetsTheSameBytes_AndTheProgramWritesNothing(EclaimsCommBridge eclaimsCommBridge,ElectronicClaimFormat electronicClaimFormat,string handedOver) {
			Clearinghouse clearinghouse=InsertClearinghouse(eclaimsCommBridge,electronicClaimFormat);
			if(electronicClaimFormat==ElectronicClaimFormat.Renaissance) {
				clearinghouse.ExportPath+="\\";
			}
			if(eclaimsCommBridge==EclaimsCommBridge.WebMD) {
				clearinghouse.ClientProgram=Path.Combine(_kit.Folder,"synthetic client.exe");
				File.WriteAllText(clearinghouse.ClientProgram,"never started");
			}
			else if(handedOver=="FileWritten" && !eclaimsCommBridge.In(EclaimsCommBridge.None,EclaimsCommBridge.PostnTrack,EclaimsCommBridge.NHS,EclaimsCommBridge.Renaissance)) {
				clearinghouse.ClientProgram=Path.Combine(_kit.Folder,"missing.exe");
			}
			Claim claim1=InsertClaim();
			Claim claim2=InsertClaim();
			StandInForVendors(eclaimsCommBridge==EclaimsCommBridge.ClaimConnect ? "Status=0&ErrorMessage=" : "<content><body>ok</body></content>");
			List<string> SendAndCollect() {
				_listReceived.Clear();
				_listShown.Clear();
				Assert.IsTrue(Send(clearinghouse,null,claim1,claim2),string.Join("|",_listShown));
				List<string> listReceived=_listReceived.ToList();
				foreach(string path in Directory.GetFiles(_kit.ExportPath)) {
					listReceived.Add(Path.GetFileName(path)+" "+WithoutTimes(File.ReadAllText(path)));
					File.Delete(path);
				}
				listReceived.Add(string.Join("|",_listShown));
				return listReceived;
			}
			List<string> listAsking=new List<string>();
			WhileTheApiKeeps(() => listAsking=SendAndCollect());
			FinishLegacyClaimSendRequest finish=_api.ListSends.Single().ListFinishes.Single();
			Assert.AreEqual(("Sent",handedOver),(finish.Result,finish.HandedOver));
			CollectionAssert.AreEqual(new[] { claim1.ClaimNum,claim2.ClaimNum },_api.ListSends.Single().Request.ClaimNums);
			Assert.AreEqual(clearinghouse.HqClearinghouseNum,_api.ListSends.Single().Request.ClearinghouseNum);
			//The same claims the way they went before: under the same number (the stand-in's is 41, and so is the next after the clearinghouse's 40).
			List<string> listBefore=SendAndCollect();
			CollectionAssert.AreEqual(listBefore,listAsking);
			Etrans etrans=Etranss.GetAllForOneClaim(claim1.ClaimNum).Single();
			Assert.AreEqual(41,etrans.BatchNumber);
			string textKept=DataCore.GetTable("SELECT MessageText FROM etransmessagetext WHERE EtransMessageTextNum="+etrans.EtransMessageTextNum).Rows[0][0].ToString()!;
			Assert.AreEqual(WithoutTimes(textKept),WithoutTimes(finish.MessageText!),"The API is given the text the program kept.");
			Assert.IsTrue(listBefore.Exists(x => x.Contains("claim "+claim1.ClaimNum) || x.Contains("SYN"+claim1.ClaimNum) || electronicClaimFormat==ElectronicClaimFormat.Dutch),
				"The comparison holds the claims: "+string.Join("|",listBefore));
		}

		///<summary>The claim's fee was written to the claim while its file was made; the API writes it at the begin, and the file has the sum all the same.</summary>
		[TestMethod]
		public void AFeeThatDiffers_IsInTheFileOnly() {
			Clearinghouse clearinghouse=InsertClearinghouse(EclaimsCommBridge.EDS);
			Claim claim=InsertClaim(feeOff:12.5);
			StandInForVendors("<content><body>ok</body></content>");
			WhileTheApiKeeps(() => Assert.IsTrue(Send(clearinghouse,null,claim)));
			string fee=(claim.ClaimFee-12.5).ToString("0.##",System.Globalization.CultureInfo.InvariantCulture);
			StringAssert.Matches(_listReceived.Single(),new Regex(Regex.Escape("CLM*SYN"+claim.ClaimNum+"*"+fee)));
			Assert.AreEqual(claim.ClaimFee,Claims.GetClaim(claim.ClaimNum).ClaimFee);
			Assert.IsTrue(Send(clearinghouse,null,claim));
			Assert.AreEqual(claim.ClaimFee-12.5,Claims.GetClaim(claim.ClaimNum).ClaimFee,"As before, when the program owns the claims.");
		}

		///<summary>Bug 24: with the setting off the OpenPMS API writes the claims, but the program still makes 837s, for a claim's validation: each wrote the fee to the claim.</summary>
		[TestMethod]
		public void AFeeThatDiffers_IsNotWritten_WithTheSettingOff() {
			ApiClaims.FuncIsSendingTheApisOverride=() => true;
			foreach(ElectronicClaimFormat electronicClaimFormat in new[] { ElectronicClaimFormat.x837D_5010_dental }) {
				Clearinghouse clearinghouse=InsertClearinghouse(EclaimsCommBridge.ClaimConnect,electronicClaimFormat);
				Claim claim=InsertClaim(feeOff:12.5);
				string fee=(claim.ClaimFee-12.5).ToString("0.##",System.Globalization.CultureInfo.InvariantCulture);
				string text="";
				WhileTheApiKeeps(() => text=x837Controller.GenerateBatch(clearinghouse,new List<ClaimSendQueueItem> { GetQueueItem(claim.ClaimNum) },41,EnumClaimMedType.Dental));
				StringAssert.Contains(text,"*"+fee+"*");
				Assert.AreEqual(claim.ClaimFee,Claims.GetClaim(claim.ClaimNum).ClaimFee,electronicClaimFormat.ToString());
				x837Controller.GenerateBatch(clearinghouse,new List<ClaimSendQueueItem> { GetQueueItem(claim.ClaimNum) },42,EnumClaimMedType.Dental);
				Assert.AreEqual(claim.ClaimFee-12.5,Claims.GetClaim(claim.ClaimNum).ClaimFee,"As before, when the program owns the claims.");
			}
		}
		#endregion Every connection, the same bytes

		#region What does not go
		///<summary>A connection that is still set to 4010: refused by its name before a number is taken or the API is asked, whoever keeps the claims; Insurance Claims says it before anybody selects one.</summary>
		[TestMethod]
		public void AConnectionOf4010_IsRefusedByItsName_AndNothingIsWritten() {
			Clearinghouse clearinghouse=InsertClearinghouse(EclaimsCommBridge.None,ElectronicClaimFormat.x837D_4010);
			Claim claim=InsertClaim();
			WhileTheApiKeeps(() => Assert.IsFalse(Send(clearinghouse,null,claim)));
			Assert.AreEqual(0,_api.ListSends.Count);
			Assert.IsFalse(Send(clearinghouse,null,claim));
			Assert.AreEqual(2,_listShown.Count(x => x.Contains(ClaimFormat4010.GetText(clearinghouse))),string.Join("|",_listShown));
			StringAssert.Contains(ClaimFormat4010.GetText(clearinghouse),clearinghouse.Description.Trim());
			Assert.AreEqual("W",Claims.GetClaim(claim.ClaimNum).ClaimStatus);
			Assert.AreEqual(0,Etranss.GetAllForOneClaim(claim.ClaimNum).Count);
			Assert.AreEqual(0,Directory.GetFiles(_kit.ExportPath).Length);
			Assert.AreEqual(ClaimFormat4010.GetText(clearinghouse),ClaimFormat4010.GetMissingInfo(clearinghouse,"(validated when selected)"));
			clearinghouse.Eformat=ElectronicClaimFormat.x837D_5010_dental;
			Assert.AreEqual("(validated when selected)",ClaimFormat4010.GetMissingInfo(clearinghouse,"(validated when selected)"));
		}

		[TestMethod]
		public void ARefusal_ALostAnswer_AndAnUnreachableVendor_AreTold_AndWriteNothing() {
			Clearinghouse clearinghouse=InsertClearinghouse(EclaimsCommBridge.ClaimConnect);
			foreach((string answer,string result,string reason) in new[] { ("Status=2&ErrorMessage=Synthetic refusal","NotSent","Cannot upload at this time. Synthetic refusal"),
				("lost","Unknown","The operation has timed out."),("Status=9&ErrorMessage=","Unknown","The answer to the upload does not say whether it was taken.") })
			{
				Claim claim=InsertClaim();
				StandInForVendors(answer);
				ClaimLaunchReport claimLaunchReport=new ClaimLaunchReport();
				WhileTheApiKeeps(() => Assert.IsFalse(Send(clearinghouse,claimLaunchReport,claim)));
				FinishLegacyClaimSendRequest finish=_api.ListSends.Last().ListFinishes.Single();
				Assert.AreEqual((result,reason),(finish.Result,finish.Reason));
				Assert.AreEqual(result=="Unknown",claimLaunchReport.IsUnconfirmed);
				Assert.AreEqual(0,LegacySendKit.GetNames(Path.Combine(_kit.ExportPath,ODEnvironment.MachineName)).Count,"No file that could go later.");
			}
		}

		///<summary>Bug 40, as released: the program owns the claims and hands them to the OpenPMS API's clearinghouse, whose answer is lost. "Error sending" was said, and they waited to be sent again.
		///</summary>
		[TestMethod]
		public void AsReleased_ALostAnswerOfTheApisConnection_IsInDoubt() {
			Clearinghouse clearinghouse=InsertClearinghouse(EclaimsCommBridge.OpenPmsApi);
			foreach((int status,string code,bool isInDoubt) in new[] { (409,"idempotency_in_progress",true),(409,"record_busy",true),(504,"gateway_timeout",true),(400,"not_x12",false),(503,"evidence_unavailable",false),
				(503,"a_code_of_later",true) })
			{
				Claim claim=InsertClaim();
				OpenPmsApiClearinghouse.FuncGetSessionForTests=() => throw FakeLegacySendApi.Refuse("submitClearinghouseBatch",status,code);
				try {
					_listShown.Clear();
					ClaimLaunchReport claimLaunchReport=new ClaimLaunchReport { FuncRunWaiting=(text,isCancelAllowed,messageCancel,action) => false };//staff stop waiting
					Assert.IsFalse(Send(clearinghouse,claimLaunchReport,claim));
					Assert.AreEqual(isInDoubt,claimLaunchReport.IsUnconfirmed,code);
					Assert.AreEqual(isInDoubt,UnconfirmedSends.GetForClaims(new List<long> { claim.ClaimNum }).ContainsKey(claim.ClaimNum),"Recorded, so that it is asked about before the next send.");
					StringAssert.StartsWith(_listShown.Single(),isInDoubt ? "It is not known" : "Error sending.");
					Assert.AreEqual("W",Claims.GetClaim(claim.ClaimNum).ClaimStatus);
				}
				finally {
					OpenPmsApiClearinghouse.FuncGetSessionForTests=null;
				}
			}
		}

		///<summary>The OpenPMS API has the batch of claims in doubt: they are marked as their send would have marked them, on the day of the try, the batch's other claims too; staff have nothing to do.
		///</summary>
		[TestMethod]
		public void AsReleased_ClaimsTheApiHas_AreMarkedAsSent() {
			Clearinghouse clearinghouse=InsertClearinghouse(EclaimsCommBridge.OpenPmsApi);
			foreach(bool isAckRead in new[] { true,false }) {
				Claim claim=InsertClaim();
				Claim claimSameBatch=InsertClaim();
				Claim claimReceived=InsertClaim();
				OpenPmsApiClearinghouse.FuncGetSessionForTests=() => throw new ProgramStopsException();
				try {
					Assert.ThrowsExactly<ProgramStopsException>(() => Send(clearinghouse,null,claim,claimSameBatch,claimReceived));
				}
				finally {
					OpenPmsApiClearinghouse.FuncGetSessionForTests=null;
				}
				List<long> listClaimNums=new List<long> { claim.ClaimNum,claimSameBatch.ClaimNum,claimReceived.ClaimNum };
				DataCore.NonQ("UPDATE etrans SET DateTimeTrans=DateTimeTrans-INTERVAL 2 DAY WHERE ClaimNum IN("+string.Join(",",listClaimNums)+")");
				DataCore.NonQ("UPDATE claim SET ClaimStatus='R' WHERE ClaimNum="+claimReceived.ClaimNum);//it was answered meanwhile
				List<Etrans> listEtrans=UnconfirmedSendsAtApi.GetDoubts(OpenPmsApiClaimDelivery.GetHistoryForClaims(listClaimNums),OpenPmsApiClaimDelivery.GetCommBridgeFromCache);
				Assert.AreEqual(3,listEtrans.Count);
				int batchNum=listEtrans[0].BatchNumber;
				OpenPmsDentalBusiness.Api.ClearinghouseBatch clearinghouseBatch=new OpenPmsDentalBusiness.Api.ClearinghouseBatch { BatchNum=9,AckCode="Accepted",AckReportNum=77,
					Claims=listClaimNums.Select(x => new OpenPmsDentalBusiness.Api.ClearinghouseBatchClaimsItem { ClaimNum=x }).ToList() };
				string ack="ISA*00*          *00*          *ZZ*SYNRECEIVER    *ZZ*SYNSENDER      *261225*1200*^*00501*000000009*0*T*:~GS*FA*SYNRECEIVER*SYNSENDER*20261225*1200*9*X*005010X231A1~"
					+"ST*999*0001*005010X231A1~AK1*HC*"+batchNum+"*005010X224A2~AK2*837*0001*005010X224A2~IK5*A~AK9*A*1*1*1~SE*6*0001~GE*1*9~IEA*1*000000009~";
				List<long> listAcksFiled=new List<long>();
				for(int i=0;i<2;i++) {//the second time, by another computer: nothing more
					UnconfirmedSendsAtApi unconfirmedSendsAtApi=new UnconfirmedSendsAtApi();
					unconfirmedSendsAtApi.AddTaken(clearinghouseBatch,listEtrans.FindAll(x => x.ClaimNum==claim.ClaimNum));//only this one was chosen to be sent
					Assert.AreEqual(0,unconfirmedSendsAtApi.MarkSent(isKeptByApi:false,x => isAckRead ? ack : throw FakeLegacySendApi.Away("getClearinghouseReportX12"),listAcksFiled.Add).Count);
				}
				foreach(Claim claimSent in new[] { claim,claimSameBatch }) {
					Claim claimNow=Claims.GetClaim(claimSent.ClaimNum);
					Assert.AreEqual(("S",DateTime.Today.AddDays(-2),DateTime.Today.AddDays(-2)),(claimNow.ClaimStatus,claimNow.DateSent.Date,claimNow.DateSentOrig.Date));
				}
				Assert.AreEqual("R",Claims.GetClaim(claimReceived.ClaimNum).ClaimStatus);
				List<Etrans> listEtransNow=OpenPmsApiClaimDelivery.GetHistoryForClaims(listClaimNums);
				Assert.IsTrue(listEtransNow.Count==3 && listEtransNow.All(x => x.Note=="" && x.BatchNumber==batchNum && x.EtransMessageTextNum!=0 && x.AckCode==(isAckRead ? "A" : "")));
				CollectionAssert.AreEqual(isAckRead ? new long[] { 77 } : new long[0],listAcksFiled);
				Assert.AreEqual(0,UnconfirmedSends.GetForClaims(listClaimNums).Count);
			}
		}

		///<summary>The program stops during the first try, or while it asks again: the doubt is recorded by then, so the claims are not simply sent again. Once the answer is sure, it goes.</summary>
		[TestMethod]
		public void AsReleased_TheDoubtIsRecorded_BeforeTheHandOver() {
			Clearinghouse clearinghouse=InsertClearinghouse(EclaimsCommBridge.OpenPmsApi);
			Claim claim=InsertClaim();
			ClaimLaunchReport claimLaunchReport=new ClaimLaunchReport();
			List<OpenPmsDentalBusiness.Api.ApiException> listAnswers=new List<OpenPmsDentalBusiness.Api.ApiException>();
			OpenPmsApiClearinghouse.FuncGetSessionForTests=() => {
				OpenPmsDentalBusiness.Api.ApiException apiException=listAnswers[0];
				listAnswers.RemoveAt(0);
				throw apiException;
			};
			OpenPmsDentalBusiness.Api.ApiException Answer(int status,string code) => FakeLegacySendApi.Refuse("submitClearinghouseBatch",status,code);
			bool IsAsked() => UnconfirmedSends.GetQuestion(new List<ClaimSendQueueItem> { GetQueueItem(claim.ClaimNum) })!="";
			try {
				Func<OpenPmsDentalBusiness.Api.ApiSession>? funcGetSession=OpenPmsApiClearinghouse.FuncGetSessionForTests;
				OpenPmsApiClearinghouse.FuncGetSessionForTests=() => throw new ProgramStopsException();
				Assert.ThrowsExactly<ProgramStopsException>(() => Send(clearinghouse,null,claim));
				Assert.IsTrue(IsAsked());
				//It is the API's to say, not staff's: its batch is found by its number.
				Etrans etrans=UnconfirmedSendsAtApi.GetDoubts(OpenPmsApiClaimDelivery.GetHistoryForClaims(new List<long> { claim.ClaimNum }),OpenPmsApiClaimDelivery.GetCommBridgeFromCache).Single();
				Assert.AreEqual((claim.ClaimNum,41),(etrans.ClaimNum,etrans.BatchNumber));
				DataCore.NonQ("DELETE FROM etrans WHERE ClaimNum="+claim.ClaimNum);
				OpenPmsApiClearinghouse.FuncGetSessionForTests=funcGetSession;
				listAnswers.Add(Answer(504,"gateway_timeout"));
				claimLaunchReport.FuncRunWaiting=(text,isCancelAllowed,messageCancel,action) => throw new ProgramStopsException();
				Assert.ThrowsExactly<ProgramStopsException>(() => Send(clearinghouse,claimLaunchReport,claim));
				Assert.IsTrue(IsAsked());
				DataCore.NonQ("DELETE FROM etrans WHERE ClaimNum="+claim.ClaimNum);
				//The API refuses the batch in the end, or staff do not send it: it certainly did not go.
				OpenPmsDentalBusiness.Api.ApiException apiExceptionMayBe=Answer(409,"may_be_with_payer");
				apiExceptionMayBe.MayBeWithPayer=new[] { new OpenPmsDentalBusiness.Api.ProblemMayBeWithPayerItem { DeliveryNum=88,ClaimNum=claim.ClaimNum,ClaimIdentifier="SYN" } };
				//A refusal without a code is not the API's: asked again.
				foreach(OpenPmsDentalBusiness.Api.ApiException apiExceptionLast in new[] { Answer(409,"batch_number_in_use"),apiExceptionMayBe }) {
					listAnswers.AddRange(new[] { Answer(504,"gateway_timeout"),Answer(404,""),apiExceptionLast });
					bool isAskedMeanwhile=false;
					claimLaunchReport=new ClaimLaunchReport { FuncAskWarning=x => false,FuncRunWaiting=(text,isCancelAllowed,messageCancel,action) => {
						isAskedMeanwhile=IsAsked();
						action();
						return true;
					} };
					Assert.IsFalse(Send(clearinghouse,claimLaunchReport,claim));
					Assert.AreEqual((true,false,false,0),(isAskedMeanwhile,IsAsked(),claimLaunchReport.IsUnconfirmed,listAnswers.Count));
				}
			}
			finally {
				OpenPmsApiClearinghouse.FuncGetSessionForTests=null;
			}
		}

		#region WebMD as released
		private Clearinghouse InsertWebMD() {
			Clearinghouse clearinghouse=InsertClearinghouse(EclaimsCommBridge.WebMD);
			clearinghouse.ClientProgram=Path.Combine(_kit.Folder,"synthetic client.exe");
			File.WriteAllText(clearinghouse.ClientProgram,"never started");
			return clearinghouse;
		}

		///<summary>What keeps a batch out of the folder is told as any other failure, never in a message box of its own: a predetermination is sent on a thread without a window.</summary>
		[TestMethod]
		public void WebMD_AFolderThatCannotBeUsed_IsToldAsAnyFailure() {
			Clearinghouse clearinghouse=InsertWebMD();
			Claim claim=InsertClaim();
			using(ClaimExportFolder.Hold(_kit.ExportPath,out bool isInUse)) {
				Assert.IsFalse(isInUse);
				Assert.IsFalse(Send(clearinghouse,null,claim));
			}
			StringAssert.StartsWith(_listShown.Single(),"Error sending.\r\nAnother computer is sending claims");
			Assert.AreEqual(0,LegacySendKit.GetNames(_kit.ExportPath).Count);
			//The folder is away.
			_listShown.Clear();
			clearinghouse.ExportPath=Path.Combine(_kit.Folder,"gone");
			Assert.IsFalse(Send(clearinghouse,null,claim));
			StringAssert.StartsWith(_listShown.Single(),"Error sending.\r\n");
			Assert.IsFalse(Directory.Exists(clearinghouse.ExportPath),"It is not made.");
			//Its file cannot be written: the folder is free again before anybody reads so.
			clearinghouse.ExportPath=_kit.ExportPath;
			Clearinghouse clearinghouseDb=Clearinghouses.GetClearinghouse(clearinghouse.ClearinghouseNum);
			int batchNumNext=PIn.Int(DataCore.GetTable("SELECT LastBatchNumber FROM clearinghouse WHERE ClearinghouseNum="+clearinghouseDb.ClearinghouseNum).Rows[0][0].ToString())+1;
			Directory.CreateDirectory(Path.Combine(_kit.ExportPath,"claims"+batchNumNext+".txt"));
			List<bool> listInUse=new List<bool>();
			Assert.IsFalse(Eclaims.SendBatch(clearinghouse,new List<ClaimSendQueueItem> { GetQueueItem(claim.ClaimNum) },EnumClaimMedType.Dental,null,null,x => {
				ClaimExportFolder.Hold(_kit.ExportPath,out bool isInUse)?.Dispose();
				listInUse.Add(isInUse);
			},isAutomatic:true));
			CollectionAssert.AreEqual(new[] { false },listInUse);
			Assert.AreEqual("W",Claims.GetClaim(claim.ClaimNum).ClaimStatus);
		}

		///<summary>The automatic retrieval while another computer sends: nothing was retrieved, so it is still time at the next turn, not the next day.</summary>
		[TestMethod]
		public void WebMD_AnAutomaticRetrievalThatFindsTheFolderInUse_IsDueAgain() {
			Clearinghouse clearinghouse=InsertWebMD();
			DataCore.NonQ("UPDATE clearinghouse SET ClientProgram='"+POut.String(clearinghouse.ClientProgram)+"' WHERE ClearinghouseNum="+clearinghouse.ClearinghouseNum);
			Clearinghouses.RefreshCache();
			string[] arrayPrefs={ "ClearinghouseDefaultDent","ClaimReportReceiveInterval","ClaimReportReceiveLastDateTime" };
			Dictionary<string,string> dictOld=arrayPrefs.ToDictionary(x => x,x => DataCore.GetTable("SELECT ValueString FROM preference WHERE PrefName='"+x+"'").Rows[0][0].ToString()!);
			void SetPref(string name,string value) => DataCore.NonQ("UPDATE preference SET ValueString='"+POut.String(value)+"' WHERE PrefName='"+name+"'");
			string GetLast() => DataCore.GetTable("SELECT ValueString FROM preference WHERE PrefName='ClaimReportReceiveLastDateTime'").Rows[0][0].ToString()!;
			int countRuns=0;
			WebMD.FuncRunForTests=x => {
				countRuns++;
				return 0;
			};
			try {
				SetPref("ClearinghouseDefaultDent",clearinghouse.ClearinghouseNum.ToString());
				SetPref("ClaimReportReceiveInterval","0");
				SetPref("ClaimReportReceiveLastDateTime","2026-12-01 08:00:00");
				Prefs.RefreshCache();
				using(ClaimExportFolder.Hold(_kit.ExportPath,out bool isInUse)) {
					Clearinghouses.RetrieveReportsAutomatic(false,x => x.ClearinghouseNum!=clearinghouse.ClearinghouseNum);
				}
				Assert.AreEqual((0,"2026-12-01 08:00:00"),(countRuns,GetLast()));
				Assert.IsTrue(Clearinghouses.IsTimeToRetrieveReportsAutomatic());
				Clearinghouses.RetrieveReportsAutomatic(false,x => x.ClearinghouseNum!=clearinghouse.ClearinghouseNum);
				Assert.AreEqual(1,countRuns);
				Assert.IsFalse(Clearinghouses.IsTimeToRetrieveReportsAutomatic(),"Once.");
			}
			finally {
				foreach(KeyValuePair<string,string> pair in dictOld) {
					SetPref(pair.Key,pair.Value);
				}
				Prefs.RefreshCache();
			}
		}
		#endregion WebMD as released

		///<summary>The checks that need no number come before the API is asked.</summary>
		[TestMethod]
		public void WhatIsWrongWithTheSetup_IsSaid_BeforeTheApiIsAsked() {
			Claim claim=InsertClaim();
			Clearinghouse clearinghouseNoFolder=InsertClearinghouse(EclaimsCommBridge.Renaissance,ElectronicClaimFormat.Renaissance);
			clearinghouseNoFolder.ExportPath=Path.Combine(_kit.Folder,"gone")+"\\";
			Clearinghouse clearinghouseRecs=InsertClearinghouse(EclaimsCommBridge.RECS);
			//No file is made for a connection that takes the claims from one: "sent" was said, and nothing had gone.
			foreach(EclaimsCommBridge eclaimsCommBridge in new[] { EclaimsCommBridge.None,EclaimsCommBridge.PostnTrack,EclaimsCommBridge.Inmediata,EclaimsCommBridge.WebMD,EclaimsCommBridge.ClaimConnect,
				EclaimsCommBridge.MercuryDE })
			{
				_listShown.Clear();
				Clearinghouse clearinghouseNoFile=InsertClearinghouse(eclaimsCommBridge);
				clearinghouseNoFile.IsClaimExportAllowed=false;
				WhileTheApiKeeps(() => Assert.IsFalse(Send(clearinghouseNoFile,null,claim)));
				StringAssert.EndsWith(_listShown.Single(),Eclaims.TextNoFile);
			}
			foreach((Clearinghouse clearinghouse,string text) in new[] { (clearinghouseNoFolder,"Go to Setup"),(InsertClearinghouse(EclaimsCommBridge.None,ElectronicClaimFormat.None),"has no claim format"),
				(InsertClearinghouse(EclaimsCommBridge.BCBSGA),"was removed from Open PMS - Dental"),(InsertClearinghouse(EclaimsCommBridge.ITRANS,ElectronicClaimFormat.Canadian),"Cannot send Canadian claims"),
				(InsertClearinghouse(EclaimsCommBridge.Ramq,ElectronicClaimFormat.Ramq),"does not send to Canada's claim network") })
			{
				_listShown.Clear();
				WhileTheApiKeeps(() => Assert.IsFalse(Send(clearinghouse,null,claim)));
				StringAssert.Contains(_listShown.Single(),text);
			}
			//An API put back to an older version since the sign-in.
			_listShown.Clear();
			_api.IsLegacySendingServed=false;
			Clearinghouse clearinghouseEds=InsertClearinghouse(EclaimsCommBridge.EDS);
			WhileTheApiKeeps(() => Assert.IsFalse(Send(clearinghouseEds,null,claim)));
			StringAssert.Contains(_listShown.Single(),"needs a newer OpenPMS API for claims");
			_api.IsLegacySendingServed=true;
			File.WriteAllText(Path.Combine(_kit.ExportPath,"ecs.txt"),"the claims before it, not sent yet");
			WhileTheApiKeeps(() => Assert.IsFalse(Send(clearinghouseRecs,null,claim)));
			Assert.AreEqual(0,_api.CountCalls);
			Assert.AreEqual("the claims before it, not sent yet",File.ReadAllText(Path.Combine(_kit.ExportPath,"ecs.txt")));
		}

		///<summary>Bug 39: Dutch claims, a file each: the second one failed, and the first one's file stayed although both claims were sent again.</summary>
		[TestMethod]
		public void Dutch_ABatchThatFailsHalfWay_LeavesNoFile() {
			Clearinghouse clearinghouse=InsertClearinghouse(EclaimsCommBridge.None,ElectronicClaimFormat.Dutch);
			foreach(bool isApiKeeping in new[] { false,true }) {
				Claim claim1=InsertClaim();
				Claim claim2=InsertClaim();
				string pathInTheWay=Path.Combine(_kit.ExportPath,"claims"+claim2.ClaimNum+".txt");
				Directory.CreateDirectory(pathInTheWay);//so its file cannot be written
				_isApiKeeping=isApiKeeping;
				Assert.IsFalse(Send(clearinghouse,null,claim1,claim2));
				_isApiKeeping=false;
				Assert.AreEqual(0,LegacySendKit.GetNames(_kit.ExportPath).Count,"api keeps: "+isApiKeeping);
				Assert.AreEqual("W",Claims.GetClaim(claim1.ClaimNum).ClaimStatus);
				Directory.Delete(pathInTheWay);
			}
			Assert.AreEqual("NotSent",_api.ListSends.Single().Answer.State);
		}

		///<summary>Bug 38: an X12 file that was cut short stayed in the folder, for the vendor's program to take, while its claims were sent again.</summary>
		[TestMethod]
		public void AFileThatCannotBeWritten_IsNotSent() {
			Clearinghouse clearinghouse=InsertClearinghouse(EclaimsCommBridge.None);
			Directory.CreateDirectory(Path.Combine(_kit.ExportPath,"claims41.txt"));
			Claim claim=InsertClaim();
			WhileTheApiKeeps(() => Assert.IsFalse(Send(clearinghouse,null,claim)));
			Assert.AreEqual("NotSent",_api.ListSends.Single().Answer.State);
			Assert.AreEqual(1,_listShown.Count);
			string source=File.ReadAllText(Path.Combine(FindRoot(),"OpenPmsDentalBusiness","Eclaims","x837Controller.cs")).Replace("\r\n","\n");
			StringAssert.Contains(source,"legacyFileFound==LegacyFileFound.NotKnown) {//LEGACY-SEND, bug 38","No disk is filled here: what follows a file cut short is looked for in the source.");
		}

		private static string FindRoot() {
			DirectoryInfo directoryInfo=new DirectoryInfo(AppContext.BaseDirectory);
			while(!File.Exists(Path.Combine(directoryInfo.FullName,"OpenDental.sln"))) {
				directoryInfo=directoryInfo.Parent!;
			}
			return directoryInfo.FullName;
		}

		///<summary>A stop after the vendor had it: the claim waits in the database as if it had never gone, so only the API keeps it from going again. A person's question about it is not asked
		///as well, but one from before the API kept the claims is.</summary>
		[TestMethod]
		public void AClaimInDoubt_IsRefusedByTheApi_AndAnOlderDoubtIsAsked() {
			Clearinghouse clearinghouse=InsertClearinghouse(EclaimsCommBridge.EDS);
			Claim claim=InsertClaim();
			Claim claimOlder=InsertClaim();
			foreach(Claim claimDoubt in new[] { claim,claimOlder }) {//the API's note begins with the same words as the program's
				UnconfirmedSends.Record(clearinghouse.HqClearinghouseNum,new List<ClaimSendQueueItem> { GetQueueItem(claimDoubt.ClaimNum) },EtransType.ClaimSent,40,"ISA*SYNTHETIC~","Synthetic.",1);
			}
			StandInForVendors("lost");
			WhileTheApiKeeps(() => {
				Assert.IsFalse(Send(clearinghouse,null,claim));
				List<ClaimSendQueueItem> listClaimSendQueueItems=new List<ClaimSendQueueItem> { GetQueueItem(claim.ClaimNum),GetQueueItem(claimOlder.ClaimNum) };
				string question=UnconfirmedSends.GetQuestion(listClaimSendQueueItems,LegacySender.GetClaimNumsOpen);
				StringAssert.Contains(question,GetQueueItem(claimOlder.ClaimNum).PatName);
				Assert.IsFalse(question.Contains(listClaimSendQueueItems[0].PatName));
				_api.ActionBefore=x => throw FakeLegacySendApi.Away(x);
				StringAssert.Contains(UnconfirmedSends.GetQuestion(listClaimSendQueueItems,LegacySender.GetClaimNumsOpen),listClaimSendQueueItems[0].PatName,"The API away: asked.");
				_api.ActionBefore=null;
			});
			_api.CountCalls=0;
			StringAssert.Contains(UnconfirmedSends.GetQuestion(new List<ClaimSendQueueItem> { GetQueueItem(claim.ClaimNum) },LegacySender.GetClaimNumsOpen),"It is not known");
			Assert.AreEqual(0,_api.CountCalls,"When the program owns the claims, the API is not asked.");
		}

		[TestMethod]
		public void APredetermination_IsAskedAndLoggedThroughTheApi_AndNotSentAgainInDoubt() {
			Clearinghouse clearinghouse=InsertClearinghouse(EclaimsCommBridge.ClaimConnect);
			Claim claim=InsertClaim("PreAuth");
			PredetCheck SendIt() => PredetPreAuths.SendChecked(Claims.GetClaim(claim.ClaimNum),clearinghouse,GetQueueItem(claim.ClaimNum));
			WhileTheApiKeeps(() => {
				StandInForVendors("Status=2&ErrorMessage=Synthetic refusal");
				Assert.AreEqual(PredetReasons.SEND_FAILED,SendIt().Reason);
				StandInForVendors("lost");
				Assert.AreEqual(PredetReasons.MAY_HAVE_BEEN_SENT,SendIt().Reason);
				_listReceived.Clear();
				StandInForVendors("Status=0&ErrorMessage=");
				Assert.AreEqual(PredetReasons.MAY_HAVE_BEEN_SENT,SendIt().Reason,"The API refuses it while nobody knows.");
				Assert.AreEqual(0,_listReceived.Count);
				_api.Settle(claim.ClaimNum,isSent:false);
				Assert.IsFalse(SendIt().IsProblem);
				Assert.AreEqual("Predetermination",_api.ListSends.Last().Request.Context);
			});
		}
		#endregion What does not go

		#region Requests
		private class ValidationHandler:HttpMessageHandler {
			public HttpStatusCode Status=HttpStatusCode.OK;
			public string Asked="";

			protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage httpRequestMessage,CancellationToken cancellationToken) {
				Asked=httpRequestMessage.Content!.ReadAsStringAsync(cancellationToken).GetAwaiter().GetResult();
				return Task.FromResult(new HttpResponseMessage(Status) { Content=new StringContent(
					"<soap:Envelope xmlns:soap=\"http://schemas.xmlsoap.org/soap/envelope/\"><soap:Body><ns:validateClaimResponse xmlns:ns=\""+DwsSoapClient.Namespace+"\">"
					+"<return><cm:Status xmlns:cm=\"dxci.common\" code=\"0\" description=\"Approved\"/><Content>"+X277+"</Content></return></ns:validateClaimResponse></soap:Body></soap:Envelope>",
					Encoding.UTF8,"text/xml") });
			}
		}

		private const string X277="ISA*00*          *00*          *ZZ*SYN            *ZZ*SYN            *261201*1200*^*00501*000000001*0*T*:~GS*HN*SYN*SYN*20261201*1200*1*X*005010X214~ST*277*0001~STC*A1:20*20261201*WQ*100~SE*3*0001~GE*1*1~IEA*1*000000001~";

		///<summary>ClaimConnect's validation, that every attachment window and Edit Claim make: the number and the row are the API's.</summary>
		[TestMethod]
		public void AValidation_HasTheApisNumber_AndItsAnswerIsRecordedThere() {
			Clearinghouse clearinghouse=InsertClearinghouse(EclaimsCommBridge.ClaimConnect);
			DataCore.NonQ("UPDATE preference SET ValueString='"+clearinghouse.ClearinghouseNum+"' WHERE PrefName='ClearinghouseDefaultDent'");
			Prefs.RefreshCache();
			Claim claim=InsertClaim(feeOff:3);
			DataCore.NonQ("UPDATE carrier INNER JOIN insplan ON insplan.CarrierNum=carrier.CarrierNum SET carrier.ElectID='SYN01' WHERE insplan.PlanNum="+claim.PlanNum);
			Carriers.RefreshCache();
			ValidationHandler validationHandler=new ValidationHandler();
			SoapCaller.HttpHandlerForTests=validationHandler;
			WhileTheApiKeeps(() => {
				ClaimConnect.ValidateClaim(claim,true);
				Assert.AreEqual(("ClaimValidation",claim.ClaimNum,clearinghouse.HqClearinghouseNum,(bool?)null),(_api.ListRequests.Single().Begin.Kind,_api.ListRequests.Single().Begin.ClaimNum,
					_api.ListRequests.Single().Begin.ClearinghouseNum,_api.ListRequests.Single().Begin.NeedsBatchNumber));
				Assert.AreEqual(("Answered","ClaimConnect",X277),(_api.ListRequests.Single().Finish!.Result,_api.ListRequests.Single().Finish!.RequestType,_api.ListRequests.Single().Finish!.ResponseText));
				StringAssert.Contains(validationHandler.Asked,"*000000041*","The interchange has the API's number.");
				//A failure to record does not hide the answer; one to begin stops it, as nothing could be sent either.
				_api.ActionBefore=x => {
					if(x=="finishLegacyRequest") {
						throw FakeLegacySendApi.Away(x);
					}
				};
				Assert.IsNotNull(ClaimConnect.ValidateClaim(claim,true));
				_api.ActionBefore=x => throw FakeLegacySendApi.Away(x);
				Assert.ThrowsExactly<ODException>(() => ClaimConnect.ValidateClaim(claim,true));
				_api.ActionBefore=null;
				//XConnect: the answer and what was asked; without an answer, that none came.
				XConnect.LogValidation(claim,clearinghouse,"{\"claim\":{}}","{\"status\":{\"code\":0}}");
				Assert.AreEqual((false,"Answered","XConnect","{\"claim\":{}}"),(_api.ListRequests.Last().Begin.NeedsBatchNumber,_api.ListRequests.Last().Finish!.Result,
					_api.ListRequests.Last().Finish!.RequestType,_api.ListRequests.Last().Finish!.MessageText));
				XConnect.LogValidation(claim,clearinghouse,"{}",null);
				Assert.AreEqual(("Failed",(string?)null),(_api.ListRequests.Last().Finish!.Result,_api.ListRequests.Last().Finish!.ResponseText));
			});
			//When the program owns the claims, it writes them itself, as before.
			int count=_api.ListRequests.Count;
			ClaimConnect.ValidateClaim(claim,true);
			Assert.IsNotNull(XConnect.LogValidation(claim,clearinghouse,"{}","{}"));
			Assert.AreEqual(count,_api.ListRequests.Count);
			Assert.AreEqual(3,Etranss.GetAllForOneClaim(claim.ClaimNum).Count);
		}

		///<summary>Canada comes later: no message to its network begins, so no row is written and none of its numbers used.</summary>
		[TestMethod]
		public void CanadasMessages_AreRefused_WhereTheyBegin() {
			Claim claim=InsertClaim();
			foreach(EtransType etransType in new[] { EtransType.Claim_CA,EtransType.ClaimCOB_CA,EtransType.Predeterm_CA,EtransType.ClaimReversal_CA,EtransType.Eligibility_CA,EtransType.RequestOutstand_CA,
				EtransType.RequestPay_CA,EtransType.RequestSumm_CA,EtransType.Claim_Ramq })
			{
				Etrans etrans=new Etrans { Etype=etransType,ClaimNum=claim.ClaimNum,PatNum=claim.PatNum };
				foreach(bool isSendingTheApis in new[] { false,true }) {//by who keeps the claims, whoever sends them
					ApiClaims.FuncIsSendingTheApisOverride=() => isSendingTheApis;
					WhileTheApiKeeps(() => Assert.AreEqual(ClaimsLegacySetting.TextCanadaNotSent,Assert.ThrowsExactly<ApplicationException>(() => Etranss.SetCanadianEtransFields(etrans)).Message,
						etransType+" "+isSendingTheApis));
				}
				Assert.AreNotEqual(0,Etranss.SetCanadianEtransFields(etrans).OfficeSequenceNumber,"As before otherwise.");
			}
			WhileTheApiKeeps(() => Etranss.SetCanadianEtransFields(new Etrans { Etype=EtransType.ClaimSent }));
		}

		///<summary>With the setting off a claim of Canada's went on to the API, which knows none of its rules, and Edit Claim's send wrote the area itself. Nothing is asked, sent or written.</summary>
		[TestMethod]
		public void CanadasClaims_AreRefused_WhenTheApiKeepsAndSends() {
			Claim claim=InsertClaim();
			foreach((EclaimsCommBridge eclaimsCommBridge,ElectronicClaimFormat electronicClaimFormat) in new[] { (EclaimsCommBridge.ITRANS,ElectronicClaimFormat.Canadian),
				(EclaimsCommBridge.Ramq,ElectronicClaimFormat.Ramq) })
			{
				Clearinghouse clearinghouse=InsertClearinghouse(eclaimsCommBridge,electronicClaimFormat);
				Assert.AreEqual("",ClaimsLegacySetting.GetCanadaSendRefusal(clearinghouse),"The program keeps the claims: as before.");
				ApiClaims.FuncIsSendingTheApisOverride=() => true;
				_listShown.Clear();
				WhileTheApiKeeps(() => {
					Assert.AreEqual(ClaimsLegacySetting.TextCanadaNotSent,ClaimsLegacySetting.GetCanadaSendRefusal(clearinghouse));
					Assert.IsFalse(Send(clearinghouse,null,claim));
				});
				Assert.AreEqual(ClaimsLegacySetting.TextCanadaNotSent,_listShown.Single());
				ApiClaims.FuncIsSendingTheApisOverride=() => false;
				WhileTheApiKeeps(() => Assert.AreEqual(ClaimsLegacySetting.TextCanadaNotSent,ClaimsLegacySetting.GetCanadaSendRefusal(clearinghouse)));
			}
			Clearinghouse clearinghouseOther=InsertClearinghouse(EclaimsCommBridge.EDS);
			WhileTheApiKeeps(() => Assert.AreEqual("",ClaimsLegacySetting.GetCanadaSendRefusal(clearinghouseOther)));
			WhileTheApiKeeps(() => Assert.AreEqual("",ClaimsLegacySetting.GetCanadaSendRefusal(null)));
		}
		#endregion Requests

		#region The two rows
		///<summary>Without the second row, a database of an earlier version: with the setting on the API is not even looked for. With it, nothing is written directly any more.</summary>
		[TestMethod]
		public void TheRows_DecideWhoseTheAreaIs_AndWhoSends() {
			ApiRouting.FuncIsRoutedOverride=null;
			ApiClaims.FuncIsSendingTheApisOverride=null;
			string? legacyOld=ForkSettings.GetCachedOrDefault(ClaimsLegacySetting.KEY_LEGACY,null);
			string? sendingOnlyOld=ForkSettings.GetCachedOrDefault(ClaimsLegacySetting.KEY_SENDING_ONLY,null);
			Assert.AreEqual("1",sendingOnlyOld,"Fork step 2026123001 writes it (slice LS-8).");
			try {
				foreach(string? sendingOnly in new string?[] { null,"0","","x" }) {
					foreach(string? legacy in new string?[] { null,"1","" }) {
						SetRow(ClaimsLegacySetting.KEY_LEGACY,legacy);
						SetRow(ClaimsLegacySetting.KEY_SENDING_ONLY,sendingOnly);
						Assert.AreEqual(ClaimsSender.Program,ApiClaims.GetSender());
						Assert.IsFalse(ApiClaims.IsClaimsAreaServed() || ApiClaims.IsProgramSendingForApi() || ApiClaims.IsClaimsAreaServedKept() || ApiClaims.IsSendingTheApisKept());
						Assert.AreEqual("",ClaimsLegacySetting.GetCanadaRefusal(ClaimsLegacySetting.GetOwner(),"en-CA"));
					}
				}
				SetRow(ClaimsLegacySetting.KEY_SENDING_ONLY,"1");
				SetRow(ClaimsLegacySetting.KEY_LEGACY,null);
				Assert.AreEqual(ClaimsSender.Program,ApiClaims.GetSender(),"Without the setting's own row nothing is the API's, as the API reads it.");
				SetRow(ClaimsLegacySetting.KEY_LEGACY,"1");
				Assert.IsTrue(ApiClaims.IsProgramSendingForApi());
				Assert.ThrowsExactly<ApiAreaUnavailableException>(() => ApiClaims.GetSender(),"No API address in the tests: refused, never written directly.");
				Assert.ThrowsExactly<ApiAreaUnavailableException>(() => ApiClaims.IsClaimsAreaServed());
				Assert.IsTrue(OpenPmsApiClearinghouse.IsClaimsAreaTheApis());
				StringAssert.Contains(ClaimsLegacySetting.GetCanadaRefusal(ClaimsLegacySetting.GetOwner(),"fr-CA"),"does not start on a computer set to Canada");
				Assert.AreEqual("",ClaimsLegacySetting.GetCanadaRefusal(ClaimsLegacySetting.GetOwner(),"en-US"));
				Claim claim=InsertClaim();
				string written=GetWritten();
				Assert.IsFalse(Send(InsertClearinghouse(EclaimsCommBridge.EDS),null,claim));
				Assert.AreEqual(1,_listShown.Count);
				Assert.AreEqual(0,_api.CountCalls);
				Assert.AreEqual(Regex.Replace(written,"clearinghouse=[^ ]*",""),Regex.Replace(GetWritten(),"clearinghouse=[^ ]*",""));
				SetRow(ClaimsLegacySetting.KEY_LEGACY,"0");
				Assert.IsFalse(ApiClaims.IsProgramSendingForApi());
				Assert.AreEqual(ClaimsSender.Program,ApiClaims.GetSender(),"The setting off and no API address: as before.");
				Assert.AreEqual("",ClaimsLegacySetting.GetCanadaRefusal(ClaimsLegacySetting.GetOwner(),"en-CA"));
			}
			finally {
				SetRow(ClaimsLegacySetting.KEY_SENDING_ONLY,sendingOnlyOld);
				SetRow(ClaimsLegacySetting.KEY_LEGACY,legacyOld);
			}
		}

		///<summary>A setting that could not be read is not a setting that is missing: nothing is sent the old way, at any practice, and staff read why. What was read last holds while it is there.
		///</summary>
		[TestMethod]
		public void ASettingThatCannotBeRead_SendsNothing() {
			ApiRouting.FuncIsRoutedOverride=null;
			ApiClaims.FuncIsSendingTheApisOverride=null;
			Clearinghouse clearinghouse=InsertClearinghouse(EclaimsCommBridge.EDS);
			Claim claim=InsertClaim();
			string? legacyOld=ForkSettings.GetCachedOrDefault(ClaimsLegacySetting.KEY_LEGACY,null);
			int countPosts=0;
			ClaimHandOver.FuncPostForTests=(url,contentType,arrayBytes) => {
				countPosts++;
				return "<content><body>ok</body></content>";
			};
			string written=GetWritten();
			DataCore.NonQ("ALTER TABLE forksetting RENAME COLUMN SettingValue TO SettingValueAway");//the table is there, and reading it fails
			try {
				Assert.AreEqual(ClaimsSender.Program,ApiClaims.GetSender(),"Read before.");
				ForkSettings.ClearCache();
				Assert.IsFalse(Send(clearinghouse,null,claim));
				Assert.AreEqual(ApiAreaUnavailableException.MakeClaimsSettingNotRead().Message,_listShown.Single());
				Assert.AreEqual((0,written),(countPosts,GetWritten()));
				Assert.ThrowsExactly<ApiAreaUnavailableException>(() => ApiClaims.IsClaimsAreaServed());
				Assert.ThrowsExactly<ApiAreaUnavailableException>(() => ApiClaims.IsProgramSendingForApi());
				Assert.ThrowsExactly<ODException>(() => LegacyRequests.IsUsed());
				Assert.IsTrue(OpenPmsApiClearinghouse.IsClaimsAreaTheApis());
				Assert.IsFalse(ApiClaims.IsClaimsAreaServedKept() || ApiClaims.IsSendingTheApisKept());
				Assert.ThrowsExactly<ApiAreaUnavailableException>(() => Etranss.SetCanadianEtransFields(new Etrans { Etype=EtransType.Claim_CA,ClaimNum=claim.ClaimNum,PatNum=claim.PatNum }));
				Assert.AreEqual("",ClaimsLegacySetting.GetCanadaRefusal(ClaimsLegacySetting.TryGetOwner(),"en-CA"));
			}
			finally {
				DataCore.NonQ("ALTER TABLE forksetting RENAME COLUMN SettingValueAway TO SettingValue");
				ForkSettings.GetTableFromCache(true);
			}
			//No row at all is the released default.
			try {
				SetRow(ClaimsLegacySetting.KEY_LEGACY,null);
				Assert.AreEqual(ClaimsAreaOwner.Program,ClaimsLegacySetting.GetOwner());
			}
			finally {
				SetRow(ClaimsLegacySetting.KEY_LEGACY,legacyOld);
			}
		}

		///<summary>With the second row the heartbeat goes through the API with this program's version; when the API is away it is written here, so that the computer is still seen as running.
		///</summary>
		[TestMethod]
		public void TheHeartbeat_IsWrittenHere_WhenTheVersionCannotBeSaid() {
			ApiRouting.FuncIsRoutedOverride=x => false;
			int countAsked=0;
			OpenPmsDentalBusiness.Api.Rows.ApiRows.FuncGetSessionOverride=() => {
				countAsked++;
				throw FakeLegacySendApi.Away("recordComputerHeartbeat");
			};
			string GetFresh() => DataCore.GetTable("SELECT COUNT(*) FROM computer WHERE CompName='WORKSTATION-1' AND LastHeartBeat>NOW()-INTERVAL 1 MINUTE").Rows[0][0].ToString()!;
			try {
				foreach(string? sendingOnly in new[] { null,"1" }) {
					SetRow(ClaimsLegacySetting.KEY_SENDING_ONLY,sendingOnly);
					DataCore.NonQ("DELETE FROM computer WHERE CompName='WORKSTATION-1'");
					DataCore.NonQ("INSERT INTO computer (CompName,LastHeartBeat) VALUES('WORKSTATION-1','2026-12-01 08:00:00')");
					Computers.RefreshCache();
					Computers.UpdateHeartBeat("WORKSTATION-1",isStartup:false);
					Assert.AreEqual("1",GetFresh());
					Assert.AreEqual(sendingOnly==null ? 0 : 1,countAsked,"Not before the second row is there.");
				}
			}
			finally {
				OpenPmsDentalBusiness.Api.Rows.ApiRows.FuncGetSessionOverride=null;
				SetRow(ClaimsLegacySetting.KEY_SENDING_ONLY,null);
				DataCore.NonQ("DELETE FROM computer WHERE CompName='WORKSTATION-1'");
				Computers.RefreshCache();
			}
		}
		#endregion The two rows
	}
}
