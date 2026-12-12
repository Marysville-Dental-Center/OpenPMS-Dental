// PAYERS-ONE (docs/specs/consistency-fixes.md, section 5; docs/port-notes/PAYERS-ONE.md): one payer list, Clearinghouse Payers, while the
// OpenPMS API is the dental clearinghouse. Which window Setup's Payer IDs opens and Insurance Plan's Search IDs picks from (the API as the
// dental default or not, no API address), when Clearinghouse Payers offers Open Dental's Payer IDs, the search sent as Q, the Medicaid value
// read and written as the 837 reads it (electid's first row of a payer ID), the picker's payer IDs, and the payer names beside an electronic ID
// from the fake API (PayerId) or from electid when the API does not answer. No database: electid rows are made here. Fictional names and IDs.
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

namespace OpenPmsApi.Tests {
	[TestClass]
	public class PayersOneTests {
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
				Fake.ListPayers.Add(MakePayer(1,"Example Dental Plan","EX001","EX002"));
				Fake.ListPayers.Add(MakePayer(2,"Example Mutual","EX100"));
				Fake.ListPayers.Add(MakePayer(3,"Sample Benefits","EX100"));
			}

			public List<RecordedRequest> GetPayerLists() {
				return FakeApiServer.GetRequests().Where(x => x.Method=="GET" && x.PathAndQuery.StartsWith("/api/v1/clearinghouse/payers?",StringComparison.Ordinal))
					.ToList();
			}

