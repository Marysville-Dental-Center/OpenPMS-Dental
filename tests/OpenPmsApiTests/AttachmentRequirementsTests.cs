// CH-ATTACH (docs/specs/clearinghouse-followups.md, section 9; docs/port-notes/CH-ATTACH.md): the payer's attachment requirements as Send Claims
// warnings, without a window or a database: the report types a claim shows, which API payer a claim's carrier is, the warning's words, and the
// calls to the fake OpenPMS API (getClearinghousePayerAttachmentRequirements: one per payer and code set, the codes in the query, an API that
// does not serve it or fails gives no warning). Fictional payers and codes only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Clearinghouse;
using OpenPmsDentalBusiness.Eclaims;
using Claim=OpenPmsDentalBusiness.Claim;//the specification's Claim (OpenPMS-Dental-API 6631242) is OpenPmsDentalBusiness.Api.Claim
using ClaimAttach=OpenPmsDentalBusiness.ClaimAttach;//the specification's ClaimAttach is OpenPmsDentalBusiness.Api.ClaimAttach

namespace OpenPmsApi.Tests {
	[TestClass]
	public class AttachmentRequirementsTests {
		private sealed class Rig:IDisposable {
			public FakeApiServer FakeApiServer { get; }
			public FakeClearinghouseApi Fake { get; }=new FakeClearinghouseApi();
			public ApiTransport ApiTransport { get; }
			public ApiSession ApiSession { get; }
			public ClearinghouseApiClient Client { get; }

			public Rig(bool isServed=true) {
				FakeApiServer=ApiTestKit.StartServer();
				Fake.IsAttachmentRequirementsServed=isServed;
				FakeApiServer.Clearinghouse=Fake;
				ApiTransport=ApiTestKit.CreateTransport(FakeApiServer.Address,new List<string>());
				ApiSession=ApiSession.Open(ApiTransport,TimeProvider.System,7,ApiAuthMethod.Password,"EXAMPLE-WS1",null);
				Client=new ClearinghouseApiClient(() => ApiSession);
				Fake.ListPayers.Add(MakePayer(3,carrierNum:53,payerId:"EX00003"));
				Fake.ListPayers.Add(MakePayer(4,carrierNum:54,payerId:"EX00004"));
			}

			public List<RecordedRequest> GetRequirementCalls() {
				return FakeApiServer.GetRequests().Where(x => x.PathAndQuery.Contains("/AttachmentRequirements",StringComparison.Ordinal)).ToList();
			}

			public Dictionary<long,string> GetWarnings(params OpenPmsApiAttachmentRequirements.ClaimToCheck[] arrayClaims) {
				return OpenPmsApiAttachmentRequirements.GetWarnings(arrayClaims,Client.ListPayers,Client.GetAttachmentRequirements);
			}

			public void Dispose() {
				ApiTransport.Dispose();
				FakeApiServer.Dispose();
			}
		}

		private static ClearinghousePayer MakePayer(long payerNum,long carrierNum,string payerId) {
			return new ClearinghousePayer { PayerNum=payerNum,Name="Example Payer "+payerNum,PayerIds=new List<string> { payerId },
				CarrierNums=new List<long> { carrierNum },ElectronicClaims="Automatic" };
		}

		private static OpenPmsApiAttachmentRequirements.ClaimToCheck MakeClaim(long claimNum,long carrierNum,string electId,string[] arrayCodes,
			params string[] arrayTypesOnClaim)
		{
			return new OpenPmsApiAttachmentRequirements.ClaimToCheck { ClaimNum=claimNum,CarrierNum=carrierNum,ElectId=electId,
				ListProcCodes=arrayCodes.ToList(),HashSetTypesOnClaim=new HashSet<string>(arrayTypesOnClaim,StringComparer.OrdinalIgnoreCase) };
		}

		private static GetClearinghousePayerAttachmentRequirementsResponseItemsItem MakeItem(string procCode,params string[] arrayRequired) {
			return new GetClearinghousePayerAttachmentRequirementsResponseItemsItem { ProcCode=procCode,Required=arrayRequired.ToList(),
				Recommended=new List<string> { "XP" },Note="A note is not a warning." };
		}

		[TestMethod]
		public void ReportTypesOnClaim_FromTheBoxesCountsImagesAndNarrative() {
			Claim claim=new Claim { AttachedFlags="",Narrative="",Attachments=new List<ClaimAttach>() };
			Assert.AreEqual(0,OpenPmsApiAttachmentRequirements.GetReportTypesOnClaim(claim).Count,"Nothing attached shows nothing.");
			claim.AttachedFlags="Mail,EoB,Perio,Note,Misc";
			claim.Radiographs=2;
			claim.AttachedModels=1;
			CollectionAssert.AreEquivalent(new[] { "EB","P6","03","OZ","RB","DA" },OpenPmsApiAttachmentRequirements.GetReportTypesOnClaim(claim).ToList());
			Claim claimImages=new Claim { AttachedFlags="",Narrative="Tooth fractured.",AttachedImages=1,
				Attachments=new List<ClaimAttach> { new ClaimAttach { DisplayedFileName="example.jpg" } } };
			CollectionAssert.AreEquivalent(new[] { "03","OZ","XP" },OpenPmsApiAttachmentRequirements.GetReportTypesOnClaim(claimImages).ToList(),
				"A narrative typed in, an image count (photographs) and images in the list (support data).");
		}

