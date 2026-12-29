// LEGACY-SEND, slice LS-0 (docs/port-notes/LEGACY-LS0.md) on the scratch database: what Eclaims.SendBatch writes and says when the program's own connection
// sent a batch, did not, or cannot know; the warning and the question on a claim that may have gone out; RAMQ, which cannot send; the dates of a claim
// sent again; ClaimConnect's reports. No vendor is contacted: ClaimConnect's posts and SOAP calls are answered here. Synthetic data only.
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
using System.Threading;
using System.Threading.Tasks;
using CodeBase;
using DataConnectionBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Eclaims;
using OpenPmsDentalBusiness.VendorDirect.DentalXChange;
using Shared.Tests;
using ApiRouting=OpenPmsDentalBusiness.Api.ApiRouting;//not the whole namespace: it has a Claim and an Etrans of its own
using PatPlanT=UnitTestsCore.PatPlanT;
using PredetCheck=OpenPmsDentalBusiness.Api.Workflow.PredetCheck;
using PredetReasons=OpenPmsDentalBusiness.Api.Workflow.PredetReasons;
using Task=System.Threading.Tasks.Task;

namespace BCLAIMTests {
	[TestClass]
	public class LegacySendDbTests {
		private LegacySendKit _kit=null!;
		private readonly List<string> _listShown=new List<string>();

		[TestInitialize]
		public void TestInitialize() {
			BClaimDb.Begin();
			ApiRouting.FuncIsRoutedOverride=x => false;//Legacy Open Dental claims: the program sends
			_kit=new LegacySendKit();
			_listShown.Clear();
			foreach(string key in new[] { DxcPartnerIdentity.KEY_CLIENT,DxcPartnerIdentity.KEY_SERVICE_ID }) {
				DataCore.NonQ("INSERT INTO forksetting (SettingKey,SettingValue) VALUES('"+key+"','SyntheticPartner') ON DUPLICATE KEY UPDATE SettingValue=VALUES(SettingValue)");
			}
			ForkSettings.GetTableFromCache(true);
		}

		[TestCleanup]
		public void TestCleanup() {
			SoapCaller.HttpHandlerForTests=null;
			ApiRouting.FuncIsRoutedOverride=null;
			_kit?.Dispose();
		}

		#region Synthetic data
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
			Clearinghouses.Insert(clearinghouse);
			Clearinghouses.RefreshCache();
			return Clearinghouses.OverrideFields(Clearinghouses.GetClearinghouse(clearinghouse.ClearinghouseNum),0);
		}

		private static Claim InsertClaim(string claimStatus="W",string claimType="P") {
			ClaimScenario scenario=ClaimScenario.Create();
			Claim claim=BClaimDb.CreateClaim(scenario.Patient_,scenario.PlanDental,scenario.InsSubNumDental,claimType,EnumClaimMedType.Dental,claimStatus,
				scenario.Procedure_.ProcDate);
			claim.ClaimIdentifier="SYN"+claim.ClaimNum;
			claim.ClaimFee=scenario.Procedure_.ProcFee;
			Claims.Update(claim);
			BClaimDb.CreateClaimProc(scenario.Procedure_,scenario.PlanDental,scenario.InsSubNumDental,claim.ClaimNum,ClaimProcStatus.NotReceived);
			return Claims.GetClaim(claim.ClaimNum);
		}

		private static ClaimSendQueueItem GetQueueItem(long claimNum) {
			return Claims.GetQueueList(claimNum,0,0).Single();
		}

		private bool Send(Clearinghouse clearinghouse,params Claim[] arrayClaims) {
			return Eclaims.SendBatch(clearinghouse,arrayClaims.Select(x => GetQueueItem(x.ClaimNum)).ToList(),EnumClaimMedType.Dental,null,null,_listShown.Add,isAutomatic:true);
		}

		private static List<Etrans> GetTransactions(long claimNum) {
			return Etranss.GetAllForOneClaim(claimNum).OrderBy(x => x.EtransNum).ToList();
		}

