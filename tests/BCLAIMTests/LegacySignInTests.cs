// LEGACY-SEND (docs/specs/legacy-claims-sending.md, section 6.6): what a connection of the program signs in with when the OpenPMS API gives it (LegacyRequests.WithSignIn, RunSignedIn): one begin for a
// run, a copy of the clearinghouse's row that only the run has, a finish whatever happens, and nobody contacted without it. No database, no network. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using CodeBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Eclaims;
using OpenPmsDentalBusiness.VendorDirect.DentalXChange;
using Shared.Tests;

namespace BCLAIMTests {
	[TestClass]
	public class LegacySignInTests {
		private FakeLegacySendApi _api=null!;

		[TestInitialize]
		public void TestInitialize() {
			_api=new FakeLegacySendApi(new ClockForTests()) { SignIn=MakeSignIn(),Connection=MakeConnection() };
			LegacySender.FuncMakeApiForTests=() => _api;
			LegacyRequests.FuncIsWithSignInForTests=() => true;
		}

		[TestCleanup]
		public void TestCleanup() {
			LegacySender.FuncMakeApiForTests=null;
			LegacyRequests.FuncIsWithSignInForTests=null;
		}

		internal static LegacySignIn MakeSignIn() {
			return new LegacySignIn { LoginID="sample-user",Password="sample-word",LocationID="sample-place",Partner=new LegacySignInPartner { Client="Sample Partner",ServiceID="SAMPLE-1" } };
		}

		internal static LegacyConnection MakeConnection() {
			return new LegacyConnection { Description="Synthetic Clearinghouse",CommBridge="ClaimConnect",Eformat="x837D_5010_dental",ExportPath=@"C:\Synthetic\Out",ResponsePath=@"C:\Synthetic\In",
				ClientProgram="synthetic.exe",ISA08="SYNTHETIC",ISA15="T",IsClaimExportAllowed=true,IsEraDownloadAllowed="DownloadDoNotReceive",IsAttachmentSendAllowed=true,EnableXConnect=true };
		}

		///<summary>As the list in memory has it when the API tells the settings: these columns are not known.</summary>
		private static Clearinghouse MakeRow() {
			Clearinghouse clearinghouse=new Clearinghouse { ClearinghouseNum=9,HqClearinghouseNum=3,ClinicNum=2,Description="Synthetic",CommBridge=EclaimsCommBridge.ClaimConnect,Eformat=ElectronicClaimFormat.x837D_5010_dental,
				ISA05="ZZ" };
			clearinghouse.SetColumnsNotKnown(new[] { nameof(Clearinghouse.LoginID),nameof(Clearinghouse.Password),nameof(Clearinghouse.ClientProgram),nameof(Clearinghouse.EnableXConnect),nameof(Clearinghouse.SenderTIN) });
			return clearinghouse;
		}

		[TestMethod]
		public void WithSignIn_IsACopyOfTheRow_WithBothOverIt() {
			Clearinghouse row=MakeRow();
			Clearinghouse signedIn=LegacyRequests.WithSignIn(row,new LegacyRequest { SignIn=MakeSignIn(),Connection=MakeConnection() });
			Assert.AreNotSame(row,signedIn);
			Assert.AreEqual(("sample-user","sample-word","sample-place"),(signedIn.LoginID,signedIn.Password,signedIn.LocationID));
			Assert.AreEqual((@"C:\Synthetic\Out",@"C:\Synthetic\In","synthetic.exe","SYNTHETIC","T"),(signedIn.ExportPath,signedIn.ResponsePath,signedIn.ClientProgram,signedIn.ISA08,signedIn.ISA15));
			Assert.AreEqual((true,true,true,EraBehaviors.DownloadDoNotReceive),(signedIn.IsClaimExportAllowed,signedIn.IsAttachmentSendAllowed,signedIn.EnableXConnect,signedIn.IsEraDownloadAllowed));
			Assert.AreEqual((9L,3L,2L,"ZZ"),(signedIn.ClearinghouseNum,signedIn.HqClearinghouseNum,signedIn.ClinicNum,signedIn.ISA05),"The rest is the row's.");
			Assert.AreEqual(("Sample Partner","SAMPLE-1"),(DxcPartnerIdentity.GetFor(signedIn).Client,DxcPartnerIdentity.GetFor(signedIn).ServiceID));
			ClaimConnect.DxcCredentials dxcCredentials=ClaimConnect.DxcCredentials.GetDentalxchangeCredentials(null,signedIn);
			Assert.AreEqual(("Sample Partner","SAMPLE-1","sample-user","sample-word"),(dxcCredentials.Client,dxcCredentials.ServiceID,dxcCredentials.Username,dxcCredentials.Password));
			//The row itself, which may be the list's, has learned nothing.
			Assert.ThrowsExactly<ColumnNotKnownException>(() => row.Password);
			Assert.IsNull(row.PartnerOfSignIn);
			Assert.ThrowsExactly<ColumnNotKnownException>(() => signedIn.SenderTIN,"What did not come stays not known.");
		}

