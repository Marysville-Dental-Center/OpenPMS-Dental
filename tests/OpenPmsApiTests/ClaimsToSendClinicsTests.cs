// Claims to Send with clinics (docs/specs/held-claims.md, section 2), without a window: which rows each user is shown, from one read of the claims.
// Fictional numbers and names only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Clearinghouse;
using OpenPmsDentalBusiness.Eclaims;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class ClaimsToSendClinicsTests {
		private readonly List<long> _listClaimNumsRead=new List<long>();
		private readonly List<long> _listPatNumsNamed=new List<long>();
		private int _countReads;

		///<summary>Number 1 is of clinic 11, 2 of clinic 12, 3 of no clinic; the claim of 4 is no longer there.</summary>
		private Dictionary<long,ClaimToSendInfo> ReadClaims(List<long> listClaimNums) {
			_countReads++;
			_listClaimNumsRead.AddRange(listClaimNums);
			Dictionary<long,long> dictClinicNums=new Dictionary<long,long> { [1001]=11,[1002]=12,[1003]=0 };
			return listClaimNums.Where(x => dictClinicNums.ContainsKey(x)).ToDictionary(x => x,x => new ClaimToSendInfo { ClinicNum=dictClinicNums[x],CarrierName="Example Plan "+x });
		}

		private Dictionary<long,string> ReadNames(List<long> listPatNums) {
			_listPatNumsNamed.AddRange(listPatNums);
			return listPatNums.ToDictionary(x => x,x => "Sample "+x);
		}

		private static List<ClearinghouseDelivery> MakeDeliveries(string state) {
			return new long[] { 1,2,3,4 }.Select(x => FakeClearinghouseApi.MakeDelivery(x,state)).ToList();
		}

		[TestMethod]
		public void IsShown_TheUsersOwnClinics_OrEverything() {
			ClaimsToSendClinics claimsToSendClinics=new ClaimsToSendClinics(new long[] { 11,13 });
			Assert.IsTrue(claimsToSendClinics.IsShown(11));
			Assert.IsFalse(claimsToSendClinics.IsShown(12));
			Assert.IsTrue(claimsToSendClinics.IsShown(0),"A claim without a clinic is shown to everybody.");
			Assert.IsFalse(claimsToSendClinics.IsShown(null),"A claim that is no longer there.");
			Assert.IsFalse(new ClaimsToSendClinics(new long[0]).IsShown(11),"No clinic at all.");
			Assert.IsFalse(claimsToSendClinics.IsAll);
			Assert.IsTrue(ClaimsToSendClinics.All.IsAll);
			foreach(long? clinicNum in new long?[] { 11,12,0,null }) {
				Assert.IsTrue(ClaimsToSendClinics.All.IsShown(clinicNum));
			}
		}

		[TestMethod]
		public void Deliveries_OneReadForAll_OnlyTheRowsShownAreNamed() {
			ClaimsToSendRows<HeldClaimRow> claimsToSendRows=OpenPmsApiClaimsToSend.GetRows(MakeDeliveries("Held"),new ClaimsToSendClinics(new long[] { 11 }),ReadNames,ReadClaims);
			CollectionAssert.AreEqual(new long[] { 1,3 },claimsToSendRows.ListRows.Select(x => x.DeliveryNum).ToArray(),"The user's clinic, and no clinic.");
			HeldClaimRow heldClaimRow=claimsToSendRows.ListRows[0];
			Assert.AreEqual(1,heldClaimRow.DeliveryNum);
			Assert.AreEqual("Sample 2001",heldClaimRow.PatientName);
			Assert.AreEqual("Example Plan 1001",heldClaimRow.CarrierName);
			CollectionAssert.AreEquivalent(new long[] { 2,4 },claimsToSendRows.HashSetNumsNotShown.ToArray());
			Assert.AreEqual(1,_countReads);
			CollectionAssert.AreEqual(new long[] { 1001,1002,1003,1004 },_listClaimNumsRead);
			CollectionAssert.AreEqual(new long[] { 2001,2003 },_listPatNumsNamed);
		}

		[TestMethod]
		public void Deliveries_EverythingForEverybodyElse_AsBefore() {
			ClaimsToSendRows<HeldClaimRow> claimsToSendRows=OpenPmsApiClaimsToSend.GetRows(MakeDeliveries("Held"),ClaimsToSendClinics.All,ReadNames,ReadClaims);
			CollectionAssert.AreEqual(new long[] { 1,2,3,4 },claimsToSendRows.ListRows.Select(x => x.DeliveryNum).ToArray());
			CollectionAssert.AreEqual(new[] { "Example Plan 1001","Example Plan 1002","Example Plan 1003","" },claimsToSendRows.ListRows.Select(x => x.CarrierName).ToArray());
			Assert.AreEqual(0,claimsToSendRows.HashSetNumsNotShown.Count);
			Assert.AreEqual(1,_countReads);
			Assert.AreEqual(0,OpenPmsApiClaimsToSend.GetRows(new List<ClearinghouseDelivery>(),ClaimsToSendClinics.All,ReadNames,ReadClaims).ListRows.Count);
			Assert.AreEqual(1,_countReads,"Nothing waits: nothing is read.");
		}

		[TestMethod]
		public void Mailings_ByTheClaimsClinicNow() {
			List<ClearinghouseMailing> listMailings=new long[] { 1,2,3,4 }.Select(x => FakeClearinghouseApi.MakeMailing(x,clinicNum:12)).ToList();//made while all were of clinic 12
			ClaimsToSendRows<MailingRow> claimsToSendRows=OpenPmsApiClaimsToSend.GetMailingRows(listMailings,new ClaimsToSendClinics(new long[] { 11 }),ReadNames,ReadClaims);
			CollectionAssert.AreEqual(new long[] { 1,3 },claimsToSendRows.ListRows.Select(x => x.MailingNum).ToArray());
			Assert.AreEqual("Example Plan 1001",claimsToSendRows.ListRows[0].CarrierName);
			CollectionAssert.AreEquivalent(new long[] { 2,4 },claimsToSendRows.HashSetNumsNotShown.ToArray());
			CollectionAssert.AreEqual(new long[] { 2001,2003 },_listPatNumsNamed);
			Assert.AreEqual(1,_countReads);
			Assert.AreEqual(4,OpenPmsApiClaimsToSend.GetMailingRows(listMailings,ClaimsToSendClinics.All,ReadNames,ReadClaims).ListRows.Count);
		}

		[TestMethod]
		public void SeatHolds_ByTheApisClinic_ReadOnlyWhereItGivesNone() {
			List<ClaimSeatHoldListItem> listItems=new List<ClaimSeatHoldListItem> { new ClaimSeatHoldListItem { ClaimNum=81,ClinicNum=11 },new ClaimSeatHoldListItem { ClaimNum=82,ClinicNum=12 },
				new ClaimSeatHoldListItem { ClaimNum=83,ClinicNum=0 } };
			ClaimsToSendClinics claimsToSendClinics=new ClaimsToSendClinics(new long[] { 11 });
			CollectionAssert.AreEqual(new long[] { 81,83 },OpenPmsApiClaimsToSend.GetSeatHoldsShown(listItems,claimsToSendClinics,ReadClaims).Select(x => x.ClaimNum).ToArray());
			Assert.AreEqual(0,_countReads);
			listItems.AddRange(new long[] { 1001,1002,1004 }.Select(x => new ClaimSeatHoldListItem { ClaimNum=x }));
			CollectionAssert.AreEqual(new long[] { 81,83,1001 },OpenPmsApiClaimsToSend.GetSeatHoldsShown(listItems,claimsToSendClinics,ReadClaims).Select(x => x.ClaimNum).ToArray());
			CollectionAssert.AreEqual(new long[] { 1001,1002,1004 },_listClaimNumsRead);
			Assert.AreEqual(6,OpenPmsApiClaimsToSend.GetSeatHoldsShown(listItems,ClaimsToSendClinics.All,ReadClaims).Count);
			Assert.AreEqual(1,_countReads);
		}

		[TestMethod]
		public void ReadAgainOnAnEvent_TheSameRule() {
			using FakeApiServer fakeApiServer=ApiTestKit.StartServer();
			FakeClearinghouseApi fake=new FakeClearinghouseApi();
			fakeApiServer.Clearinghouse=fake;
			using ApiTransport apiTransport=ApiTestKit.CreateTransport(fakeApiServer.Address,new List<string>());
			ApiSession apiSession=ApiSession.Open(apiTransport,TimeProvider.System,7,ApiAuthMethod.Password,"EXAMPLE-WS1",null);
			ClearinghouseApiClient clearinghouseApiClient=new ClearinghouseApiClient(() => apiSession);
			fake.ListDeliveries.AddRange(MakeDeliveries(ClearinghouseApiClient.StateHeld));
			fake.ListDeliveries.AddRange(new long[] { 1,2 }.Select(x => {
				ClearinghouseDelivery clearinghouseDelivery=FakeClearinghouseApi.MakeDelivery(x+10,ClearinghouseApiClient.StateFailed,"The payer's site was down.");
				clearinghouseDelivery.ClaimNum=1000+x;
				return clearinghouseDelivery;
			}));
			fake.ListMailings.AddRange(new long[] { 1,2 }.Select(x => FakeClearinghouseApi.MakeMailing(x)));
			ClaimsToSendClinics claimsToSendClinics=new ClaimsToSendClinics(new long[] { 12 });
			CollectionAssert.AreEqual(new long[] { 2,3 },OpenPmsApiClearinghouseEvents.ReadHeldRows(clearinghouseApiClient,false,claimsToSendClinics,ReadNames,ReadClaims)!.Select(x => x.DeliveryNum).ToArray());
			Assert.AreEqual(12,OpenPmsApiClearinghouseEvents.ReadHeldRows(clearinghouseApiClient,true,claimsToSendClinics,ReadNames,ReadClaims)!.Single().DeliveryNum);
			Assert.AreEqual(2,OpenPmsApiClearinghouseEvents.ReadMailingRows(clearinghouseApiClient,null,claimsToSendClinics,ReadNames,ReadClaims)!.Single().MailingNum);
			Assert.IsFalse(fakeApiServer.GetRequests().Any(x => x.PathAndQuery.Contains("ClaimNum=1001")),"The newest delivery is asked for the claims shown only.");
		}
	}
}
