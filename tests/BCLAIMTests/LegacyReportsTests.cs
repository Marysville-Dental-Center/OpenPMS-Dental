// LEGACY-SEND, slice LS-5 (docs/specs/legacy-claims-sending.md, sections 3, 6.6, 6.7 and 14) on the scratch database, for a practice whose claims the OpenPMS API keeps while the program sends: the
// reports its connections fetched, the place of each file in every case, and an eligibility request through the practice's own connection. The program writes none of the tables. Checked beside each
// what the released way does. The API is a stand-in and no vendor is contacted. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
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
using ApiArea=OpenPmsDentalBusiness.Api.ApiArea;
using ApiClaims=OpenPmsDentalBusiness.Api.ApiClaims;
using ApiRouting=OpenPmsDentalBusiness.Api.ApiRouting;
using ImportLegacyReportResponse=OpenPmsDentalBusiness.Api.ImportLegacyReportResponse;
using Task=System.Threading.Tasks.Task;

namespace BCLAIMTests {
	[TestClass]
	public class LegacyReportsTests {
		private LegacySendKit _kit=null!;
		private FakeLegacySendApi _api=null!;
		private bool _isApiKeeping;
		private bool _isApiAway;

		[TestInitialize]
		public void TestInitialize() {
			BClaimDb.Begin();
			_isApiKeeping=false;
			_isApiAway=false;
			ApiRouting.FuncIsRoutedOverride=x => x==ApiArea.Claims && (_isApiAway ? throw OpenPmsDentalBusiness.Api.ApiAreaUnavailableException.MakeNotAnswering(ApiArea.Claims,"") : _isApiKeeping);
			ApiClaims.FuncIsSendingTheApisOverride=() => false;
			_kit=new LegacySendKit();
			_api=new FakeLegacySendApi(TimeProvider.System) { UserNum=Security.CurUser.UserNum };
			LegacySender.FuncMakeApiForTests=() => _api;
		}

		[TestCleanup]
		public void TestCleanup() {
			ApiRouting.FuncIsRoutedOverride=null;
			ApiClaims.FuncIsSendingTheApisOverride=null;
			LegacySender.FuncMakeApiForTests=null;
			SoapCaller.HttpHandlerForTests=null;
			x270Controller.FakeResponseOverride271="";
			LegacyRequests.FuncIsWithSignInForTests=null;
			_kit?.Dispose();
		}

		private Clearinghouse InsertClearinghouse(EclaimsCommBridge eclaimsCommBridge) {
			Clearinghouse clearinghouse=_kit.NewClearinghouse(eclaimsCommBridge);
			clearinghouse.SenderTIN="991234567";
			clearinghouse.SenderName="Synthetic Billing Service";
			clearinghouse.SenderTelephone="5035550199";
			clearinghouse.ISA05="ZZ";
			clearinghouse.ISA07="ZZ";
			clearinghouse.ISA15="T";
			clearinghouse.GS03="SYNRECEIVER";
			clearinghouse.ClientProgram="";
			clearinghouse.LastBatchNumber=40;
			Clearinghouses.Insert(clearinghouse);
			Clearinghouses.RefreshCache();
			return Clearinghouses.OverrideFields(Clearinghouses.GetClearinghouse(clearinghouse.ClearinghouseNum),0);
		}

		private static string GetWritten() {
			return string.Join(" ",new[] { "claim","claimproc","etrans","etransmessagetext","etrans835attach","claimpayment","clearinghouse","securitylog" }
				.Select(x => x+"="+DataCore.GetTable("SELECT COUNT(*) FROM "+x).Rows[0][0]+"/"+DataCore.GetTable("CHECKSUM TABLE "+x).Rows[0][1]));
		}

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

		#region Reports
		private string WriteReport(string name,string text) {
			string path=Path.Combine(_kit.ResponsePath,name);
			File.WriteAllText(path,text);
			return path;
		}

		private List<string> GetWaiting() {
			return LegacySendKit.GetNames(_kit.ResponsePath);
		}

		private List<string> GetArchived() {
			return LegacySendKit.GetNames(Path.Combine(_kit.ResponsePath,"Archive_"+DateTime.Now.Year));
		}

		///<summary>Send Claims opens, or the timer runs: what is in the folder is imported (RetrieveAndImport in the automatic mode, nothing fetched).</summary>
		private string Import(Clearinghouse clearinghouse) {
			return Clearinghouses.RetrieveAndImport(clearinghouse,isAutomaticMode:true);
		}

