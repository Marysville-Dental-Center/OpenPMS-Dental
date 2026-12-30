// The lines of the Audit Trail that belong to a save of the claims area (docs/port-notes/CLAIMS-MOVE-7.md): the program writes them where it saves itself, and none where the OpenPMS API saved, which
// writes them with the save. A scratch database and the stand-in of the API. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using GroupNoteTests;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Eclaims;
using B=OpenPmsDentalBusiness;
using Crud=OpenPmsDentalBusiness.Crud;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class ClaimSaveAuditLinesTests {
		private static readonly string _dbName=ScratchDb.NewName();
		private static string? _skipReason;
		private FakeApiServer _server=null!;
		private ApiTransport _transport=null!;
		private bool _isServed;

		[ClassInitialize]
		public static void ClassInitialize(TestContext testContext) {
			_skipReason=ScratchDb.GetSkipReason();
			if(_skipReason!=null) {
				return;
			}
			if(!B.Prefs.DictIsNull()) {
				B.Prefs.ClearCache();//the tests without a database may have filled it with a few values
			}
			ScratchDb.Create(_dbName);
			long userNum=Crud.UserodCrud.Insert(new B.Userod { UserName="claims" });
			B.Cache.Refresh(B.InvalidType.AllLocal);
			B.Security.CurUser=B.Userods.GetUser(userNum);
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
			_server=ApiTestKit.StartServer();
			_server.Claims=new FakeClaimsApi();
			_transport=ApiTestKit.CreateTransport(_server.Address,new List<string>());
			ApiSession apiSession=ApiSession.Open(_transport,TimeProvider.System,B.Security.CurUser.UserNum,ApiAuthMethod.Password,"WORKSTATION-1",null);
			ApiClaims.FuncGetSessionOverride=() => apiSession;
			ApiRouting.FuncIsRoutedOverride=x => x==ApiArea.Claims && _isServed;
		}

		[TestCleanup]
		public void TestCleanup() {
			ApiRouting.FuncIsRoutedOverride=null;
			ApiClaims.FuncGetSessionOverride=null;
			_transport?.Dispose();
			_server?.Dispose();
		}

		private static long InsertClaim(string attachmentID) {
			return Crud.ClaimCrud.Insert(new B.Claim { PatNum=12,ClaimStatus="W",ClaimType="P",DateService=new DateTime(2026,12,1),AttachedFlags="Misc",AttachmentID=attachmentID });
		}

		///<summary>What the attachment windows do when the clearinghouse doesn't know the attachment ID.</summary>
		private void ClearAttachmentID(long claimNum) {
			B.Claim claim=B.Claims.GetClaim(claimNum);
			B.ClaimAttachmentSave claimAttachmentSave=new B.ClaimAttachmentSave(claim);
			string attachmentID=claim.AttachmentID;
			claim.AttachedFlags="Mail";
			claim.AttachmentID="";
			_server.Claims!.AnswerJson("getClaim",new Claim { ClaimNum=claimNum },"\"5\"");
			_server.Claims.Answer("saveClaimEdit",x => FakeClaimsApi.Json(200,new Claim { ClaimNum=claimNum },"\"6\""));
			claimAttachmentSave.Save();
			Assert.AreEqual(_isServed ? 1 : 0,_server.Claims.Calls.Count(x => x.OperationId=="saveClaimEdit"),"the way of the save");
			claimAttachmentSave.LogRemoved(attachmentID,claim.SecDateTEdit);
		}

		///<summary>The line on the program's own way; none where the API saved, or where nothing was saved.</summary>
		[TestMethod]
		[DataRow("payment, new","InsPayCreate, 0, 0: Insurance payment #7")]
		[DataRow("payment, changed","InsPayEdit, 0, 0: Insurance payment #7")]
		[DataRow("payment, only looked at","")]
		[DataRow("attachment","ClaimEdit, 12, {claim}: Removed attachment EX12345 from claim #{claim}")]
		[DataRow("send again","ClaimSentEdit, 12, {claim}: Delivery #41 failed at the OpenPMS API; set to Waiting to Send to send again.")]
		public void ALineOfASave_IsTheProgramsOnlyWhereItSaved(string save,string expected) {
			ScratchDb.Connect(_dbName);
			foreach(bool isServed in new[] { false,true }) {
				_isServed=isServed;
				long claimNum=InsertClaim("EX12345");
				long securityLogNumBefore=B.PIn.Long(B.DataCore.GetScalar("SELECT COALESCE(MAX(SecurityLogNum),0) FROM securitylog"));
				switch(save) {
					case "payment, new":
						B.ClaimPaymentsRouted.LogClosed(7,isNew:true,isChanged:false);
						break;
					case "payment, changed":
						B.ClaimPaymentsRouted.LogClosed(7,isNew:false,isChanged:true);
						break;
					case "payment, only looked at":
						B.ClaimPaymentsRouted.LogClosed(7,isNew:false,isChanged:false);
						break;
					case "attachment":
						ClearAttachmentID(claimNum);
						break;
					default:
						OpenPmsApiClaimDelivery.LogSendAgain(B.EnumPermType.ClaimSentEdit,B.Claims.GetClaim(claimNum),41,DateTime.MinValue);
						break;
				}
				List<string> listLines=Crud.SecurityLogCrud.SelectMany("SELECT * FROM securitylog WHERE SecurityLogNum>"+B.POut.Long(securityLogNumBefore)+" ORDER BY SecurityLogNum")
					.Select(x => x.PermType+", "+x.PatNum+", "+x.FKey+": "+x.LogText).ToList();
				Assert.AreEqual(isServed ? "" : expected.Replace("{claim}",claimNum.ToString()),string.Join(" | ",listLines),isServed ? "saved by the API" : "saved by the program");
			}
		}

		///<summary>The windows leave the lines to these methods. The softphone's dial prefix is kept by the API alone, so its line is always the API's.</summary>
		[TestMethod]
		public void TheWindows_WriteNoneOfTheseLinesThemselves() {
			string Read(string file) => File.ReadAllText(Path.Combine(ApiAreaTests.FindRepoRoot(),"OpenPmsDental","Forms",file));
			foreach(string file in new[] { "FormClaimAttachHistory.cs","FormClaimAttachment.cs" }) {
				string source=Read(file);
				StringAssert.Contains(source,"_claimAttachmentSave.LogRemoved(oldAttachmentID,",file);
				Assert.IsFalse(source.Contains("\"Removed attachment",StringComparison.Ordinal),file);
			}
			StringAssert.Contains(Read("FormClaimPayBatch.cs"),"ClaimPaymentsRouted.LogClosed(_claimPayment.ClaimPaymentNum,IsNew,_isChanged);");
			Assert.IsFalse(Read("FormSoftphoneSettings.cs").Contains("dial prefix of this workstation changed",StringComparison.OrdinalIgnoreCase));
		}
	}
}