		///<summary>A connection by a folder alone has an empty sign-in: that is known, and empty.</summary>
		[TestMethod]
		public void WithSignIn_AnEmptyOneIsAnAnswer() {
			Clearinghouse signedIn=LegacyRequests.WithSignIn(MakeRow(),new LegacyRequest { SignIn=new LegacySignIn(),Connection=new LegacyConnection { CommBridge="NotKnownToThisVersion" } });
			Assert.AreEqual(("","","","",false),(signedIn.LoginID,signedIn.Password,signedIn.LocationID,signedIn.ClientProgram,signedIn.EnableXConnect));
			Assert.AreEqual(EclaimsCommBridge.ClaimConnect,signedIn.CommBridge);
			Assert.IsFalse(DxcPartnerIdentity.GetFor(signedIn).IsConfigured);
		}

		[TestMethod]
		public void ARun_IsBegunOnce_AndFinished() {
			List<string> listUsed=new List<string>();
			string answer=LegacyRequests.RunSignedIn(LegacyRequests.KindReportFetch,MakeRow(),0,x => {
				Assert.IsNull(_api.ListRequests.Single().Finish,"Begun before, finished after.");
				listUsed.Add(x.ClearinghouseClin.Password);
				listUsed.Add(x.ClearinghouseClin.LoginID);
				Assert.IsNull(x.Text);
				return "";
			},x => x);
			Assert.AreEqual("",answer);
			CollectionAssert.AreEqual(new[] { "sample-word","sample-user" },listUsed);
			FakeLegacySendApi.Request request=_api.ListRequests.Single();
			Assert.AreEqual(("ReportFetch",3L,(long?)null,(long?)2,(bool?)true,(bool?)null),
				(request.Begin.Kind,request.Begin.ClearinghouseNum,request.Begin.ClaimNum,request.Begin.ClinicNum,request.Begin.WithSignIn,request.Begin.WithFiles));
			Assert.AreEqual(("Answered",(string?)null,(string?)null,(string?)null),(request.Finish!.Result,request.Finish!.MessageText,request.Finish!.ResponseText,request.Finish!.Reason));
		}

		[TestMethod]
		public void ARunThatFails_IsFinishedAsFailed() {
			Assert.AreEqual("Synthetic: no answer.",LegacyRequests.RunSignedIn(LegacyRequests.KindReportFetch,MakeRow(),0,x => "Synthetic: no answer.",x => x));
			Assert.AreEqual("Failed",_api.ListRequests.Last().Finish!.Result);
			Assert.ThrowsExactly<TimeoutException>(() => LegacyRequests.RunSignedIn<bool>(LegacyRequests.KindClaimAttachments,MakeRow(),501,x => throw new TimeoutException("Synthetic")));
			Assert.AreEqual(("Failed",(long?)501,(long?)null),(_api.ListRequests.Last().Finish!.Result,_api.ListRequests.Last().Begin.ClaimNum,_api.ListRequests.Last().Begin.ClinicNum));
			//The finish is not taken: what the clearinghouse answered counts.
			_api.ActionBefore=x => {
				if(x=="finishLegacyRequest") {
					throw FakeLegacySendApi.Away(x);
				}
			};
			Assert.AreEqual(5,LegacyRequests.RunSignedIn(LegacyRequests.KindClaimAttachments,MakeRow(),501,x => 5));
		}

		[TestMethod]
		public void WithoutTheBegin_NobodyIsContacted_AndStaffReadWhy() {
			string Refused() => Assert.ThrowsExactly<ODException>(() => LegacyRequests.RunSignedIn<bool>(LegacyRequests.KindClaimAttachments,MakeRow(),501,
				x => throw new AssertFailedException("The clearinghouse was contacted."),isWithFile:true)).Message;
			_api.ActionBefore=x => throw new ApiException(x,403,LegacyRequests.CodeClientNotTrusted,"req-1","Synthetic refusal.");
			Assert.AreEqual(LegacyRequests.TextClientNotTrusted,Refused());
			_api.ActionBefore=x => throw FakeLegacySendApi.Away(x);
			Assert.AreNotEqual("",Refused());
			_api.ActionBefore=null;
			_api.FuncMakeText=x => null;
			Assert.AreEqual(LegacyRequests.TextNoText,Refused());
			_api.Connection=null;
			Assert.AreEqual(LegacyRequests.TextNoSignIn,Refused());
			_api.SignIn=null;
			Assert.AreEqual(LegacyRequests.TextNoSignIn,Refused());
		}

		[TestMethod]
		public void TheClaimsText_ComesWithTheNarrative() {
			_api.FuncMakeText=x => "{\"synthetic\":\""+x.Narrative+"\"}";
			Assert.AreEqual("{\"synthetic\":\"Synthetic narrative\"}",LegacyRequests.RunSignedIn(LegacyRequests.KindClaimAttachments,MakeRow(),501,x => x.Text,isWithFile:true,narrative:"Synthetic narrative"));
			Assert.AreEqual((bool?)true,_api.ListRequests.Single().Begin.WithFiles);
		}

		///<summary>As released: nothing is asked, and the row goes as it is.</summary>
		[TestMethod]
		public void SwitchedOff_TheRowItselfIsUsed() {
			LegacyRequests.FuncIsWithSignInForTests=null;
			Clearinghouse row=MakeRow();
			Assert.IsTrue(LegacyRequests.RunSignedIn(LegacyRequests.KindReportFetch,row,0,x => ReferenceEquals(row,x.ClearinghouseClin) && x.Text==null,isWithFile:true));
			Assert.AreEqual(0,_api.CountCalls);
		}
	}
}