		///<summary>Answers ClaimConnect's sign-in, and its upload with funcUpload. listUploads gets what was uploaded.</summary>
		private static void AnswerClaimConnect(Func<string> funcUpload,List<string> listUploads) {
			ClaimHandOver.FuncPostForTests=(url,contentType,arrayBytes) => {
				string text=Encoding.ASCII.GetString(arrayBytes);
				if(text.StartsWith("Function=Auth",StringComparison.Ordinal)) {
					Assert.AreEqual("application/x-www-form-urlencoded",contentType);
					return "Status=0&GROUP=G&UserID=U&AuthenticationID=77&ErrorMessage=&AlertMessage=";
				}
				Assert.AreEqual("multipart/form-data; boundary=------------7d13e425b00d0",contentType);
				listUploads.Add(text);
				return funcUpload();
			};
		}
		#endregion Synthetic data

		#region ClaimConnect
		[TestMethod]
		public void ClaimConnect_Sent_AsBefore() {
			Clearinghouse clearinghouse=InsertClearinghouse(EclaimsCommBridge.ClaimConnect);
			Claim claim=InsertClaim();
			List<string> listUploads=new List<string>();
			AnswerClaimConnect(() => "Status=0&ErrorMessage=&Filename=x&Timestamp=y",listUploads);
			Assert.IsTrue(Send(clearinghouse,claim),string.Join("|",_listShown));
			Claim claimDb=Claims.GetClaim(claim.ClaimNum);
			Assert.AreEqual("S",claimDb.ClaimStatus);
			Etrans etrans=GetTransactions(claim.ClaimNum).Single();
			Assert.AreEqual(EtransType.ClaimSent,etrans.Etype);
			Assert.AreEqual("",etrans.Note);
			StringAssert.Contains(listUploads.Single(),EtransMessageTexts.GetMessageText(etrans.EtransMessageTextNum).Trim());
			StringAssert.Contains(listUploads.Single(),"filename=\""+Path.Combine(_kit.ExportPath,ODEnvironment.MachineName,"claims"+etrans.BatchNumber+".txt")+"\"");
			CollectionAssert.AreEqual(new[] { "Upload successful." },_listShown);
			Assert.IsFalse(Directory.Exists(Path.Combine(_kit.ExportPath,ODEnvironment.MachineName)),"The computer's folder goes with the file, as before.");
		}

		///<summary>Bug 2: after the upload nothing says "Error sending" any more, and nothing but status 0 counts as sent.</summary>
		[TestMethod]
		[DataRow("lost","The operation has timed out")]
		[DataRow("Status=&ErrorMessage=","does not say whether it was taken")]
		[DataRow("Status=9&ErrorMessage=","does not say whether it was taken")]
		[DataRow("Something=else","Unexpected parameter")]
		public void ClaimConnect_NobodyKnows_TheClaimIsWarnedAndAskedAbout(string answer,string reason) {
			Clearinghouse clearinghouse=InsertClearinghouse(EclaimsCommBridge.ClaimConnect);
			Claim claim=InsertClaim();
			AnswerClaimConnect(() => answer=="lost" ? throw new WebException("The operation has timed out.",WebExceptionStatus.Timeout) : answer,new List<string>());
			Assert.IsFalse(Send(clearinghouse,claim));
			Claim claimDb=Claims.GetClaim(claim.ClaimNum);
			Assert.AreEqual("W",claimDb.ClaimStatus,"Not marked sent.");
			Assert.AreEqual(claim.DateSentOrig,claimDb.DateSentOrig);
			Etrans etrans=GetTransactions(claim.ClaimNum).Single();
			Assert.AreEqual(EtransType.ClaimSent,etrans.Etype,"So a later acknowledgment, 277 or ERA finds it.");
			StringAssert.StartsWith(etrans.Note,UnconfirmedSends.NoteStart);
			StringAssert.StartsWith(EtransMessageTexts.GetMessageText(etrans.EtransMessageTextNum),"ISA");
			string shown=_listShown.Single();
			StringAssert.Contains(shown,"It is not known whether this claim was sent.");
			StringAssert.Contains(shown,reason);
			StringAssert.Contains(shown,"batch "+etrans.BatchNumber+", Synthetic clearinghouse");
			Assert.IsFalse(shown.Contains("Error sending"));
			//Not listed yet is not "not arrived" (owner, 2026-12-24).
			StringAssert.EndsWith(shown,"If it is not there: ask the clearinghouse before you send again. Send Claims marks these claims with a warning.");
			//The claim is no ordinary waiting claim.
			ClaimSendQueueItem claimSendQueueItem=GetQueueItem(claim.ClaimNum);
			StringAssert.StartsWith(claimSendQueueItem.Warnings,"May have been sent ");
			StringAssert.Contains(Claims.GetQueueList(0,0,0).Single(x => x.ClaimNum==claim.ClaimNum).Warnings,"May have been sent","In Send Claims, from the start.");
			string question=UnconfirmedSends.GetQuestion(new List<ClaimSendQueueItem> { claimSendQueueItem });
			StringAssert.Contains(question,claimSendQueueItem.PatName);
			StringAssert.EndsWith(question,"A claim that is not listed yet may still have arrived. Did the clearinghouse say that it does not have them? Yes sends them now.");
			//Sent again by a person who looked: the new transaction ends the doubt.
			AnswerClaimConnect(() => "Status=0&ErrorMessage=",new List<string>());
			Assert.IsTrue(Send(clearinghouse,claim));
			Assert.AreEqual("S",Claims.GetClaim(claim.ClaimNum).ClaimStatus);
			Assert.AreEqual(0,UnconfirmedSends.GetForClaims(new List<long> { claim.ClaimNum }).Count);
		}

