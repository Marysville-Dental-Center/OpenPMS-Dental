// CH-PAYERCARRIER (docs/specs/consistency-fixes.md, section 2; docs/port-notes/CH-PAYERCARRIER.md): a payer's claims address and tax ID come
// from its carriers, against the fake API. The carriers' values chosen (the first complete address, the first nine-digit tax ID, differing tax
// IDs), Edit Payer's lines, no Address or TaxId ever sent for a payer with carriers, both cleared when carriers are added (the question first),
// a payer with no carrier keeping its typed ones, the API's 422 from_carrier in its words, the carriers not sent electronically and those
// whose electronic ID names another payer, and Edit Carrier's payer (listClearinghousePayers by CarrierNum). Fictional names and numbers only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Clearinghouse;
using OpenPmsDentalBusiness.Eclaims;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class PayerCarrierTests {
		private sealed class Rig:IDisposable {
			public FakeApiServer FakeApiServer { get; }
			public FakeClearinghouseApi Fake { get; }=new FakeClearinghouseApi();
			public ApiTransport ApiTransport { get; }
			public ApiSession ApiSession { get; }
			public ClearinghouseApiClient Client { get; }

			public Rig() {
				FakeApiServer=ApiTestKit.StartServer();
				FakeApiServer.Clearinghouse=Fake;
				ApiTransport=ApiTestKit.CreateTransport(FakeApiServer.Address,new List<string>());
				ApiSession=ApiSession.Open(ApiTransport,TimeProvider.System,7,ApiAuthMethod.Password,"EXAMPLE-WS1",null);
				Client=new ClearinghouseApiClient(() => ApiSession);
			}

			public List<RecordedRequest> GetRequests(string pathStart,string method) {
				return FakeApiServer.GetRequests().Where(x => x.Method==method && x.PathAndQuery.StartsWith("/api/v1"+pathStart,StringComparison.Ordinal)).ToList();
			}

			public void Dispose() {
				ApiTransport.Dispose();
				FakeApiServer.Dispose();
			}
		}

		private static string Same(string text) {
			return text;
		}

		private static Carrier MakeCarrier(long carrierNum,string name,string address,string tin,string electId="EX001",
			NoSendElectType noSendElectType=NoSendElectType.SendElect)
		{
			return new Carrier { CarrierNum=carrierNum,CarrierName=name,Address=address,Address2="",City=address=="" ? "" : "Springfield",
				State=address=="" ? "" : "ST",Zip=address=="" ? "" : "00010",TIN=tin,ElectID=electId,NoSendElect=noSendElectType };
		}

		///<summary>A payer the API made, with two carriers.</summary>
		private static ClearinghousePayer MakeCarrierPayer(long payerNum) {
			ClearinghousePayer clearinghousePayer=new ClearinghousePayer { PayerNum=payerNum,Name="Example Dental Plan",PayerIds=new List<string> { "EX001" },
				CarrierNums=new List<long> { 51,52 },ElectronicClaims="Held",IsPracticeAdded=false };
			clearinghousePayer.Channels.Add(new ClearinghousePayerChannel { Channel="Electronic",State="Ok",Transactions=new List<string> { "Claims837" } });
			clearinghousePayer.Channels.Add(new ClearinghousePayerChannel { Channel="Mail",State="Ok",Transactions=new List<string> { "Claims837" },
				Address=new ClearinghouseAddress { Name="Example Dental Plan",Address="PO Box 0100",City="Springfield",State="ST",Zip="00010" } });
			return clearinghousePayer;
		}

		///<summary>A payer the practice added with no carrier: its own address and tax ID.</summary>
		private static ClearinghousePayer MakeOwnPayer(long payerNum) {
			ClearinghousePayer clearinghousePayer=new ClearinghousePayer { PayerNum=payerNum,Name="Sample Benefits",PayerIds=new List<string> { "EX200" },
				CarrierNums=new List<long>(),ElectronicClaims="Held",IsPracticeAdded=true,TaxId="000000001" };
			clearinghousePayer.Channels.Add(new ClearinghousePayerChannel { Channel="Mail",State="Ok",Transactions=new List<string> { "Claims837" },
				Address=new ClearinghouseAddress { Name="Sample Benefits",Address="100 Example Way",City="Example City",State="EX",Zip="00020" } });
			return clearinghousePayer;
		}

		[TestMethod]
		public void GetCarrierValues_FirstCompleteAddress_FirstNineDigitTaxId_ByCarrierNum() {
			List<Carrier> listCarriers=new List<Carrier> {
				MakeCarrier(53,"Example Mutual","PO Box 0300","000000003"),
				MakeCarrier(51,"Example Dental Plan","","12-345"),//no complete address, no nine-digit tax ID
				MakeCarrier(52,"Example Dental Plan PPO","PO Box 0200","000000002"),
			};
			PayerCarrierValues payerCarrierValues=OpenPmsApiPayers.GetCarrierValues(listCarriers);
			Assert.AreEqual("PO Box 0200",payerCarrierValues.Address!.Address,"The first carrier by CarrierNum with a complete address.");
			Assert.AreEqual(52,payerCarrierValues.AddressCarrierNum);
			Assert.AreEqual("000000002",payerCarrierValues.TaxId);
			Assert.AreEqual(52,payerCarrierValues.TaxIdCarrierNum);
			Assert.AreEqual("Example Dental Plan PPO",payerCarrierValues.TaxIdCarrierName);
			Assert.IsTrue(payerCarrierValues.IsTaxIdDiffering,"Two nine-digit tax IDs.");
			Assert.AreEqual("From Example Dental Plan PPO; the carriers' tax IDs differ: this one, the first carrier's, is used.",
				OpenPmsApiPayers.GetTaxIdText(payerCarrierValues,true,Same));
			Assert.AreEqual("Example Dental Plan PPO",payerCarrierValues.AddressCarrierName);
			Assert.IsTrue(payerCarrierValues.IsAddressDiffering,"PO Box 0200 and PO Box 0300.");
			Assert.AreEqual("From Example Dental Plan PPO; the carriers' addresses differ: each claim is mailed to its own carrier's.",
				OpenPmsApiPayers.GetAddressText(payerCarrierValues,true,Same));
			Assert.AreEqual(OpenPmsApiPayers.MessageMailedToOwnCarrier,OpenPmsApiPayers.GetAddressNote(true,Same));
			PayerCarrierValues payerCarrierValuesOne=OpenPmsApiPayers.GetCarrierValues(listCarriers.Take(2));
			Assert.IsFalse(payerCarrierValuesOne.IsAddressDiffering,"One complete address.");
			Assert.AreEqual("From Example Mutual.",OpenPmsApiPayers.GetAddressText(payerCarrierValuesOne,true,Same));
			listCarriers[0].TIN="000000002";
			Assert.IsFalse(OpenPmsApiPayers.GetCarrierValues(listCarriers).IsTaxIdDiffering,"The same tax ID twice.");
			Assert.AreEqual("From Example Dental Plan PPO.",OpenPmsApiPayers.GetTaxIdText(OpenPmsApiPayers.GetCarrierValues(listCarriers),true,Same));
			PayerCarrierValues payerCarrierValuesNone=OpenPmsApiPayers.GetCarrierValues(new List<Carrier> { MakeCarrier(51,"Example Dental Plan","","") });
			Assert.IsNull(payerCarrierValuesNone.Address);
			Assert.AreEqual(51,payerCarrierValuesNone.AddressCarrierNum,"Edit Carrier... opens the first carrier when none has a complete address.");
			Assert.AreEqual(51,payerCarrierValuesNone.TaxIdCarrierNum);
			Assert.AreEqual(OpenPmsApiPayers.MessageNoCarrierAddress,OpenPmsApiPayers.GetAddressText(payerCarrierValuesNone,true,Same));
			Assert.AreEqual(OpenPmsApiPayers.MessageNoCarrierTaxId,OpenPmsApiPayers.GetTaxIdText(payerCarrierValuesNone,true,Same));
			Assert.AreEqual("12-3456789",OpenPmsApiPayers.FormatTaxId("123456789"));
		}

		[TestMethod]
		public void FromPayer_WithCarriers_ShowsTheCarriers_NoTypedValues() {
			PayerCarrierValues payerCarrierValues=OpenPmsApiPayers.GetCarrierValues(new List<Carrier> {
				MakeCarrier(51,"Example Dental Plan","PO Box 0100","000000005") });
			ClearinghousePayer clearinghousePayer=MakeCarrierPayer(3);
			clearinghousePayer.TaxId="000000009";//an own value the service has not cleared yet: not shown, not sent
			PayerEdit payerEdit=OpenPmsApiPayers.FromPayer(clearinghousePayer,payerCarrierValues);
			Assert.IsTrue(payerEdit.HasCarriers());
			Assert.AreEqual("",payerEdit.Address);
			Assert.AreEqual("",payerEdit.TaxId);
			Assert.AreEqual("000000005",payerEdit.CarrierValues.TaxId);
			Assert.AreEqual("",OpenPmsApiPayers.Validate(payerEdit,false));
			Assert.IsNull(OpenPmsApiPayers.MakeUpdate(payerEdit,payerEdit.Copy(),null,out List<string> listNull),"Nothing changed: nothing sent.");
			Assert.AreEqual(0,listNull.Count);
			PayerEdit payerEditOwn=OpenPmsApiPayers.FromPayer(MakeOwnPayer(4),new PayerCarrierValues());
			Assert.IsFalse(payerEditOwn.HasCarriers());
			Assert.AreEqual("100 Example Way",payerEditOwn.Address,"A payer with no carrier: its own address, typed.");
			Assert.AreEqual("000000001",payerEditOwn.TaxId);
			Assert.AreEqual(OpenPmsApiPayers.MessageAddressTypedHere,OpenPmsApiPayers.GetAddressNote(false,Same));
			Assert.AreEqual(OpenPmsApiPayers.MessageAddressFromCarriers,OpenPmsApiPayers.GetAddressText(payerEditOwn.CarrierValues,false,Same));
		}

		[TestMethod]
		public void Validate_TypedValuesForAPayerWithCarriers_Refused() {
			PayerEdit payerEdit=OpenPmsApiPayers.FromPayer(MakeCarrierPayer(3),new PayerCarrierValues());
			payerEdit.TaxId="00-0000007";
			Assert.AreEqual(OpenPmsApiPayers.MessageFromCarrier,OpenPmsApiPayers.Validate(payerEdit,false));
			payerEdit.TaxId="";
			payerEdit.Address="100 Example Way";
			Assert.AreEqual(OpenPmsApiPayers.MessageFromCarrier,OpenPmsApiPayers.Validate(payerEdit,false));
			payerEdit.Address="";
			Assert.AreEqual("",OpenPmsApiPayers.Validate(payerEdit,false));
			PayerEdit payerEditOwn=OpenPmsApiPayers.FromPayer(MakeOwnPayer(4),new PayerCarrierValues());
			payerEditOwn.Address="";
			payerEditOwn.City="";
			payerEditOwn.State="";
			payerEditOwn.Zip="";
			Assert.AreEqual("",OpenPmsApiPayers.Validate(payerEditOwn,false),"No address at all: none, not an invalid one.");
			Assert.IsNull(OpenPmsApiPayers.GetAddress(payerEditOwn));
			payerEditOwn.City="Example City";
			Assert.AreEqual(OpenPmsApiPayers.MessageAddressInvalid,OpenPmsApiPayers.Validate(payerEditOwn,false),"Part of one: refused whole.");
		}

		[TestMethod]
		public void MakeUpdate_CarriersAdded_AddressAndTaxIdSentAsNull_NeverAValue() {
			PayerEdit original=OpenPmsApiPayers.FromPayer(MakeOwnPayer(4),new PayerCarrierValues());
			PayerEdit edited=original.Copy();
			edited.ListCarrierNums=new List<long> { 51 };
			Assert.AreNotEqual("",OpenPmsApiPayers.GetCarriersAddedQuestion(original,edited,Same),"Typed values: asked first.");
			StringAssert.Contains(OpenPmsApiPayers.GetCarriersAddedQuestion(original,edited,Same),"100 Example Way");
			StringAssert.Contains(OpenPmsApiPayers.GetCarriersAddedQuestion(original,edited,Same),"00-0000001");
			//Without clearing (as the window does after the question), the values are still never sent while carriers are linked.
			ClearinghousePayerUpdate? clearinghousePayerUpdate=OpenPmsApiPayers.MakeUpdate(original,edited,null,out List<string> listNull);
			Assert.IsNotNull(clearinghousePayerUpdate);
			CollectionAssert.AreEquivalent(new List<string> { "Address","TaxId" },listNull);
			Assert.IsNull(clearinghousePayerUpdate.Address);
			Assert.IsNull(clearinghousePayerUpdate.TaxId);
			CollectionAssert.AreEqual(new List<long> { 51 },clearinghousePayerUpdate.CarrierNums);
			OpenPmsApiPayers.ClearTypedValues(edited);
			Assert.AreEqual("",edited.Address+edited.City+edited.State+edited.Zip+edited.TaxId);
			Assert.AreEqual("",OpenPmsApiPayers.Validate(edited,false));
			//A payer with carriers and nothing typed: adding more carriers asks nothing and sends no Address or TaxId.
			PayerEdit originalCarriers=OpenPmsApiPayers.FromPayer(MakeCarrierPayer(3),new PayerCarrierValues());
			PayerEdit editedCarriers=originalCarriers.Copy();
			editedCarriers.ListCarrierNums=new List<long> { 51,52,53 };
			Assert.AreEqual("",OpenPmsApiPayers.GetCarriersAddedQuestion(originalCarriers,editedCarriers,Same));
			OpenPmsApiPayers.MakeUpdate(originalCarriers,editedCarriers,null,out listNull);
			Assert.AreEqual(0,listNull.Count);
			//Every carrier removed: the payer types its own again.
			PayerEdit editedNone=originalCarriers.Copy();
			editedNone.ListCarrierNums=new List<long>();
			editedNone.TaxId="000000004";
			ClearinghousePayerUpdate? clearinghousePayerUpdateNone=OpenPmsApiPayers.MakeUpdate(originalCarriers,editedNone,null,out _);
			Assert.AreEqual("000000004",clearinghousePayerUpdateNone!.TaxId);
		}

		[TestMethod]
		public void Save_CarriersAdded_TheApiClearsTheOwnValues_APayerWithNoCarrierKeepsItsTypedOnes() {
			using Rig rig=new Rig();
			rig.Fake.ListPayers.Add(MakeOwnPayer(4));
			Assert.IsTrue(OpenPmsApiPayers.Load(rig.Client,4,out ClearinghousePayer? clearinghousePayer,out string eTag,out string message),message);
			PayerEdit original=OpenPmsApiPayers.FromPayer(clearinghousePayer!,new PayerCarrierValues());
			PayerEdit edited=original.Copy();
			edited.TaxId="00-0000002";
			Assert.IsTrue(OpenPmsApiPayers.Save(rig.Client,4,eTag,original,edited,null,out ClearinghousePayer? payerSaved,out _,out message),message);
			Assert.AreEqual("000000002",payerSaved!.TaxId,"A payer with no carrier keeps its typed tax ID.");
			Assert.AreEqual("Payer",payerSaved.TaxIdFrom);
			Assert.AreEqual("000000002",payerSaved.TaxIdInUse);
			Assert.IsTrue(OpenPmsApiPayers.Load(rig.Client,4,out clearinghousePayer,out eTag,out message),message);
			original=OpenPmsApiPayers.FromPayer(clearinghousePayer!,new PayerCarrierValues());
			edited=original.Copy();
			edited.ListCarrierNums=new List<long> { 51 };
			OpenPmsApiPayers.ClearTypedValues(edited);
			Assert.IsTrue(OpenPmsApiPayers.Save(rig.Client,4,eTag,original,edited,null,out payerSaved,out _,out message),message);
			string body=rig.GetRequests("/clearinghouse/payers/4","PUT").Last().Body;
			using JsonDocument jsonDocument=JsonDocument.Parse(body);
			Assert.AreEqual(JsonValueKind.Null,jsonDocument.RootElement.GetProperty("Address").ValueKind);
			Assert.AreEqual(JsonValueKind.Null,jsonDocument.RootElement.GetProperty("TaxId").ValueKind);
			Assert.IsNull(payerSaved!.TaxId);
			Assert.AreEqual("None",payerSaved.AddressFrom,"The fake's carriers have no complete address.");
			Assert.AreEqual("None",payerSaved.TaxIdFrom);
			Assert.AreEqual(1,rig.Fake.CountValuesCleared);
			CollectionAssert.Contains(rig.Fake.ListAlertCodes,"payer_values_from_carrier.4","The dropped values differed: staff are told.");
			ClearinghousePayerChannel channelMail=payerSaved.Channels.Single(x => x.Channel=="Mail");
			Assert.AreEqual("Down",channelMail.State,"No carrier with a complete address: Mail is Down, in the API's words.");
			StringAssert.Contains(channelMail.StateDetail,"Edit Carrier");
			PayerEdit payerEditShown=OpenPmsApiPayers.FromPayer(payerSaved,new PayerCarrierValues());
			Assert.AreEqual("",payerEditShown.Address,"Edit Payer shows no address of its own for a payer with carriers.");
		}

		[TestMethod]
		public void Save_AValueForAPayerWithCarriers_422FromCarrier_InTheApisWords() {
			using Rig rig=new Rig();
			rig.Fake.ListPayers.Add(MakeCarrierPayer(3));
			OpenPmsApiPayers.Load(rig.Client,3,out _,out string eTag,out _);
			ApiException ex=Assert.ThrowsExactly<ApiException>(() => rig.Client.UpdatePayer(3,eTag,new ClearinghousePayerUpdate { TaxId="000000007" },null));
			Assert.AreEqual(422,ex.Status);
			StringAssert.Contains(ex.Message,"takes its claims address and tax ID from its carriers");
			//The program never sends one: a create with carriers leaves both out.
			PayerEdit payerEdit=OpenPmsApiPayers.MakeNew();
			payerEdit.Name="Sample Benefits";
			payerEdit.ListCarrierNums=new List<long> { 54 };
			payerEdit.FaxDigits="555-010-0123";
			Assert.AreEqual("",OpenPmsApiPayers.Validate(payerEdit,true));
			Assert.IsTrue(OpenPmsApiPayers.Create(rig.Client,payerEdit,OpenPmsApiPayers.MakeCreateKey(),out _,out string message),message);
			using JsonDocument jsonDocument=JsonDocument.Parse(rig.GetRequests("/clearinghouse/payers","POST").Single().Body);
			Assert.IsFalse(jsonDocument.RootElement.TryGetProperty("Address",out JsonElement address) && address.ValueKind!=JsonValueKind.Null);
			Assert.IsFalse(jsonDocument.RootElement.TryGetProperty("TaxId",out JsonElement taxId) && taxId.ValueKind!=JsonValueKind.Null);
			PayerEdit payerEditNoRoute=OpenPmsApiPayers.MakeNew();
			payerEditNoRoute.Name="Sample Benefits";
			payerEditNoRoute.ListPayerIds=new List<string> { "EX300" };
			Assert.AreEqual(OpenPmsApiPayers.MessageCreateNeedsRoute,OpenPmsApiPayers.Validate(payerEditNoRoute,true),"No fax, no address, no carriers.");
			payerEditNoRoute.ListCarrierNums=new List<long> { 55 };
			Assert.AreEqual("",OpenPmsApiPayers.Validate(payerEditNoRoute,true),"Mailed to its carriers' address.");
		}

		[TestMethod]
		public void CarrierNotes_ClaimsFollowTheElectronicId_NotSentElectronically() {
			List<Carrier> listCarriers=new List<Carrier> {
				MakeCarrier(51,"Example Dental Plan","PO Box 0100","000000005"),
				MakeCarrier(52,"Example Dental Plan PPO","PO Box 0100","",noSendElectType:NoSendElectType.NoSendElect),
				MakeCarrier(53,"Example Mutual","PO Box 0300","",electId:"EX100",noSendElectType:NoSendElectType.NoSendSecondaryElect),
			};
			List<string> listNotes=OpenPmsApiPayers.GetCarrierNotes(listCarriers,new List<string> { "EX001" },Same);
			Assert.AreEqual(OpenPmsApiPayers.MessageClaimsFollowElectId,listNotes[0]);
			CollectionAssert.Contains(listNotes,"Example Mutual: its claims go by its electronic ID EX100 to the payer that holds it.");
			CollectionAssert.Contains(listNotes,"Example Dental Plan PPO: claims printed in the office (Edit Carrier: Don't Send Claims Electronically)");
			CollectionAssert.Contains(listNotes,"Example Mutual: secondary claims printed in the office (Edit Carrier: Don't Send Secondary Claims Electronically)");
			Assert.AreEqual(4,listNotes.Count);
			CollectionAssert.AreEqual(new List<string> { "Example Dental Plan PPO","Example Mutual" },
				OpenPmsApiPayers.GetNotSentElectronically(listCarriers).Select(x => x.CarrierName).ToList());
			CollectionAssert.AreEqual(new List<string> { OpenPmsApiPayers.MessageNoCarriers },
				OpenPmsApiPayers.GetCarrierNotes(new List<Carrier>(),new List<string> { "EX200" },Same));
		}

		[TestMethod]
		public void EditCarrier_ThePayerThatServesTheCarrier_ByCarrierNum() {
			using Rig rig=new Rig();
			rig.Fake.ListPayers.Add(MakeOwnPayer(4));
			rig.Fake.ListPayers.Add(MakeCarrierPayer(3));
			CarrierPayer carrierPayer=OpenPmsApiCarrierPayer.Find(rig.Client,52);
			Assert.IsTrue(carrierPayer.IsRead);
			Assert.AreEqual(3,carrierPayer.PayerNum);
			Assert.AreEqual("Example Dental Plan",carrierPayer.PayerName);
			StringAssert.Contains(rig.GetRequests("/clearinghouse/payers","GET").Last().PathAndQuery,"CarrierNum=52");
			Assert.AreEqual(OpenPmsApiCarrierPayer.MessageSendLine,OpenPmsApiCarrierPayer.GetLineText(carrierPayer,Same));
			Assert.IsTrue(OpenPmsApiCarrierPayer.IsPayerButtonShown(carrierPayer));
			CarrierPayer carrierPayerNone=OpenPmsApiCarrierPayer.Find(rig.Client,99);
			Assert.IsTrue(carrierPayerNone.IsRead);
			Assert.AreEqual(0,carrierPayerNone.PayerNum);
			Assert.AreEqual(OpenPmsApiCarrierPayer.MessageNoPayer,OpenPmsApiCarrierPayer.GetLineText(carrierPayerNone,Same));
			Assert.IsFalse(OpenPmsApiCarrierPayer.IsPayerButtonShown(carrierPayerNone));
			Assert.AreEqual(OpenPmsApiCarrierPayer.MessageNoPayer,OpenPmsApiCarrierPayer.GetLineText(CarrierPayer.ForNewCarrier(),Same),
				"A new carrier: no payer serves it yet, nothing asked.");
			rig.Fake.IsPayersForbidden=true;
			CarrierPayer carrierPayerForbidden=OpenPmsApiCarrierPayer.Find(rig.Client,52);
			Assert.IsFalse(carrierPayerForbidden.IsRead);
			Assert.AreNotEqual("",carrierPayerForbidden.Message,"403: the API's words.");
			Assert.AreEqual(OpenPmsApiCarrierPayer.MessageSendLine,OpenPmsApiCarrierPayer.GetLineText(carrierPayerForbidden,Same),"Unread: the line as it is.");
			Assert.IsTrue(OpenPmsApiCarrierPayer.IsPayerButtonShown(carrierPayerForbidden),"Payer... reads again when pressed.");
			rig.Fake.IsPayersForbidden=false;
			rig.Fake.IsPayersDropped=true;
			Assert.IsFalse(OpenPmsApiCarrierPayer.Find(rig.Client,52).IsRead,"Not answering.");
			Assert.IsTrue(OpenPmsApiCarrierPayer.IsLineShown(EclaimsCommBridge.OpenPmsApi,true));
			Assert.IsFalse(OpenPmsApiCarrierPayer.IsLineShown(EclaimsCommBridge.ClaimConnect,true),"Another clearinghouse: no line.");
			Assert.IsFalse(OpenPmsApiCarrierPayer.IsLineShown(EclaimsCommBridge.OpenPmsApi,false),"No API address: no line.");
		}
	}
}