		[TestMethod]
		public void Reports_GoToTheApi_AndIntoTheArchive() {
			Clearinghouse clearinghouse=InsertClearinghouse(EclaimsCommBridge.ClaimConnect);
			WriteReport("a.txt","ISA*SYNTHETIC 999~");
			string pathB=WriteReport("b.txt","A synthetic text report \u00e9");
			File.SetCreationTime(pathB,new DateTime(2026,12,1,8,30,0));
			WriteReport("c.txt","");
			WhileTheApiKeeps(() => Assert.AreEqual("",Import(clearinghouse)));
			CollectionAssert.AreEqual(new[] { "ISA*SYNTHETIC 999~","A synthetic text report \u00e9" },_api.ListReports.Select(x => x.request.MessageText).ToList());
			Assert.IsTrue(_api.ListReports.All(x => x.request.ClearinghouseNum==clearinghouse.HqClearinghouseNum));
			Assert.AreEqual(new DateTime(2026,12,1,8,30,0),_api.ListReports[1].request.DateTimeReport.LocalDateTime,"When its file was made.");
			Assert.AreEqual(0,GetWaiting().Count);
			CollectionAssert.AreEqual(new[] { "a.txt","b.txt","c.txt" },GetArchived(),"An empty one says nothing.");
			//The next one of a name that is in the archive already does not stay in the folder, to be imported each time.
			WriteReport("a.txt","ISA*SYNTHETIC 277~");
			WhileTheApiKeeps(() => Assert.AreEqual("",Import(clearinghouse)));
			CollectionAssert.AreEqual(new[] { "a.txt","a_2.txt","b.txt","c.txt" },GetArchived());
			//As released, when the program owns the claims: it files them itself.
			int count=_api.CountCalls;
			WriteReport("d.txt","Another synthetic text report");
			Assert.AreEqual("",Import(clearinghouse));
			Assert.AreEqual(count,_api.CountCalls);
			Assert.AreEqual("1",DataCore.GetTable("SELECT COUNT(*) FROM etransmessagetext WHERE MessageText='Another synthetic text report'").Rows[0][0].ToString());
		}

		///<summary>An unreadable report stays, the others go on; no answer stops the rest, and every file waits for the next time, under the same key.</summary>
		[TestMethod]
		public void AReportThatIsNotImported_StaysInTheFolder() {
			Clearinghouse clearinghouse=InsertClearinghouse(EclaimsCommBridge.ClaimConnect);
			foreach(string name in new[] { "a.txt","b.txt","c.txt","d.txt" }) {
				WriteReport(name,"ISA*"+name+"~");
			}
			_api.FuncReport=x => x.MessageText=="ISA*b.txt~" ? throw FakeLegacySendApi.Refuse("importLegacyReport",422,"report_unreadable")
				: x.MessageText=="ISA*c.txt~" ? throw FakeLegacySendApi.Refuse("importLegacyReport",422,"message_too_large") : new ImportLegacyReportResponse();
			string error="";
			WhileTheApiKeeps(() => error=Import(clearinghouse));
			StringAssert.Contains(error,LegacyReports.TextUnreadable+"\r\n"+Path.Combine(_kit.ResponsePath,"b.txt"));
			StringAssert.Contains(error,LegacyReports.TextTooLarge+"\r\n"+Path.Combine(_kit.ResponsePath,"c.txt"));
			CollectionAssert.AreEqual(new[] { "b.txt","c.txt" },GetWaiting());
			//The API took the next one, but its answer was lost: nothing after it is tried, and the same key goes with it the next time.
			WriteReport("e.txt","ISA*e.txt~");
			_api.FuncReport=null;
			_api.ActionAfter=x => throw FakeLegacySendApi.Away(x);
			WhileTheApiKeeps(() => error=Import(clearinghouse));
			StringAssert.StartsWith(error,LegacyReports.TextLater);
			CollectionAssert.AreEqual(new[] { "b.txt","c.txt","e.txt" },GetWaiting());
			string key=_api.ListReports.Last().key;
			_api.ActionAfter=null;
			WhileTheApiKeeps(() => Assert.AreEqual("",Import(clearinghouse)));
			Assert.AreEqual(2,_api.ListReports.Count(x => x.key==key));
			Assert.AreEqual(_api.ListReports.Select(x => x.request.MessageText).Distinct().Count(),_api.ListReports.Select(x => x.key).Distinct().Count());
			Assert.AreEqual(0,GetWaiting().Count);
		}

