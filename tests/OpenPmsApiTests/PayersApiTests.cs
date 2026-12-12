// CH-PAYERS (docs/specs/clearinghouse-followups.md, section 5; docs/port-notes/CH-PAYERS.md): Edit Payer and Add Payer against the fake API. The
// fields to and from the schema (the fax number's forms, the address choice, the channel order), only the changed fields sent with If-Match and a
// cleared one as null, a 412, a payer the API made with its payer IDs read only (and the API's 422 when sent anyway), a create replayed by its
// key, a 409, an API without Add, 403 and an API that does not answer. Fictional names and numbers only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Clearinghouse;
using OpenPmsDentalBusiness.Eclaims;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class PayersApiTests {
		private sealed class Rig:IDisposable {
			public FakeApiServer FakeApiServer { get; }
			public FakeClearinghouseApi Fake { get; }=new FakeClearinghouseApi();
			public ApiTransport ApiTransport { get; }
			public ApiSession ApiSession { get; }
			public ClearinghouseApiClient Client { get; }

			public Rig(bool isCreateServed=true) {
				FakeApiServer=ApiTestKit.StartServer();
				Fake.IsPayerCreateServed=isCreateServed;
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

		private static readonly ClearinghouseAddress _addressCarrier=new ClearinghouseAddress { Name="Example Dental Plan",Address="PO Box 0100",
			City="Springfield",State="ST",Zip="00010" };
		///<summary>CH-PAYERCARRIER: the carriers' values as Edit Payer reads them from the practice database.</summary>
		private static readonly PayerCarrierValues _carrierValues=new PayerCarrierValues { Address=_addressCarrier,AddressCarrierNum=51,TaxIdCarrierNum=51 };

		private static void ClearAddress(PayerEdit payerEdit) {
			payerEdit.Address="";
			payerEdit.Address2="";
			payerEdit.City="";
			payerEdit.State="";
			payerEdit.Zip="";
		}

		///<summary>A payer the API made (electronic, its carrier's address for mail).</summary>
		private static ClearinghousePayer MakeApiPayer(long payerNum) {
			ClearinghousePayer clearinghousePayer=new ClearinghousePayer { PayerNum=payerNum,Name="Example Dental Plan",PayerIds=new List<string> { "EX001" },
				CarrierNums=new List<long> { 51 },ElectronicClaims="Held",IsPracticeAdded=false };
			clearinghousePayer.Channels.Add(new ClearinghousePayerChannel { Channel="Electronic",State="Ok",Transactions=new List<string> { "Claims837" } });
			clearinghousePayer.Channels.Add(new ClearinghousePayerChannel { Channel="Mail",State="Ok",Address=_addressCarrier,
				Transactions=new List<string> { "Claims837" } });
			return clearinghousePayer;
		}

		///<summary>A payer the practice added, reached by fax and mail at its own address.</summary>
		private static ClearinghousePayer MakeAddedPayer(long payerNum) {
			ClearinghousePayer clearinghousePayer=new ClearinghousePayer { PayerNum=payerNum,Name="Sample Benefits",PayerIds=new List<string> { "EX200" },
				CarrierNums=new List<long>(),ElectronicClaims="Held",IsPracticeAdded=true,TaxId="000000001",Notes="Fictional",
				ChannelOrder=new List<string> { "Electronic","Fax","Mail" } };
			clearinghousePayer.Channels.Add(new ClearinghousePayerChannel { Channel="Fax",State="Disabled",StateDetail="Faxing is not turned on",
				FaxNumber="+15550100123",Transactions=new List<string>() });
			clearinghousePayer.Channels.Add(new ClearinghousePayerChannel { Channel="Mail",State="Ok",Transactions=new List<string> { "Claims837" },
				Address=new ClearinghouseAddress { Name="Sample Benefits",Address="100 Example Way",City="Example City",State="EX",Zip="00020-0001" } });
			return clearinghousePayer;
		}

		[TestMethod]
		public void FromPayer_FaxDigits_CarrierAddress_ChannelOrder_ReadOnlyIds() {
			PayerEdit payerEditApi=OpenPmsApiPayers.FromPayer(MakeApiPayer(3),_carrierValues);
			Assert.IsTrue(payerEditApi.HasCarriers(),"CH-PAYERCARRIER: its address and tax ID are its carriers'.");
			Assert.AreEqual("",payerEditApi.Address,"None of its own shown.");
			Assert.AreEqual("",payerEditApi.FaxDigits);
			Assert.IsFalse(payerEditApi.IsPracticeAdded,"Its payer IDs are read only.");
			CollectionAssert.AreEqual(new List<string> { "Electronic","Mail" },payerEditApi.ListChannelOrder,"The offered channels, default order.");
			PayerEdit payerEditAdded=OpenPmsApiPayers.FromPayer(MakeAddedPayer(4),_carrierValues);
			Assert.IsFalse(payerEditAdded.HasCarriers());
			Assert.AreEqual("100 Example Way",payerEditAdded.Address);
			Assert.AreEqual("00020-0001",payerEditAdded.Zip);
			Assert.AreEqual("5550100123",payerEditAdded.FaxDigits);
			Assert.AreEqual("000000001",payerEditAdded.TaxId);
			CollectionAssert.AreEqual(new List<string> { "Fax","Mail" },payerEditAdded.ListChannelOrder);
			Assert.AreEqual("Fax: Disabled - Faxing is not turned on",payerEditAdded.ListChannelLines[0]);
			Assert.AreEqual("",OpenPmsApiPayers.FromPayer(MakeApiPayer(3),new PayerCarrierValues()).Address,
				"No carrier address known: still none of the payer's own (CH-PAYERCARRIER).");
		}

		[TestMethod]
		public void Fax_TenDigitsInAnyForm_SentAsE164() {
			Assert.IsTrue(OpenPmsApiPayers.TryParseFax("(555) 010-0123",out string? e164));
			Assert.AreEqual("+15550100123",e164);
			Assert.IsTrue(OpenPmsApiPayers.TryParseFax("1-555-010-0123",out e164));
			Assert.AreEqual("+15550100123",e164);
			Assert.IsTrue(OpenPmsApiPayers.TryParseFax("  ",out e164));
			Assert.IsNull(e164,"Blank: no fax number.");
			Assert.IsFalse(OpenPmsApiPayers.TryParseFax("555-0100",out _),"Seven digits.");
			Assert.IsFalse(OpenPmsApiPayers.TryParseFax("555 010 012x",out _));
			Assert.IsFalse(OpenPmsApiPayers.TryParseFax("055-010-0123",out _),"An area code never starts with 0.");
			Assert.AreEqual("5550100123",OpenPmsApiPayers.GetFaxDigits("+15550100123"));
			Assert.AreEqual("",OpenPmsApiPayers.GetFaxDigits("+445550100123"),"Not a North American number: not shown as one.");
		}

		[TestMethod]
		public void Validate_RefusesWhole_WithTheReason() {
			PayerEdit payerEdit=OpenPmsApiPayers.FromPayer(MakeAddedPayer(4),_carrierValues);
			Assert.AreEqual("",OpenPmsApiPayers.Validate(payerEdit,isCreate:false));
			payerEdit.State="E";
			Assert.AreEqual(OpenPmsApiPayers.MessageAddressInvalid,OpenPmsApiPayers.Validate(payerEdit,false));
			payerEdit.State="EX";
			payerEdit.Zip="0002";
			Assert.AreEqual(OpenPmsApiPayers.MessageAddressInvalid,OpenPmsApiPayers.Validate(payerEdit,false));
			ClearAddress(payerEdit);
			Assert.AreEqual("",OpenPmsApiPayers.Validate(payerEdit,false),"No address typed: none, nothing checked.");
			payerEdit.TaxId="12-345678";
			Assert.AreEqual(OpenPmsApiPayers.MessageTaxIdInvalid,OpenPmsApiPayers.Validate(payerEdit,false));
			payerEdit.TaxId="12-3456789";
			Assert.AreEqual("",OpenPmsApiPayers.Validate(payerEdit,false));
			payerEdit.Notes=new string('x',1001);
			Assert.AreEqual(OpenPmsApiPayers.MessageNotesTooLong,OpenPmsApiPayers.Validate(payerEdit,false));
			payerEdit.Notes="Line one\r\nline two";
			payerEdit.City="Example\tCity";
			Assert.AreEqual(OpenPmsApiPayers.MessageTextInvalid,OpenPmsApiPayers.Validate(payerEdit,false));
			PayerEdit payerEditNew=OpenPmsApiPayers.MakeNew();
			Assert.AreEqual(OpenPmsApiPayers.MessageNameRequired,OpenPmsApiPayers.Validate(payerEditNew,isCreate:true));
			payerEditNew.Name="Sample Benefits";
			Assert.AreEqual(OpenPmsApiPayers.MessageCreateNeedsRoute,OpenPmsApiPayers.Validate(payerEditNew,true),"Neither fax nor address.");
			payerEditNew.FaxDigits="555-010-0123";
			Assert.AreEqual(OpenPmsApiPayers.MessageCreateNeedsRoute,OpenPmsApiPayers.Validate(payerEditNew,true),"Neither payer IDs nor carriers.");
			Assert.IsTrue(OpenPmsApiPayers.TryParsePayerIds("ex200, EX201",out List<string> listIds));
			payerEditNew.ListPayerIds=listIds;
			Assert.AreEqual("",OpenPmsApiPayers.Validate(payerEditNew,true));
			Assert.IsFalse(OpenPmsApiPayers.TryParsePayerIds("EX200, EX200",out _),"None twice.");
			Assert.IsFalse(OpenPmsApiPayers.TryParsePayerIds("EX-200",out _));
		}

		[TestMethod]
		public void MakeUpdate_OnlyTheChangedFields_ClearedOnesAsNull() {
			ClearinghousePayer clearinghousePayer=MakeAddedPayer(4);
			PayerEdit original=OpenPmsApiPayers.FromPayer(clearinghousePayer,_carrierValues);
			Assert.IsNull(OpenPmsApiPayers.MakeUpdate(original,original.Copy(),clearinghousePayer.ChannelOrder,out List<string> listNull),"Nothing changed.");
			Assert.AreEqual(0,listNull.Count);
			PayerEdit edited=original.Copy();
			edited.FaxDigits="";
			ClearAddress(edited);
			edited.TaxId="";
			OpenPmsApiPayers.MoveChannel(edited.ListChannelOrder,1,-1);
			ClearinghousePayerUpdate? clearinghousePayerUpdate=OpenPmsApiPayers.MakeUpdate(original,edited,clearinghousePayer.ChannelOrder,out listNull);
			Assert.IsNotNull(clearinghousePayerUpdate);
			CollectionAssert.AreEquivalent(new List<string> { "FaxNumber","Address","TaxId" },listNull);
			CollectionAssert.AreEqual(new List<string> { "Mail","Fax","Electronic" },clearinghousePayerUpdate.ChannelOrder,
				"The offered ones as ordered, then the rest of the payer's order.");
			Assert.IsNull(clearinghousePayerUpdate.Notes);
			Assert.IsNull(clearinghousePayerUpdate.PayerIds);
			Assert.IsNull(clearinghousePayerUpdate.ElectronicClaims);
		}

		[TestMethod]
		public void Save_SendsIfMatch_AndOnlyTheChanges() {
			using Rig rig=new Rig();
			rig.Fake.ListPayers.Add(MakeAddedPayer(4));
			Assert.IsTrue(OpenPmsApiPayers.Load(rig.Client,4,out ClearinghousePayer? clearinghousePayer,out string eTag,out string message),message);
			PayerEdit original=OpenPmsApiPayers.FromPayer(clearinghousePayer!,_carrierValues);
			PayerEdit edited=original.Copy();
			edited.FaxDigits="555-010-0199";
			edited.Notes="";
			Assert.IsTrue(OpenPmsApiPayers.Save(rig.Client,4,eTag,original,edited,clearinghousePayer!.ChannelOrder,out ClearinghousePayer? payerSaved,
				out bool isReloadNeeded,out message),message);
			Assert.IsFalse(isReloadNeeded);
			RecordedRequest recordedRequest=rig.GetRequests("/clearinghouse/payers/4","PUT").Single();
			Assert.AreEqual(eTag,recordedRequest.GetHeader("If-Match"));
			using JsonDocument jsonDocument=JsonDocument.Parse(recordedRequest.Body);
			CollectionAssert.AreEquivalent(new List<string> { "FaxNumber","Notes" },jsonDocument.RootElement.EnumerateObject().Select(x => x.Name).ToList());
			Assert.AreEqual("+15550100199",jsonDocument.RootElement.GetProperty("FaxNumber").GetString());
			Assert.AreEqual(JsonValueKind.Null,jsonDocument.RootElement.GetProperty("Notes").ValueKind,"Cleared: sent as null.");
			Assert.AreEqual("+15550100199",payerSaved!.Channels.Single(x => x.Channel=="Fax").FaxNumber);
			Assert.IsNull(payerSaved.Notes);
			Assert.IsTrue(OpenPmsApiPayers.Save(rig.Client,4,eTag,original,original.Copy(),null,out payerSaved,out _,out message),"Nothing changed: nothing sent.");
			Assert.IsNull(payerSaved);
			Assert.AreEqual(1,rig.GetRequests("/clearinghouse/payers/4","PUT").Count);
		}

		[TestMethod]
		public void Save_PayerChangedMeanwhile_412_SaysSo_AndReloads() {
			using Rig rig=new Rig();
			rig.Fake.ListPayers.Add(MakeApiPayer(3));
			rig.Fake.PayerNumChangedAfterRead=3;
			OpenPmsApiPayers.Load(rig.Client,3,out ClearinghousePayer? clearinghousePayer,out string eTag,out _);
			PayerEdit original=OpenPmsApiPayers.FromPayer(clearinghousePayer!,_carrierValues);
			PayerEdit edited=original.Copy();
			edited.IsAutomatic=true;
			Assert.IsFalse(OpenPmsApiPayers.Save(rig.Client,3,eTag,original,edited,null,out _,out bool isReloadNeeded,out string message));
			Assert.IsTrue(isReloadNeeded);
			Assert.AreEqual(OpenPmsApiPayers.MessagePayerChanged,message);
			Assert.AreEqual("Held",rig.Fake.ListPayers[0].ElectronicClaims);
		}

		[TestMethod]
		public void Save_PayerIdsOfAPayerTheApiMade_NeverSent_TheApiRefuses422() {
			using Rig rig=new Rig();
			rig.Fake.ListPayers.Add(MakeApiPayer(3));
			OpenPmsApiPayers.Load(rig.Client,3,out ClearinghousePayer? clearinghousePayer,out string eTag,out _);
			PayerEdit original=OpenPmsApiPayers.FromPayer(clearinghousePayer!,_carrierValues);
			PayerEdit edited=original.Copy();
			edited.ListPayerIds=new List<string> { "EX999" };
			Assert.IsNull(OpenPmsApiPayers.MakeUpdate(original,edited,null,out _),"A payer the API made: its IDs are not sent.");
			ClearinghousePayerUpdate clearinghousePayerUpdate=new ClearinghousePayerUpdate { PayerIds=new List<string> { "EX999" } };
			ApiException ex=Assert.ThrowsExactly<ApiException>(() => rig.Client.UpdatePayer(3,eTag,clearinghousePayerUpdate,null));
			Assert.AreEqual(422,ex.Status);
		}

		[TestMethod]
		public void Save_APayerIdAnotherPayerHas_409_InTheApisWords() {
			using Rig rig=new Rig();
			rig.Fake.ListPayers.Add(MakeApiPayer(3));
			rig.Fake.ListPayers.Add(MakeAddedPayer(4));
			OpenPmsApiPayers.Load(rig.Client,4,out ClearinghousePayer? clearinghousePayer,out string eTag,out _);
			PayerEdit original=OpenPmsApiPayers.FromPayer(clearinghousePayer!,_carrierValues);
			PayerEdit edited=original.Copy();
			edited.ListPayerIds=new List<string> { "EX200","EX001" };
			Assert.IsFalse(OpenPmsApiPayers.Save(rig.Client,4,eTag,original,edited,null,out _,out bool isReloadNeeded,out string message));
			Assert.IsFalse(isReloadNeeded);
			StringAssert.Contains(message,"A payer ID belongs to another payer");
		}

		[TestMethod]
		public void Create_WithTheWindowsKey_ReplayedWhenSentAgain() {
			using Rig rig=new Rig();
			rig.Fake.AddressCarrier=_addressCarrier;
			PayerEdit payerEdit=OpenPmsApiPayers.MakeNew();
			payerEdit.Name=" Sample Benefits ";
			payerEdit.ListPayerIds=new List<string> { "EX300" };
			payerEdit.FaxDigits="555 010 0123";
			payerEdit.Address="100 Example Way";
			payerEdit.City="Example City";
			payerEdit.State="ex";
			payerEdit.Zip="000201234";
			payerEdit.TaxId="00-0000001";
			Assert.AreEqual("",OpenPmsApiPayers.Validate(payerEdit,true));
			string key=OpenPmsApiPayers.MakeCreateKey();
			StringAssert.StartsWith(key,"opms-payer-");
			Assert.IsTrue(OpenPmsApiPayers.Create(rig.Client,payerEdit,key,out ClearinghousePayer? clearinghousePayer,out string message),message);
			Assert.IsTrue(clearinghousePayer!.IsPracticeAdded==true);
			RecordedRequest recordedRequest=rig.GetRequests("/clearinghouse/payers","POST").Single();
			Assert.AreEqual(key,recordedRequest.GetHeader("Idempotency-Key"));
			using JsonDocument jsonDocument=JsonDocument.Parse(recordedRequest.Body);
			JsonElement root=jsonDocument.RootElement;
			Assert.AreEqual("Sample Benefits",root.GetProperty("Name").GetString());
			Assert.AreEqual("+15550100123",root.GetProperty("FaxNumber").GetString());
			Assert.AreEqual("EX",root.GetProperty("Address").GetProperty("State").GetString());
			Assert.AreEqual("00020-1234",root.GetProperty("Address").GetProperty("Zip").GetString());
			Assert.AreEqual("000000001",root.GetProperty("TaxId").GetString());
			Assert.IsFalse(root.TryGetProperty("Notes",out _),"Empty fields are left out.");
			Assert.IsTrue(OpenPmsApiPayers.Create(rig.Client,payerEdit,key,out ClearinghousePayer? payerAgain,out message),"Replayed: "+message);
			Assert.AreEqual(clearinghousePayer.PayerNum,payerAgain!.PayerNum);
			Assert.AreEqual(1,rig.Fake.ListPayerCreates.Count,"Added once.");
		}

		[TestMethod]
		public void Create_APayerIdTaken_409_NotServed_Forbidden_NotAnswering() {
			using Rig rig=new Rig();
			rig.Fake.ListPayers.Add(MakeApiPayer(3));
			PayerEdit payerEdit=OpenPmsApiPayers.MakeNew();
			payerEdit.Name="Sample Benefits";
			payerEdit.ListPayerIds=new List<string> { "EX001" };
			payerEdit.FaxDigits="5550100123";
			Assert.IsFalse(OpenPmsApiPayers.Create(rig.Client,payerEdit,OpenPmsApiPayers.MakeCreateKey(),out _,out string message));
			StringAssert.Contains(message,"A payer ID belongs to another payer");
			rig.Fake.IsPayersForbidden=true;
			Assert.IsFalse(OpenPmsApiPayers.Load(rig.Client,3,out _,out _,out message));
			Assert.AreNotEqual("",message,"403: the API's words.");
			rig.Fake.IsPayersForbidden=false;
			rig.Fake.IsPayersDropped=true;
			Assert.IsFalse(OpenPmsApiPayers.Load(rig.Client,3,out _,out _,out message));
			Assert.AreNotEqual("",message,"Not answering.");
			using Rig rigOld=new Rig(isCreateServed:false);
			Assert.IsFalse(OpenPmsApiPayers.Create(rigOld.Client,payerEdit,OpenPmsApiPayers.MakeCreateKey(),out _,out message));
			Assert.AreEqual(ClearinghouseApiClient.MessageNotServedPayerCreate,message);
			Assert.AreEqual(0,rigOld.GetRequests("/clearinghouse/payers","POST").Count);
		}

		[TestMethod]
		public void Load_UnknownPayer_404() {
			using Rig rig=new Rig();
			Assert.IsFalse(OpenPmsApiPayers.Load(rig.Client,77,out ClearinghousePayer? clearinghousePayer,out _,out string message));
			Assert.IsNull(clearinghousePayer);
			Assert.AreNotEqual("",message);
		}
	}
}