			public void Dispose() {
				ApiTransport.Dispose();
				FakeApiServer.Dispose();
			}
		}

		private static ClearinghousePayer MakePayer(long payerNum,string name,params string[] arrayPayerIds) {
			ClearinghousePayer clearinghousePayer=new ClearinghousePayer { PayerNum=payerNum,Name=name,PayerIds=arrayPayerIds.ToList(),
				CarrierNums=new List<long>(),ElectronicClaims="Held",IsPracticeAdded=false };
			clearinghousePayer.Channels.Add(new ClearinghousePayerChannel { Channel="Electronic",State="Ok",Transactions=new List<string> { "Claims837" } });
			return clearinghousePayer;
		}

		private static ElectID MakeElectId(string payerId,string name,bool isMedicaid,EclaimsCommBridge commBridge=EclaimsCommBridge.None) {
			return new ElectID { PayorID=payerId,CarrierName=name,IsMedicaid=isMedicaid,ProviderTypes="",Comments="",CommBridge=commBridge,Attributes="" };
		}

		private static List<string> ElectIdNames(string payerId) {
			return new List<string> { "From electid "+payerId };
		}

		[TestMethod]
		public void PayerIdsMenu_OpensClearinghousePayers_OnlyWithTheApiAsDentalDefaultAndAnAddress() {
			Assert.IsTrue(OpenPmsApiPayerList.IsApiDentalClearinghouse(EclaimsCommBridge.OpenPmsApi,hasApiAddress:true));
			Assert.IsFalse(OpenPmsApiPayerList.IsApiDentalClearinghouse(EclaimsCommBridge.OpenPmsApi,hasApiAddress:false),"No API address on this computer.");
			Assert.IsFalse(OpenPmsApiPayerList.IsApiDentalClearinghouse(EclaimsCommBridge.ClaimConnect,true),"Another dental default.");
			Assert.IsFalse(OpenPmsApiPayerList.IsApiDentalClearinghouse(null,true),"No dental default.");
			Assert.AreEqual(PayerListWindow.ClearinghousePayers,OpenPmsApiPayerList.GetPayerListWindow(true));
			Assert.AreEqual(PayerListWindow.PayerIds,OpenPmsApiPayerList.GetPayerListWindow(false));
		}

		[TestMethod]
		public void PayerIdsButton_OtherClearinghousesInTheList_TheFallbackInThePicker() {
			Assert.IsTrue(OpenPmsApiPayerList.IsOtherClearinghouseUsed(EclaimsCommBridge.EDS,null),"A medical default other than the API.");
			Assert.IsTrue(OpenPmsApiPayerList.IsOtherClearinghouseUsed(null,EclaimsCommBridge.ClaimConnect),"An eligibility default other than the API.");
			Assert.IsFalse(OpenPmsApiPayerList.IsOtherClearinghouseUsed(EclaimsCommBridge.OpenPmsApi,EclaimsCommBridge.OpenPmsApi));
			Assert.IsFalse(OpenPmsApiPayerList.IsOtherClearinghouseUsed(null,null));
			Assert.IsTrue(OpenPmsApiPayerList.IsPayerIdsButtonShown(isSelectMode:false,isReadFailed:false,isOtherClearinghouseUsed:true));
			Assert.IsFalse(OpenPmsApiPayerList.IsPayerIdsButtonShown(false,true,false),"The list: only for another clearinghouse.");
			Assert.IsTrue(OpenPmsApiPayerList.IsPayerIdsButtonShown(true,true,false),"The picker: when the API's payers could not be read.");
			Assert.IsFalse(OpenPmsApiPayerList.IsPayerIdsButtonShown(true,false,true),"The picker with the API answering: one list.");
		}

		[TestMethod]
		public void Search_TrimmedBoundedAndSentAsQ() {
			Assert.IsNull(OpenPmsApiPayerList.GetSearch("  "));
			Assert.AreEqual("Example",OpenPmsApiPayerList.GetSearch(" Exa\tmple "));
			Assert.AreEqual(OpenPmsApiPayerList.MaxSearchLength,OpenPmsApiPayerList.GetSearch(new string('x',150))!.Length);
			using Rig rig=new Rig();
			List<ClearinghousePayer> listPayers=rig.Client.ListPayers("mutual",null);
			CollectionAssert.AreEqual(new List<string> { "Example Mutual" },listPayers.Select(x => x.Name).ToList());
			StringAssert.Contains(rig.GetPayerLists().Single().PathAndQuery,"Q=mutual");
			List<ClearinghousePayerRow>? listRows=OpenPmsApiClearinghouseEvents.ReadPayerRows(rig.Client,x => "",OpenPmsApiPayerList.GetSearch("Sample"));
			CollectionAssert.AreEqual(new List<string> { "Sample Benefits" },listRows!.Select(x => x.Name).ToList(),"The events' read keeps the search.");
			Assert.AreEqual(3,rig.Client.ListPayers().Count,"No search: every payer.");
		}

		[TestMethod]
		public void Medicaid_ReadAsThe837ReadsIt_FirstRowOfAPayerId() {
			List<ElectID> listElectIDs=new List<ElectID> {
				MakeElectId("EX001","Alpha Plan",isMedicaid:false),
				MakeElectId("EX001","Beta Plan",isMedicaid:true),//not the first row of EX001: the 837 does not read it
				MakeElectId("EX100","Example Mutual",isMedicaid:true),
			};
			Assert.IsFalse(OpenPmsApiPayerList.IsMedicaid(new List<string> { "EX001","EX002" },listElectIDs));
			Assert.IsTrue(OpenPmsApiPayerList.IsMedicaid(new List<string> { "EX002","EX100" },listElectIDs),"One of its IDs is Medicaid.");
			Assert.IsFalse(OpenPmsApiPayerList.IsMedicaid(new List<string>(),listElectIDs));
			List<ClearinghousePayerRow> listRows=OpenPmsApiClaimsToSend.GetPayerRows(new List<ClearinghousePayer> { MakePayer(1,"Example Dental Plan","EX001"),
				MakePayer(2,"Example Mutual","EX100") },x => "");
			OpenPmsApiPayerList.SetMedicaid(listRows,listElectIDs);
			CollectionAssert.AreEqual(new List<bool> { false,true },listRows.Select(x => x.IsMedicaid).ToList());
			CollectionAssert.AreEqual(new List<string> { "EX100" },listRows[1].ListPayerIds);
		}

		[TestMethod]
		public void MedicaidChanges_EveryRowOfTheIds_ARowAddedOnlyToMarkMedicaid() {
			List<ElectID> listElectIDs=new List<ElectID> {
				MakeElectId("EX001","Alpha Plan",false,EclaimsCommBridge.ClaimConnect),
				MakeElectId("EX001","Beta Plan",true),
			};
			MedicaidChanges medicaidChanges=OpenPmsApiPayerList.GetMedicaidChanges(new List<string> { "EX001","EX002" },"Example Dental Plan",true,listElectIDs);
			Assert.AreEqual(1,medicaidChanges.ListUpdates.Count,"Beta Plan is Medicaid already.");
			Assert.AreEqual("Alpha Plan",medicaidChanges.ListUpdates[0].ElectIDNew.CarrierName);
			Assert.IsTrue(medicaidChanges.ListUpdates[0].ElectIDNew.IsMedicaid);
			Assert.IsFalse(medicaidChanges.ListUpdates[0].ElectIDOld.IsMedicaid,"The row as it was, for the update.");
			Assert.AreEqual(EclaimsCommBridge.ClaimConnect,medicaidChanges.ListUpdates[0].ElectIDNew.CommBridge,"Only IsMedicaid changes.");
			ElectID electIDAdded=medicaidChanges.ListInserts.Single();
			Assert.AreEqual("EX002",electIDAdded.PayorID);
			Assert.AreEqual("Example Dental Plan",electIDAdded.CarrierName);
			Assert.AreEqual(EclaimsCommBridge.OpenPmsApi,electIDAdded.CommBridge,"The API's connection.");
			Assert.IsTrue(electIDAdded.IsMedicaid);
			MedicaidChanges medicaidChangesOff=OpenPmsApiPayerList.GetMedicaidChanges(new List<string> { "EX001","EX002" },"Example Dental Plan",false,listElectIDs);
			Assert.AreEqual(0,medicaidChangesOff.ListInserts.Count,"No row reads as not Medicaid: none added.");
			Assert.AreEqual("Beta Plan",medicaidChangesOff.ListUpdates.Single().ElectIDNew.CarrierName);
			Assert.IsTrue(OpenPmsApiPayerList.GetMedicaidChanges(new List<string> { "EX002" },"X",false,listElectIDs).IsEmpty());
			string nameLong=new string('n',300);
			Assert.AreEqual(OpenPmsApiPayerList.MaxElectIdNameLength,
				OpenPmsApiPayerList.GetMedicaidChanges(new List<string> { "EX009" },nameLong,true,listElectIDs).ListInserts.Single().CarrierName.Length);
		}

		[TestMethod]
		public void MedicaidSave_NeedsAPayerId_WrittenWhenTheBoxOrAMedicaidPayersIdsChange() {
			Assert.AreEqual(OpenPmsApiPayerList.MessageMedicaidNeedsPayerId,OpenPmsApiPayerList.ValidateMedicaid(new List<string>(),true));
			Assert.AreEqual("",OpenPmsApiPayerList.ValidateMedicaid(new List<string>(),false));
			Assert.AreEqual("",OpenPmsApiPayerList.ValidateMedicaid(new List<string> { "EX001" },true));
			List<string> listIds=new List<string> { "EX001" };
			Assert.IsFalse(OpenPmsApiPayerList.IsMedicaidSaveNeeded(listIds,false,listIds,false));
			Assert.IsFalse(OpenPmsApiPayerList.IsMedicaidSaveNeeded(listIds,true,listIds,true),"Unchanged: a mixed payer stays as it is.");
			Assert.IsTrue(OpenPmsApiPayerList.IsMedicaidSaveNeeded(listIds,false,listIds,true));
			Assert.IsTrue(OpenPmsApiPayerList.IsMedicaidSaveNeeded(listIds,true,listIds,false));
			Assert.IsTrue(OpenPmsApiPayerList.IsMedicaidSaveNeeded(listIds,true,new List<string> { "EX001","EX003" },true),"A new ID of a Medicaid payer.");
			Assert.IsFalse(OpenPmsApiPayerList.IsMedicaidSaveNeeded(listIds,false,new List<string> { "EX003" },false));
		}

		[TestMethod]
		public void Picker_ThePayersIds_NoneOneOrSeveral() {
			Assert.AreEqual(0,OpenPmsApiPayerList.GetPickIds(new ClearinghousePayerRow()).Count,"Carriers only: nothing to pick.");
			ClearinghousePayerRow clearinghousePayerRow=OpenPmsApiClaimsToSend.GetPayerRow(MakePayer(1,"Example Dental Plan","EX001","EX002"),x => "");
			CollectionAssert.AreEqual(new List<string> { "EX001","EX002" },OpenPmsApiPayerList.GetPickIds(clearinghousePayerRow));
			clearinghousePayerRow.ListPayerIds=new List<string> { "EX001"," ","EX001" };
			CollectionAssert.AreEqual(new List<string> { "EX001" },OpenPmsApiPayerList.GetPickIds(clearinghousePayerRow));
		}

		[TestMethod]
		public void PayerNames_FromTheApiByPayerId() {
			using Rig rig=new Rig();
			CollectionAssert.AreEqual(new List<string> { "Example Mutual","Sample Benefits" },OpenPmsApiPayerList.ReadPayerNames(rig.Client,"ex100",ElectIdNames),
				"Two payers share the ID; any case.");
			StringAssert.Contains(rig.GetPayerLists().Last().PathAndQuery,"PayerId=EX100");
			Assert.AreEqual(0,OpenPmsApiPayerList.ReadPayerNames(rig.Client,"EX777",ElectIdNames).Count,
				"A new ID: the API makes its payer when its first claim is sent; electid is not read.");
			Assert.AreEqual(0,OpenPmsApiPayerList.ReadPayerNames(rig.Client," ",ElectIdNames).Count);
			int countCalls=rig.GetPayerLists().Count;
			CollectionAssert.AreEqual(ElectIdNames("EX-1"),OpenPmsApiPayerList.ReadPayerNames(rig.Client,"EX-1",ElectIdNames),
				"Not an ID the API takes: electid's names, no call.");
			Assert.AreEqual(countCalls,rig.GetPayerLists().Count);
			CollectionAssert.AreEqual(new List<string> { "Example Dental Plan" },
				OpenPmsApiPayerList.GetPayerNames(new List<ClearinghousePayer> { MakePayer(1,"Example Dental Plan","EX001") },"ex001"));
		}

		[TestMethod]
		public void PayerNames_FromElectId_WhenTheApiDoesNotAnswer() {
			using Rig rig=new Rig();
			rig.Fake.IsPayersDropped=true;
			CollectionAssert.AreEqual(ElectIdNames("EX100"),OpenPmsApiPayerList.ReadPayerNames(rig.Client,"EX100",ElectIdNames));
			rig.Fake.IsPayersDropped=false;
			rig.Fake.IsPayersForbidden=true;
			CollectionAssert.AreEqual(ElectIdNames("EX100"),OpenPmsApiPayerList.ReadPayerNames(rig.Client,"EX100",ElectIdNames),
				"Not permitted (403): electid's names.");
		}
	}
}