		///<summary>ERA-AGAIN (docs/specs/deleted-era-again.md): a file that somebody puts back into the folder, because its ERA was deleted, is handed in like any other. Whether anything of it comes in is the API's answer: it
		///knows an X12 text that is still there. Moved back from the archive it has its time and so its key, which the API must not answer from memory; a copy has a time of its own, and the archive keeps both.</summary>
		[TestMethod]
		public void AFilePutInAgain_IsHandedInAgain() {
			Clearinghouse clearinghouse=InsertClearinghouse(EclaimsCommBridge.ClaimConnect);
			string path=WriteReport("era.txt","ISA*SYNTHETIC 835~");
			File.SetCreationTime(path,new DateTime(2026,12,1,8,30,0));
			_api.FuncReport=x => new ImportLegacyReportResponse { Etype="ERA_835",EtransNums=new List<long> { 7+_api.ListReports.Count } };
			WhileTheApiKeeps(() => Assert.AreEqual("",Import(clearinghouse)));
			string pathArchived=Path.Combine(_kit.ResponsePath,"Archive_"+DateTime.Now.Year,"era.txt");
			File.Move(pathArchived,path);
			WhileTheApiKeeps(() => Assert.AreEqual("",Import(clearinghouse)));
			CollectionAssert.AreEqual(new[] { "era.txt" },GetArchived());
			File.Copy(pathArchived,path);
			File.SetCreationTime(path,new DateTime(2026,12,2,9,0,0));
			//The API has it: the file is archived all the same, not handed in for ever.
			_api.FuncReport=x => new ImportLegacyReportResponse { Etype="ERA_835",EtransNums=new List<long> { 8 },AlreadyImported=true };
			WhileTheApiKeeps(() => Assert.AreEqual("",Import(clearinghouse)));
			CollectionAssert.AreEqual(new[] { "era.txt","era_2.txt" },GetArchived());
			Assert.AreEqual(0,GetWaiting().Count);
			Assert.AreEqual(3,_api.ListReports.Count(x => x.request.MessageText=="ISA*SYNTHETIC 835~"));
			Assert.AreEqual(_api.ListReports[0].key,_api.ListReports[1].key);
			Assert.AreNotEqual(_api.ListReports[0].key,_api.ListReports[2].key);
		}

		///<summary>A connection still writes a file; an imported one cannot be moved.</summary>
		[TestMethod]
		public void AFileInUse_IsLeftForTheNextTime() {
			string path=WriteReport("a.txt","ISA*a~");
			string archive=Path.Combine(_kit.Folder,"archive");
			Directory.CreateDirectory(archive);
			using(new FileStream(path,FileMode.Open,FileAccess.Write,FileShare.None)) {
				StringAssert.StartsWith(LegacyReports.ImportFiles(_api,3,new List<string> { path },archive),LegacyReports.TextNotRead);
			}
			Assert.AreEqual(0,_api.ListReports.Count);
			using(new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read)) {
				StringAssert.StartsWith(LegacyReports.ImportFiles(_api,3,new List<string> { path },archive),LegacyReports.TextNotMoved);
			}
			Assert.AreEqual("",LegacyReports.ImportFiles(_api,3,new List<string> { path },archive));
			Assert.AreEqual(1,_api.ListReports.Select(x => x.key).Distinct().Count(),"The API knows it by its key.");
			//Cancel: what is left stays.
			path=WriteReport("b.txt","ISA*b~");
			Assert.AreEqual("",LegacyReports.ImportFiles(_api,3,new List<string> { path },archive,x => true));
			Assert.IsTrue(File.Exists(path));
		}

		///<summary>The API keeps the claims and is away: nothing is fetched that could not be imported, and the automatic retrieval is due again.</summary>
		[TestMethod]
		public void TheApiAway_NothingIsFetched_NorImported() {
			Clearinghouse clearinghouse=InsertClearinghouse(EclaimsCommBridge.WebMD);
			WriteReport("a.txt","ISA*a~");
			string GetLast() => DataCore.GetTable("SELECT ValueString FROM preference WHERE PrefName='ClaimReportReceiveLastDateTime'").Rows[0][0].ToString()!;
			string last=GetLast();
			_isApiAway=true;
			Clearinghouses.RetrieveReportsAutomatic(false);
			Assert.AreEqual("",Clearinghouses.RetrieveAndImport(clearinghouse,isAutomaticMode:true));
			StringAssert.Contains(Clearinghouses.RetrieveAndImport(clearinghouse,isAutomaticMode:false),"is not answering");
			Assert.AreEqual((last,0),(GetLast(),_api.CountCalls));
			CollectionAssert.AreEqual(new[] { "a.txt" },GetWaiting());
			//The setting off: the API imports them all, as released.
			_isApiAway=false;
			ApiClaims.FuncIsSendingTheApisOverride=() => true;
			WhileTheApiKeeps(() => Assert.AreEqual(OpenPmsApiClearinghouse.MessageReportsImportedByApi,Clearinghouses.RetrieveAndImport(clearinghouse,isAutomaticMode:false)));
			CollectionAssert.AreEqual(new[] { "a.txt" },GetWaiting());
		}
		#endregion Reports