		[TestMethod]
		public void FindPayer_ByCarrierFirst_ThenByElectronicIdIgnoringCase() {
			List<ClearinghousePayer> listPayers=new List<ClearinghousePayer> { MakePayer(3,53,"EX00003"),MakePayer(4,54,"EX00004") };
			Assert.AreEqual(4,OpenPmsApiAttachmentRequirements.FindPayer(listPayers,54,"EX00003")!.PayerNum,"The payer listing the carrier wins.");
			Assert.AreEqual(3,OpenPmsApiAttachmentRequirements.FindPayer(listPayers,99," ex00003 ")!.PayerNum,"Else the electronic ID.");
			Assert.IsNull(OpenPmsApiAttachmentRequirements.FindPayer(listPayers,99,"EX99999"));
			Assert.IsNull(OpenPmsApiAttachmentRequirements.FindPayer(listPayers,0,""),"No carrier and no ID: none.");
		}

		[TestMethod]
		public void Warning_NamesEachMissingRequiredType_WithItsCodes() {
			List<GetClearinghousePayerAttachmentRequirementsResponseItemsItem> listItems=new List<GetClearinghousePayerAttachmentRequirementsResponseItemsItem> {
				MakeItem("D2740","RB"),MakeItem("D2750","RB","03"),MakeItem("D4341","P6","RB"),MakeItem("D1110") };
			Assert.AreEqual("Payer requires radiographs for D2740/D2750/D4341; a narrative for D2750; periodontal charts for D4341",
				OpenPmsApiAttachmentRequirements.GetWarning(listItems,new HashSet<string>()));
			Assert.AreEqual("Payer requires periodontal charts for D4341",
				OpenPmsApiAttachmentRequirements.GetWarning(listItems,new HashSet<string>(new[] { "rb","03" },StringComparer.OrdinalIgnoreCase)),
				"Types the claim shows are not warned; recommended types and notes never are.");
			Assert.AreEqual("",OpenPmsApiAttachmentRequirements.GetWarning(new[] { MakeItem("D1110") },new HashSet<string>()),"Nothing required: no warning.");
			Assert.AreEqual("Payer requires ZZ for D9999",OpenPmsApiAttachmentRequirements.GetWarning(new[] { MakeItem("D9999","ZZ") },new HashSet<string>()),
				"A type the program does not know is named by its code.");
		}

		[TestMethod]
		public void Warnings_ThroughTheApi_OneCallPerPayerAndCodeSet() {
			using Rig rig=new Rig();
			rig.Fake.DictRequired[(3,"D2740")]=new List<string> { "RB" };
			rig.Fake.DictRequired[(4,"D4341")]=new List<string> { "P6" };
			Dictionary<long,string> dictWarnings=rig.GetWarnings(
				MakeClaim(101,53,"",new[] { "D2740","d1110" }),
				MakeClaim(102,0,"ex00003",new[] { "D1110","D2740" },"RB"),//the same payer and codes: no second call; radiographs attached
				MakeClaim(103,54,"EX00004",new[] { "D4341" }),
				MakeClaim(104,77,"EX77777",new[] { "D2740" }),//a payer the API does not know
				MakeClaim(105,53,"",new string[0]));//no codes
			Assert.AreEqual("Payer requires radiographs for D2740",dictWarnings[101]);
			Assert.IsFalse(dictWarnings.ContainsKey(102),"The claim shows radiographs.");
			Assert.AreEqual("Payer requires periodontal charts for D4341",dictWarnings[103]);
			Assert.AreEqual(2,dictWarnings.Count);
			List<RecordedRequest> listCalls=rig.GetRequirementCalls();
			Assert.AreEqual(2,listCalls.Count,"One call per payer and code set.");
			StringAssert.Contains(listCalls[0].PathAndQuery,"/clearinghouse/payers/3/AttachmentRequirements?ProcCodes=D1110%2CD2740");
			StringAssert.Contains(listCalls[1].PathAndQuery,"/clearinghouse/payers/4/AttachmentRequirements?ProcCodes=D4341");
		}

		[TestMethod]
		public void Warnings_ApiWithoutTheOperationOrFailing_GiveNone() {
			using(Rig rig=new Rig(isServed:false)) {
				rig.Fake.DictRequired[(3,"D2740")]=new List<string> { "RB" };
				Assert.AreEqual(0,rig.GetWarnings(MakeClaim(101,53,"",new[] { "D2740" })).Count,"Not served: no warning, nothing asked.");
				Assert.AreEqual(0,rig.GetRequirementCalls().Count);
			}
			using(Rig rig=new Rig()) {
				rig.Fake.IsPayersForbidden=true;
				Assert.AreEqual(0,rig.GetWarnings(MakeClaim(101,53,"",new[] { "D2740" })).Count,"A refusal stops the checks without a warning.");
			}
			Dictionary<long,string> dictWarnings=OpenPmsApiAttachmentRequirements.GetWarnings(
				new[] { MakeClaim(101,53,"",new[] { "D2740" }),MakeClaim(102,54,"",new[] { "D4341" }) },
				() => new List<ClearinghousePayer> { MakePayer(3,53,"EX00003"),MakePayer(4,54,"EX00004") },
				(payerNum,listCodes) => payerNum==3 ? new List<GetClearinghousePayerAttachmentRequirementsResponseItemsItem> { MakeItem("D2740","RB") }
					: throw new ApiException("getClearinghousePayerAttachmentRequirements",0,"unreachable","",""));
			Assert.AreEqual("Payer requires radiographs for D2740",dictWarnings[101],"The warnings found before a failure are kept.");
			Assert.AreEqual(1,dictWarnings.Count);
		}
	}
}