		///<summary>Bug 36: the claims were marked sent only after the hand-over. A program, computer or database that stopped in between left them waiting as if they had never gone, and the
		///next Send Claims sent them again.</summary>
		[TestMethod]
		public void AStopDuringTheHandOver_LeavesTheClaimInDoubt() {
			Clearinghouse clearinghouse=InsertClearinghouse(EclaimsCommBridge.ClaimConnect);
			Claim claim=InsertClaim();
			List<string> listWarnings=new List<string>();
			string WhileItIsHandedOver(string answer) {//what another computer, or this one started again, finds
				listWarnings.Add(GetQueueItem(claim.ClaimNum).Warnings);
				return answer;
			}
			AnswerClaimConnect(() => WhileItIsHandedOver("Status=1&ErrorMessage=Synthetic refusal"),new List<string>());
			Assert.IsFalse(Send(clearinghouse,claim));
			Assert.AreEqual(0,GetTransactions(claim.ClaimNum).Count,"Refused: it did not go, and there is no doubt.");
			AnswerClaimConnect(() => WhileItIsHandedOver("Status=0&ErrorMessage="),new List<string>());
			Assert.IsTrue(Send(clearinghouse,claim),string.Join("|",_listShown));
			Assert.AreEqual("",GetTransactions(claim.ClaimNum).Single().Note,"Sent: one transaction, as before.");
			Assert.AreEqual(2,listWarnings.Count);
			foreach(string warning in listWarnings) {
				StringAssert.StartsWith(warning,"May have been sent ");
			}
		}

		[TestMethod]
		public void ClaimConnect_Refused_IsSimplyNotSent() {
			Clearinghouse clearinghouse=InsertClearinghouse(EclaimsCommBridge.ClaimConnect);
			Claim claim=InsertClaim();
			foreach(Func<string> funcUpload in new Func<string>[] { () => "Status=2&ErrorMessage=Synthetic refusal",
				() => throw new WebException("no route",WebExceptionStatus.ConnectFailure) })
			{
				_listShown.Clear();
				AnswerClaimConnect(funcUpload,new List<string>());
				Assert.IsFalse(Send(clearinghouse,claim));
				StringAssert.StartsWith(_listShown.Single(),"Error sending.");
				Assert.AreEqual(0,GetTransactions(claim.ClaimNum).Count);
				Assert.AreEqual("W",Claims.GetClaim(claim.ClaimNum).ClaimStatus);
				Assert.IsTrue(string.IsNullOrEmpty(GetQueueItem(claim.ClaimNum).Warnings));
				Assert.AreEqual(0,LegacySendKit.GetNames(Path.Combine(_kit.ExportPath,ODEnvironment.MachineName)).Count,"No file that could go later.");
			}
		}