		#region Eligibility
		private const string X271="ISA*00*          *00*          *ZZ*SYN            *ZZ*SYN            *261201*1200*^*00501*000000001*0*T*:~GS*HB*SYN*SYN*20261201*1200*1*X*005010X279A1~ST*271*0001*005010X279A1~"
			+"BHT*0022*11*1*20261201*1200~SE*3*0001~GE*1*1~IEA*1*000000001~";

		private class EligibilityHandler:HttpMessageHandler {
			public string Asked="";
			public string Content=X271;
			public bool IsAway;

			protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage httpRequestMessage,CancellationToken cancellationToken) {
				Asked=WebUtility.HtmlDecode(WebUtility.HtmlDecode(httpRequestMessage.Content!.ReadAsStringAsync(cancellationToken).GetAwaiter().GetResult()));
				if(IsAway) {
					throw new HttpRequestException("Synthetic: no route.");
				}
				return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content=new StringContent(
					"<soap:Envelope xmlns:soap=\"http://schemas.xmlsoap.org/soap/envelope/\"><soap:Body><ns:lookupEligibilityResponse xmlns:ns=\""+DwsSoapClient.Namespace+"\">"
					+"<return><cm:Status xmlns:cm=\"dxci.common\" code=\"0\" description=\"Approved\"/><Content>"+WebUtility.HtmlEncode(Content)+"</Content></return></ns:lookupEligibilityResponse></soap:Body></soap:Envelope>",
					Encoding.UTF8,"text/xml") });
			}
		}

		///<summary>Through the practice's own connection, with the API's number; the program writes nothing, and gives back what it gave when it wrote the rows itself.</summary>
		[TestMethod]
		public void Eligibility_GoesThroughTheOwnConnection_AndIsRecordedByTheApi() {
			foreach(string key in new[] { DxcPartnerIdentity.KEY_CLIENT,DxcPartnerIdentity.KEY_SERVICE_ID }) {
				DataCore.NonQ("DELETE FROM forksetting WHERE SettingKey='"+key+"'");
				DataCore.NonQ("INSERT INTO forksetting (SettingKey,SettingValue) VALUES('"+key+"','SyntheticPartner')");
			}
			ForkSettings.GetTableFromCache(true);
			Clearinghouse clearinghouse=InsertClearinghouse(EclaimsCommBridge.ClaimConnect);
			ClaimScenario scenario=ClaimScenario.Create();
			InsPlan insPlan=InsPlans.GetPlan(scenario.PlanDental.PlanNum,new List<InsPlan>());
			InsSub insSub=InsSubs.GetOne(scenario.InsSubNumDental);
			insPlan.GroupNum="SYN-G1";
			DataCore.NonQ("UPDATE carrier SET ElectID='SYN01',Address='1 Example Street',City='Salem',State='OR',Zip='97301' WHERE CarrierNum="+insPlan.CarrierNum);
			DataCore.NonQ("UPDATE provider SET SSN='991234567',NationalProvID='1234567893' WHERE ProvNum="+Providers.GetBillingProvNum(scenario.Patient_.PriProv,scenario.Patient_.ClinicNum));
			Providers.RefreshCache();
			DataCore.NonQ("UPDATE patient SET Birthdate='1980-02-03' WHERE PatNum="+insSub.Subscriber);
			Carriers.RefreshCache();
			Carrier carrier=Carriers.GetCarrier(insPlan.CarrierNum);
			EligibilityHandler eligibilityHandler=new EligibilityHandler();
			SoapCaller.HttpHandlerForTests=eligibilityHandler;
			Etrans? Ask(out string error) => x270Controller.RequestBenefits(clearinghouse,insPlan,insSub.Subscriber,carrier,insSub,out error);
			_api.ActionFinished=x => {
				x.EtransNum=900001;
				x.AckEtransNum=900002;
				x.AckEtype="BenefitResponse271";
				x.Note="Normal 271 response.";
			};
			WhileTheApiKeeps(() => {
				Etrans etrans=Ask(out string error)!;
				Assert.AreEqual("",error);
				Assert.AreEqual((900001L,900002L,"Normal 271 response.",X271,EtransType.BenefitResponse271),(etrans.EtransNum,etrans.AckEtransNum,etrans.Note,etrans.AckEtrans.MessageText,etrans.AckEtrans.Etype));
				FakeLegacySendApi.Request request=_api.ListRequests.Single();
				Assert.AreEqual(("Eligibility270",clearinghouse.HqClearinghouseNum,insSub.Subscriber,insPlan.PlanNum,insSub.InsSubNum),
					(request.Begin.Kind,request.Begin.ClearinghouseNum,request.Begin.PatNum!.Value,request.Begin.PlanNum!.Value,request.Begin.InsSubNum!.Value));
				Assert.AreEqual(("Answered",X271,(string?)null),(request.Finish!.Result,request.Finish!.ResponseText,request.Finish!.ResponseHtml));
				StringAssert.Contains(request.Finish!.MessageText,"*000000041*","The interchange has the API's number.");
				StringAssert.Contains(eligibilityHandler.Asked,"ST*270*");
				//An answer that is an error: its note, and no request.
				_api.ActionFinished=x => x.Error="Error: synthetic 999";
				Assert.IsNull(Ask(out error));
				Assert.AreEqual("Error: synthetic 999",error);
				//The connection's words, not X12.
				eligibilityHandler.Content="Synthetic: the login is wrong.";
				StringAssert.EndsWith(Assert.ThrowsExactly<ApplicationException>(() => Ask(out error)).Message,"Synthetic: the login is wrong.");
				Assert.AreEqual("Failed",_api.ListRequests.Last().Finish!.Result);
				Assert.IsFalse(_api.ListRequests.Last().Finish!.Reason!.Contains("login"),"The connection's words may quote what was asked.");
				eligibilityHandler.IsAway=true;
				StringAssert.StartsWith(Assert.ThrowsExactly<ApplicationException>(() => Ask(out error)).Message,"Connection Error:");
				Assert.AreEqual("Failed",_api.ListRequests.Last().Finish!.Result);
				eligibilityHandler.IsAway=false;
				eligibilityHandler.Content=X271;
				//The API away before: nobody is asked. After: said so, and asking again does no harm.
				eligibilityHandler.Asked="";
				_api.ActionBefore=x => throw FakeLegacySendApi.Away(x);
				Assert.ThrowsExactly<ApplicationException>(() => Ask(out error));
				Assert.AreEqual("",eligibilityHandler.Asked);
				_api.ActionBefore=x => {
					if(x=="finishLegacyRequest") {
						throw FakeLegacySendApi.Away(x);
					}
				};
				StringAssert.StartsWith(Assert.ThrowsExactly<ApplicationException>(() => Ask(out error)).Message,LegacyRequests.TextNotRecorded);
				_api.ActionBefore=null;
				//The API gives the sign-in and writes the 270: of the plan as it stands in the window; the program reads nothing for it.
				LegacyRequests.FuncIsWithSignInForTests=() => true;
				_api.SignIn=LegacySignInTests.MakeSignIn();
				_api.Connection=LegacySignInTests.MakeConnection();
				_api.FuncMakeText=x => "ISA*OF THE API~ST*270*0001~";
				_api.ActionFinished=x => {
					x.EtransNum=900001;
					x.AckEtransNum=900002;
					x.AckEtype="BenefitResponse271";
				};
				Assert.AreEqual(900001L,Ask(out error)!.EtransNum);
				OpenPmsDentalBusiness.Api.BeginLegacyRequestRequest begin=_api.ListRequests.Last().Begin;
				Assert.AreEqual(((bool?)true,(bool?)true,(long?)0,"SYN-G1",insSub.SubscriberID,(long?)carrier.CarrierNum),(begin.WithFiles,begin.WithSignIn,begin.ClinicNum,begin.GroupNum,begin.SubscriberID,begin.CarrierNum));
				StringAssert.Contains(eligibilityHandler.Asked,"ISA*OF THE API~");
				StringAssert.Contains(eligibilityHandler.Asked,"sample-word");
				StringAssert.Contains(eligibilityHandler.Asked,"SAMPLE-1");
				eligibilityHandler.Asked="";
				_api.FuncMakeText=null;
				Assert.AreEqual(LegacyRequests.TextNoText,Assert.ThrowsExactly<ApplicationException>(() => Ask(out error)).Message);
				Assert.AreEqual("",eligibilityHandler.Asked);
				LegacyRequests.FuncIsWithSignInForTests=null;
			});
			//As released: the program writes its rows itself.
			int count=_api.CountCalls;
			Etrans etransReleased=Ask(out string errorReleased)!;
			Assert.AreEqual((count,X271,EtransType.BenefitResponse271),(_api.CountCalls,etransReleased.AckEtrans.MessageText,etransReleased.AckEtrans.Etype));
			Assert.IsNotNull(Etranss.GetEtrans(etransReleased.EtransNum));
		}
		#endregion Eligibility
	}
}