		///<summary>Bug 1's rule for the computer's upload folder: an earlier batch's file stopped the next batch and both were deleted without a trace.</summary>
		[TestMethod]
		public void ClaimConnect_AnEarlierFile_IsMovedAside_AndTheBatchGoes() {
			Clearinghouse clearinghouse=InsertClearinghouse(EclaimsCommBridge.ClaimConnect);
			string folder=Path.Combine(_kit.ExportPath,ODEnvironment.MachineName);
			_kit.WriteBatch(998,"claim of yesterday",60*24,folder);
			Claim claim=InsertClaim();
			List<string> listUploads=new List<string>();
			AnswerClaimConnect(() => "Status=0&ErrorMessage=",listUploads);
			Assert.IsTrue(Send(clearinghouse,claim),string.Join("|",_listShown));
			Assert.IsFalse(listUploads.Single().Contains("claim of yesterday"));
			CollectionAssert.AreEqual(new[] { "claims998.txt" },LegacySendKit.GetNames(Path.Combine(folder,ClaimExportFolder.FolderNotSent)));
			StringAssert.Contains(_listShown.Single(),"claims998.txt");
		}

		private class EraHandler:HttpMessageHandler {
			public int CountAsked;
			///<summary>An approved answer without any payment: there is nothing to fetch.</summary>
			public bool IsNothingThere;

			protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage httpRequestMessage,CancellationToken cancellationToken) {
				CountAsked++;
				if(CountAsked==3) {
					throw new HttpRequestException(HttpRequestError.ResponseEnded,"cut off");
				}
				return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content=new StringContent(
					"<soap:Envelope xmlns:soap=\"http://schemas.xmlsoap.org/soap/envelope/\"><soap:Body><ns:getUnProcessedEraResponse xmlns:ns=\""+DwsSoapClient.Namespace+"\">"
					+"<return><cm:Status xmlns:cm=\"dxci.common\" code=\"0\" description=\"Approved\"/>"
					+(IsNothingThere ? "" : "<ClaimPaymentAdvice><AdditionalEraExists>true</AdditionalEraExists><EdiContent>synthetic ERA "+CountAsked+"</EdiContent></ClaimPaymentAdvice>")
					+"</return></ns:getUnProcessedEraResponse></soap:Body></soap:Envelope>",
					Encoding.UTF8,"text/xml") });
			}
		}

		///<summary>Bug 11: a request that failed lost the ERAs fetched before it.</summary>
		[TestMethod]
		public void ClaimConnect_ErasFetchedBeforeAFailure_AreKept() {
			Clearinghouse clearinghouse=InsertClearinghouse(EclaimsCommBridge.ClaimConnect);
			clearinghouse.IsEraDownloadAllowed=EraBehaviors.DownloadDoNotReceive;
			SoapCaller.HttpHandlerForTests=new EraHandler();
			Assert.IsFalse(ClaimConnect.Retrieve(clearinghouse));
			CollectionAssert.AreEqual(new[] { "synthetic ERA 1","synthetic ERA 2" },
				Directory.GetFiles(_kit.ResponsePath).Select(x => File.ReadAllText(x)).OrderBy(x => x,StringComparer.Ordinal).ToList(),ClaimConnect.ErrorMessage);
		}

		///<summary>An approved answer without a payment crashed, and staff read that their password might be wrong.</summary>
		[TestMethod]
		public void ClaimConnect_NoEraWaiting_IsNoError() {
			Clearinghouse clearinghouse=InsertClearinghouse(EclaimsCommBridge.ClaimConnect);
			clearinghouse.IsEraDownloadAllowed=EraBehaviors.DownloadDoNotReceive;
			EraHandler eraHandler=new EraHandler { IsNothingThere=true };
			SoapCaller.HttpHandlerForTests=eraHandler;
			Assert.IsTrue(ClaimConnect.Retrieve(clearinghouse),ClaimConnect.ErrorMessage);
			Assert.AreEqual(1,eraHandler.CountAsked);
			Assert.AreEqual(0,Directory.GetFiles(_kit.ResponsePath).Length);
		}
		#endregion ClaimConnect

		#region The other connections
		///<summary>Bug 9 through SendBatch: the claim is not marked sent.</summary>
		[TestMethod]
		public void Renaissance_NoFolder_NotSent() {
			Clearinghouse clearinghouse=InsertClearinghouse(EclaimsCommBridge.Renaissance,ElectronicClaimFormat.Renaissance);
			clearinghouse.ExportPath=Path.Combine(_kit.Folder,"gone")+"\\";
			Claim claim=InsertClaim();
			Assert.IsFalse(Eclaims.SendBatch(clearinghouse,new List<ClaimSendQueueItem> { GetQueueItem(claim.ClaimNum) },EnumClaimMedType.Dental,new FieldNamesStub(),
				(claimNum,patNum,listItems) => new[] { new[] { "","x" } },_listShown.Add,true));
			StringAssert.Contains(_listShown.Single(),"is invalid");
			Assert.AreEqual("W",Claims.GetClaim(claim.ClaimNum).ClaimStatus);
			Assert.AreEqual(0,GetTransactions(claim.ClaimNum).Count);
		}

		///<summary>Bug 28.</summary>
		[TestMethod]
		public void AClearinghouseWithoutAFormat_SaysSo() {
			Clearinghouse clearinghouse=InsertClearinghouse(EclaimsCommBridge.None,ElectronicClaimFormat.None);
			Claim claim=InsertClaim();
			Assert.IsFalse(Send(clearinghouse,claim));
			StringAssert.Contains(_listShown.Single(),"has no claim format");
			Assert.AreEqual("W",Claims.GetClaim(claim.ClaimNum).ClaimStatus);
		}

		///<summary>A plug-in that does the sending itself (isHandled), or one that is there for something else.</summary>
		private class SendingPlugin:PluginBase {
			public bool IsHandled;
			public readonly List<string> ListTexts=new List<string>();

			public override bool HookMethod(object sender,string methodName,params object[] parameters) {
				if(methodName!="Eclaims.SendBatch_afterClientProgramLaunch" || !IsHandled) {
					return false;
				}
				ListTexts.Add((string)parameters[1]);
				return true;
			}
		}

		private class PluginWithoutHooks:PluginBase {
		}

		///<summary>Bug 43 (owner, 2026-12-25): with Use Claim Export Path off no file is made, and a connection that takes files said "sent". It is refused, unless a plug-in does the sending.
		///</summary>
		[TestMethod]
		public void WithoutAFile_NothingIsSent_UnlessAPluginSendsIt() {
			SendingPlugin sendingPlugin=new SendingPlugin();
			try {
				foreach(EclaimsCommBridge eclaimsCommBridge in new[] { EclaimsCommBridge.None,EclaimsCommBridge.Inmediata,EclaimsCommBridge.NHS }) {
					foreach((PluginBase plugin,bool isHandled) in new (PluginBase,bool)[] { (null,false),(new PluginWithoutHooks(),false),(sendingPlugin,false),(sendingPlugin,true) }) {
						Clearinghouse clearinghouse=InsertClearinghouse(eclaimsCommBridge);
						clearinghouse.IsClaimExportAllowed=false;
						Claim claim=InsertClaim();
						_listShown.Clear();
						sendingPlugin.ListTexts.Clear();
						sendingPlugin.IsHandled=isHandled;
						Plugins.ListPlugins=plugin==null ? null : new List<PluginContainer> { new PluginContainer { Plugin=plugin,ProgramNum=5,Name="SyntheticPlugin" } };
						ClaimLaunchReport claimLaunchReport=new ClaimLaunchReport();
						Assert.AreEqual(isHandled,Eclaims.SendBatch(clearinghouse,new List<ClaimSendQueueItem> { GetQueueItem(claim.ClaimNum) },EnumClaimMedType.Dental,null,null,_listShown.Add,
							isAutomatic:true,claimLaunchReport:claimLaunchReport));
						Assert.AreEqual(isHandled ? "S" : "W",Claims.GetClaim(claim.ClaimNum).ClaimStatus);
						Assert.AreEqual((isHandled ? 1 : 0,isHandled ? 1 : 0),(sendingPlugin.ListTexts.Count,GetTransactions(claim.ClaimNum).Count));
						Assert.IsFalse(claimLaunchReport.IsUnconfirmed);
						if(isHandled) {
							continue;
						}
						StringAssert.EndsWith(_listShown.Last(),"Synthetic clearinghouse: "+Eclaims.TextNoFile);
					}
				}
				//These get the claims without a file.
				Plugins.ListPlugins=null;
				_listShown.Clear();
				ClaimHandOver.FuncPostForTests=(url,contentType,arrayBytes) => "<content><body>ok</body></content>";
				Clearinghouse clearinghouseEds=InsertClearinghouse(EclaimsCommBridge.EDS);
				clearinghouseEds.IsClaimExportAllowed=false;
				Claim claimEds=InsertClaim();
				Assert.IsTrue(Send(clearinghouseEds,claimEds));
				Clearinghouse clearinghouseApi=InsertClearinghouse(EclaimsCommBridge.OpenPmsApi);
				clearinghouseApi.IsClaimExportAllowed=false;
				int countAsked=0;
				OpenPmsApiClearinghouse.FuncGetSessionForTests=() => {
					countAsked++;
					throw FakeLegacySendApi.Refuse("submitClearinghouseBatch",400,"not_x12");
				};
				Assert.IsFalse(Send(clearinghouseApi,InsertClaim()));
				Assert.AreEqual(1,countAsked,"It was handed to the API.");
			}
			finally {
				OpenPmsApiClearinghouse.FuncGetSessionForTests=null;
				Plugins.ListPlugins=null;
			}
		}

		private class RefusingPlugin:PluginBase {
			public override bool HookMethod(object sender,string methodName,params object[] parameters) {
				if(methodName!="Eclaims.SendBatch_afterClientProgramLaunch") {
					return false;
				}
				((StringBuilder)parameters[2]).Append("Synthetic plug-in error");
				return true;
			}
		}

		///<summary>Bug 28: a plug-in's error comes after the claims were handed over. Nothing was said.</summary>
		[TestMethod]
		public void APluginsErrorAfterTheHandOver_IsNotKnown() {
			Clearinghouse clearinghouse=InsertClearinghouse(EclaimsCommBridge.EDS);
			Claim claim=InsertClaim();
			ClaimHandOver.FuncPostForTests=(url,contentType,arrayBytes) => "<content><body>ok</body></content>";
			Plugins.ListPlugins=new List<PluginContainer> { new PluginContainer { Plugin=new RefusingPlugin(),ProgramNum=5,Name="SyntheticPlugin" } };
			try {
				Assert.IsFalse(Send(clearinghouse,claim));
			}
			finally {
				Plugins.ListPlugins=null;
			}
			StringAssert.Contains(_listShown.Single(),"It is not known whether this claim was sent.");
			StringAssert.Contains(_listShown.Single(),"Synthetic plug-in error");
			Assert.AreEqual("W",Claims.GetClaim(claim.ClaimNum).ClaimStatus);
			Assert.AreEqual(1,UnconfirmedSends.GetForClaims(new List<long> { claim.ClaimNum }).Count);
		}

		///<summary>Bug 8: RAMQ's claims were marked sent, before the file existed and also when it failed, and nothing uploads it.</summary>
		[TestMethod]
		public void Ramq_IsNotSent_TheFileIsThereToUpload() {
			Clearinghouse clearinghouse=InsertClearinghouse(EclaimsCommBridge.Ramq,ElectronicClaimFormat.Ramq);
			Claim claim1=InsertClaim();
			PatPlanT.CreatePatPlan(1,claim1.PatNum,claim1.InsSubNum);
			Claim claim2=InsertClaim();//its plan was dropped from the patient since: that stopped the whole batch
			Assert.IsFalse(Send(clearinghouse,claim1,claim2));
			string path=Directory.GetFiles(_kit.ExportPath,"*.zip").Single();
			StringAssert.Contains(_listShown.Single(),"cannot upload claims to RAMQ");
			StringAssert.Contains(_listShown.Single(),path);
			Etrans etrans1=GetTransactions(claim1.ClaimNum).Single();
			Etrans etrans2=GetTransactions(claim2.ClaimNum).Single();
			foreach(Claim claim in new[] { claim1,claim2 }) {
				Assert.AreEqual("W",Claims.GetClaim(claim.ClaimNum).ClaimStatus);
				Assert.IsTrue(string.IsNullOrEmpty(GetQueueItem(claim.ClaimNum).Warnings),"It did not go: there is no doubt.");
			}
			Assert.AreEqual(etrans1.OfficeSequenceNumber+1,etrans2.OfficeSequenceNumber,"The claims' numbers still follow each other.");
			StringAssert.StartsWith(etrans1.Note,"Not sent:");
			StringAssert.Contains(etrans1.Note,Path.GetFileName(path));
			StringAssert.Contains(EtransMessageTexts.GetMessageText(etrans1.EtransMessageTextNum),"<DP_RACIN");
			//Without a folder nothing is written at all.
			_listShown.Clear();
			clearinghouse.ExportPath=Path.Combine(_kit.Folder,"gone");
			Claim claim3=InsertClaim();
			Assert.IsFalse(Send(clearinghouse,claim3));
			StringAssert.Contains(_listShown.Single(),"There is no folder");
			Assert.AreEqual(0,GetTransactions(claim3.ClaimNum).Count);
		}
		#endregion The other connections

		#region A claim that may have gone out
		private static void RecordUnconfirmed(Clearinghouse clearinghouse,Claim claim) {
			UnconfirmedSends.Record(clearinghouse.HqClearinghouseNum,new List<ClaimSendQueueItem> { GetQueueItem(claim.ClaimNum) },EtransType.ClaimSent,41,"ISA*SYNTHETIC~",
				"Look with the clearinghouse for batch 41 before sending again.",1);
		}

		[TestMethod]
		public void Unconfirmed_EndsWithANewerTransaction_AndCountsOnlyWhileTheClaimWaits() {
			Clearinghouse clearinghouse=InsertClearinghouse(EclaimsCommBridge.EDS);
			Claim claim=InsertClaim();
			Claim claimOther=InsertClaim();
			RecordUnconfirmed(clearinghouse,claim);
			List<long> listClaimNums=new List<long> { claim.ClaimNum,claimOther.ClaimNum };
			CollectionAssert.AreEqual(new[] { claim.ClaimNum },UnconfirmedSends.GetForClaims(listClaimNums).Keys.ToList());
			Assert.AreEqual("",UnconfirmedSends.GetQuestion(new List<ClaimSendQueueItem> { GetQueueItem(claimOther.ClaimNum) }));
			//Set to Sent by a person who found it at the clearinghouse: nothing to ask.
			Claim claimSent=Claims.GetClaim(claim.ClaimNum);
			claimSent.ClaimStatus="S";
			Claims.Update(claimSent);
			Assert.AreEqual("",UnconfirmedSends.GetQuestion(new List<ClaimSendQueueItem> { GetQueueItem(claim.ClaimNum) }));
			//Printed since.
			Etranss.SetClaimSentOrPrinted(claim.ClaimNum,"W",claim.PatNum,0,EtransType.ClaimPrinted,0,1);
			Assert.AreEqual(0,UnconfirmedSends.GetForClaims(listClaimNums).Count);
		}

		///<summary>The program sends predeterminations by itself, again and again until they went: never one that may have.</summary>
		[TestMethod]
		public void Unconfirmed_APredeterminationIsNotSentAgainByTheProgram() {
			Clearinghouse clearinghouse=InsertClearinghouse(EclaimsCommBridge.EDS);
			Claim claim=InsertClaim(claimType:"PreAuth");
			RecordUnconfirmed(clearinghouse,claim);
			PredetCheck predetCheck=PredetPreAuths.Send(claim.ClaimNum);
			Assert.AreEqual(PredetReasons.MAY_HAVE_BEEN_SENT,predetCheck.Reason,"Not \"the clearinghouse did not take it\".");
			StringAssert.StartsWith(predetCheck.Text,"May have been sent");
			StringAssert.EndsWith(predetCheck.Text,". Ask the clearinghouse before sending again even if it is not listed there.");
			Assert.IsFalse(predetCheck.Text.Contains(','),"Some windows split the warnings at commas.");
		}

		///<summary>What is reported of a predetermination that the program sent by itself: in doubt when the answer was lost, and it does not go again; not sent when it was refused.</summary>
		[TestMethod]
		public void APredetermination_TheAnswerIsLost_IsInDoubt_AndRefused_IsNot() {
			Clearinghouse clearinghouse=InsertClearinghouse(EclaimsCommBridge.ClaimConnect);
			Claim claim=InsertClaim(claimType:"PreAuth");
			PredetCheck SendIt() => PredetPreAuths.SendChecked(Claims.GetClaim(claim.ClaimNum),Clearinghouses.OverrideFields(clearinghouse,0),GetQueueItem(claim.ClaimNum));
			List<string> listUploads=new List<string>();
			AnswerClaimConnect(() => "Status=1&ErrorMessage=Synthetic refusal",listUploads);
			PredetCheck predetCheck=SendIt();
			Assert.AreEqual((PredetReasons.SEND_FAILED,1),(predetCheck.Reason,listUploads.Count),predetCheck.Text);
			AnswerClaimConnect(() => throw new WebException("The operation has timed out.",WebExceptionStatus.Timeout),listUploads);
			predetCheck=SendIt();
			Assert.AreEqual((PredetReasons.MAY_HAVE_BEEN_SENT,2),(predetCheck.Reason,listUploads.Count),predetCheck.Text);
			predetCheck=PredetPreAuths.Send(claim.ClaimNum);
			Assert.AreEqual((PredetReasons.MAY_HAVE_BEEN_SENT,2),(predetCheck.Reason,listUploads.Count),"Not sent again by the program.");
		}
		#endregion A claim that may have gone out

		///<summary>After a lost answer of the OpenPMS API: only a send of the last seconds counts, neither an older one nor a print.</summary>
		[TestMethod]
		public void GetClaimNumsSentWithin_OnlyASendOfTheLastSeconds() {
			Claim claimNow=InsertClaim();
			Claim claimOld=InsertClaim();
			Claim claimPrinted=InsertClaim();
			Etranss.SetClaimSentOrPrinted(claimNow.ClaimNum,"W",claimNow.PatNum,0,EtransType.ClaimSent,1,1);
			Etrans etransOld=Etranss.SetClaimSentOrPrinted(claimOld.ClaimNum,"W",claimOld.PatNum,0,EtransType.ClaimSent,1,1);
			DataCore.NonQ("UPDATE etrans SET DateTimeTrans=NOW()-INTERVAL 10 MINUTE WHERE EtransNum="+etransOld.EtransNum);
			Etranss.SetClaimSentOrPrinted(claimPrinted.ClaimNum,"W",claimPrinted.PatNum,0,EtransType.ClaimPrinted,0,1);
			CollectionAssert.AreEqual(new[] { claimNow.ClaimNum },
				Etranss.GetClaimNumsSentWithin(new List<long> { claimNow.ClaimNum,claimOld.ClaimNum,claimPrinted.ClaimNum },60));
			Assert.AreEqual(0,Etranss.GetClaimNumsSentWithin(new List<long>(),60).Count);
			CollectionAssert.AreEqual(new[] { claimPrinted.ClaimNum },Etranss.GetClaimNumsSentWithin(new List<long> { claimNow.ClaimNum,claimPrinted.ClaimNum },60,EtransType.ClaimPrinted),"After a print.");
		}

		///<summary>Bug 25: the dates of a claim sent again, written once it went.</summary>
		[TestMethod]
		public void SetDatesResent_DateSentAlways_DateResentOnlyAsTheOriginal() {
			Claim claim=InsertClaim("R");
			Claim claimOld=claim.Copy();
			claim.DateSent=new DateTime(2025,3,4);
			Claims.Update(claim,claimOld);
			Claims.SetDatesResent(claim.ClaimNum,isOriginal:false);
			Assert.AreEqual(DateTime.Today,Claims.GetClaim(claim.ClaimNum).DateSent.Date);
			Assert.IsTrue(Claims.GetClaim(claim.ClaimNum).DateResent.Year<1880);
			Claims.SetDatesResent(claim.ClaimNum,isOriginal:true);
			Assert.AreEqual(DateTime.Today,Claims.GetClaim(claim.ClaimNum).DateResent.Date);
			Assert.AreEqual("R",Claims.GetClaim(claim.ClaimNum).ClaimStatus);
		}
	}
}
