// CLAIMS-MOVE (docs/specs/claims-move-program.md, sections 2 and 3): the switch IsClaimsAreaServed (the API's ClaimsArea and every operation of
// the area, with Legacy Open Dental claims off; false, never a refusal, while the API does not serve it; unavailable only when the API served
// it in this sign-in and does not answer now), the setting's reading (a missing row is on, as the API reads it) and its change through
// setClaimsOwner, whose 409 claims_in_flight keeps the old value with the API's words. No database, no server: the decisions' inputs are given.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class ClaimsAreaSwitchTests {
		private const string Address="api.example.com:8443";

		private static SystemCapabilities Capabilities(bool isFeatureListed,params string[] arrayExcept) {
			SystemCapabilities systemCapabilities=FakeApiServer.MakeCapabilities();
			SystemPart systemPart=new SystemPart { Name="insurance",Enabled=true };
			systemPart.Resources.Add(new SystemPartResourcesItem { Path=ApiClaims.ResourcePath,Since="1.0",
				Operations=ApiClaims.OperationIds.Except(arrayExcept).ToList(),
				Features=isFeatureListed ? new List<string> { ApiClaims.FeatureClaimsArea } : null });
			systemCapabilities.Parts.Add(systemPart);
			return systemCapabilities;
		}

		[TestMethod]
		public void Area_IsOfTheEnum_NotOfAreasInThisBuild_WithItsStepFeatureAndOperations() {
			CollectionAssert.DoesNotContain(ApiRouting.AreasInThisBuild.ToList(),ApiArea.Claims);
			Assert.IsFalse(ApiRouting.IsRouted(ApiArea.Claims,true,() => Capabilities(true),new ApiFailFast(new ManualTimeProvider()),Address),
				"IsRouted never routes it: IsClaimsAreaServed decides.");
			Assert.AreEqual("2026121651",ApiRouting.GetStepLevel(ApiArea.Claims));
			Assert.AreEqual((ApiClaims.ResourcePath,ApiClaims.FeatureClaimsArea),ApiRouting.GetFeature(ApiArea.Claims));
			Assert.AreEqual(64,ApiRouting.GetOperationIds(ApiArea.Claims).Count,"Every claims operation the routed writers call (CLAIMS-MOVE-4 on).");
			foreach(string operationId in new[] { "createClaimProcEstimate","createInsuranceAdjustment","requestEligibility","deleteEligibilityRequest",
				"updateSecondaryClaimFees" })
			{
				CollectionAssert.Contains(ApiClaims.OperationIds,operationId,"CLAIMS-MOVE-11 calls it (G27 to G29, G31).");
			}
			foreach(string operationId in new[] { "reassignClaimReferences","deleteProcedureClaimProcs","saveInsuranceHistoryClaimProcs","updateMultiVisitClaims",
				"transferClaimsPayAsTotal","transferInsuranceOverpayments","detachClaimProcsFromPayPlan","runClaimsMaintenanceCheck" })
			{
				CollectionAssert.Contains(ApiClaims.OperationIds,operationId,"CLAIMS-MOVE-9 calls it.");
			}
			CollectionAssert.Contains(ApiClaims.OperationIds,"updateClaimProc","A preauthorization's rows set back to Preauth (CLAIMS-MOVE-10, E7).");
			CollectionAssert.Contains(ApiClaims.OperationIds,"setPendingSupplementalClaimProc","Overpaid/Underpaid (CLAIMS-MOVE-10, E2).");
			CollectionAssert.Contains(ApiClaims.OperationIds,"previewClaimEstimates","The estimate computations that save nothing (CLAIMS-MOVE-8).");
			CollectionAssert.Contains(ApiClaims.OperationIds,"createClaimAttach","A medical EOB file picked by the program (G26).");
			CollectionAssert.Contains(ApiClaims.OperationIds,"finalizeClaimPaymentDates","CLAIMS-MOVE-6's Batch calls it (G17).");
			CollectionAssert.Contains(ApiClaims.OperationIds,"previewEraClaim","The ERA claim payment window opens on it (G18).");
			CollectionAssert.Contains(ApiClaims.OperationIds,"splitEraClaim","The ERA claim payment window's Split Procs (G18).");
			CollectionAssert.Contains(ApiClaims.OperationIds,"createClaimPaymentBatch","Finalize Payment and Create Check (G22).");
			CollectionAssert.Contains(ApiClaims.OperationIds,"applyNextInsuranceClaims","Process Unsent Claims of the Next Insurance (G25).");
			foreach(string operationId in new[] { "getClaimProc","deleteClaimProc","getClaimPayment","createClaimPayment","updateClaimPayment",
				"deleteClaimPayment","setClaimPaymentRowOrder","getClaimTracking","updateClaimTracking" })
			{
				CollectionAssert.Contains(ApiClaims.OperationIds,operationId,"CLAIMS-MOVE-7 calls it.");
			}
			CollectionAssert.AllItemsAreUnique(ApiClaims.OperationIds);
			foreach(string operationId in ApiClaims.OperationIds) {
				Assert.IsTrue(ApiOperations.All.Any(x => x.OperationId==operationId),"Generated: "+operationId);
			}
		}

		[TestMethod]
		public void Served_OnlyWithTheFeatureAndEveryOperation() {
			ApiFailFast apiFailFast=new ApiFailFast(new ManualTimeProvider());
			Assert.IsTrue(ApiClaims.IsClaimsAreaServed(true,() => Capabilities(true),() => null,apiFailFast,Address));
			Assert.IsFalse(ApiClaims.IsClaimsAreaServed(true,() => Capabilities(false),() => null,apiFailFast,Address),"No ClaimsArea: the program's code.");
			Assert.IsFalse(ApiClaims.IsClaimsAreaServed(true,() => Capabilities(true,"saveClaimEdit"),() => null,apiFailFast,Address));
			Assert.IsFalse(ApiClaims.IsClaimsAreaServed(true,() => null,() => null,apiFailFast,Address));
			SystemCapabilities systemCapabilitiesV2=Capabilities(true);
			systemCapabilitiesV2.ApiVersion="2.0";
			Assert.IsFalse(ApiClaims.IsClaimsAreaServed(true,() => systemCapabilitiesV2,() => null,apiFailFast,Address));
		}

		[TestMethod]
		public void NoAddress_OrNotSignedIn_IsTheProgramsCode_NeverARefusal() {
			ApiFailFast apiFailFast=new ApiFailFast(new ManualTimeProvider());
			Assert.IsFalse(ApiClaims.IsClaimsAreaServed(false,() => throw new InvalidOperationException("not asked"),() => null,apiFailFast,Address));
			Assert.IsFalse(ApiClaims.IsClaimsAreaServed(true,() => throw new ApiConfigurationException("No user is signed in."),() => null,apiFailFast,
				Address));
		}

		[TestMethod]
		public void NotAnswering_RefusedOnlyWhenTheSessionHadTheArea() {
			ApiFailFast apiFailFast=new ApiFailFast(new ManualTimeProvider(),x => System.Threading.Tasks.Task.Delay(-1),x => { });
			Func<SystemCapabilities?> funcNoAnswer=() => throw new ApiException("getCapabilities",0,"no_answer","","The OpenPMS API did not answer.");
			Assert.IsFalse(ApiClaims.IsClaimsAreaServed(true,funcNoAnswer,() => null,apiFailFast,Address),"Never served here: the program's code.");
			Assert.IsTrue(apiFailFast.IsFailing());
			Assert.IsFalse(ApiClaims.IsClaimsAreaServed(true,funcNoAnswer,() => Capabilities(false),apiFailFast,Address));
			ApiAreaUnavailableException ex=Assert.ThrowsExactly<ApiAreaUnavailableException>(
				() => ApiClaims.IsClaimsAreaServed(true,() => throw new InvalidOperationException("not asked while failing"),() => Capabilities(true),
					apiFailFast,Address));
			Assert.AreEqual(ApiAreaUnavailableException.CODE_NOT_ANSWERING,ex.Code);
			Assert.AreEqual(ApiArea.Claims,ex.ApiArea);
			StringAssert.Contains(ex.Message,"the claims area cannot be used until it is back");
		}

		[TestMethod]
		public void Legacy_OnUnlessTheTrimmedValueIsZero_AsTheApiReadsIt() {
			Assert.IsTrue(ClaimsLegacySetting.IsLegacyOnFromValue(null),"Missing never means off.");
			Assert.IsTrue(ClaimsLegacySetting.IsLegacyOnFromValue(" "));
			Assert.IsTrue(ClaimsLegacySetting.IsLegacyOnFromValue("1"));
			Assert.IsTrue(ClaimsLegacySetting.IsLegacyOnFromValue("true"),"A value neither component wrote never hands the area to the API.");
			Assert.IsTrue(ClaimsLegacySetting.IsLegacyOnFromValue("x"));
			Assert.IsTrue(ClaimsLegacySetting.IsLegacyOnFromValue("00"));
			Assert.IsFalse(ClaimsLegacySetting.IsLegacyOnFromValue("0"));
			Assert.IsFalse(ClaimsLegacySetting.IsLegacyOnFromValue(" 0 "));
		}

		[TestMethod]
		public void CreationTime_ParsedAndFormattedInvariantly_DefaultNineteen() {
			Assert.AreEqual(new TimeSpan(19,0,0),ClaimsLegacySetting.CreationTimeDefault);
			Assert.AreEqual(new TimeSpan(18,30,0),ClaimsLegacySetting.ParseCreationTime("18:30:00"));
			Assert.AreEqual(new TimeSpan(7,5,0),ClaimsLegacySetting.ParseCreationTime("7:05"));
			Assert.IsNull(ClaimsLegacySetting.ParseCreationTime(null));
			Assert.IsNull(ClaimsLegacySetting.ParseCreationTime("7 pm"));
			Assert.IsNull(ClaimsLegacySetting.ParseCreationTime("24:00:00"));
			Assert.AreEqual("19:00:00",ClaimsLegacySetting.FormatCreationTime(new TimeSpan(19,0,0)));
			Assert.AreEqual("06:45:10",ClaimsLegacySetting.FormatCreationTime(new TimeSpan(0,6,45,10,500)));
		}

		[TestMethod]
		public void SaveLegacy_ThroughTheApi_WithTheReadETag() {
			List<(bool isOn,string eTag)> listSets=new List<(bool,string)>();
			ClaimsLegacySaveResult result=ClaimsLegacySetting.SaveLegacy(true,true,
				() => Owner(false,new ClaimsOwnerInFlight(),"\"v3\""),
				(isOn,eTag) => { listSets.Add((isOn,eTag)); return new ClaimsOwner { LegacyProgram=isOn,PreferenceExists=true }; },
				isOn => Assert.Fail("The program never writes it while the API serves its owner."));
			Assert.AreEqual(ClaimsLegacySaveResult.SavedByApi,result);
			CollectionAssert.AreEqual(new[] { (true,"\"v3\"") },listSets);
		}

		[TestMethod]
		public void SaveLegacy_AlreadyThatValueAtTheApi_SendsNothing() {
			ClaimsLegacySaveResult result=ClaimsLegacySetting.SaveLegacy(false,true,() => Owner(false,new ClaimsOwnerInFlight(),"\"v1\""),
				(isOn,eTag) => throw new InvalidOperationException("not sent"),isOn => Assert.Fail("not written"));
			Assert.AreEqual(ClaimsLegacySaveResult.Unchanged,result);
		}

		[TestMethod]
		public void SaveLegacy_InFlight_RefusedInTheApisWords_WithWhatIsUnderWay() {
			ClaimsInFlightException ex=Assert.ThrowsExactly<ClaimsInFlightException>(() => ClaimsLegacySetting.SaveLegacy(true,true,
				() => Owner(false,new ClaimsOwnerInFlight { ClaimsQueued=3,DeliveriesOpen=1,ImportsRunning=true },"\"v2\""),
				(isOn,eTag) => throw new ApiException("setClaimsOwner",409,"claims_in_flight","req-1","Claims work is under way."),
				isOn => Assert.Fail("not written")));
			Assert.AreEqual(409,ex.Status);
			Assert.AreEqual("Claims work is under way. Under way in the OpenPMS API: 3 claims queued or held for sending, 1 delivery not finished, "
				+"an ERA posting or report import running.",ex.Message);
		}

		[TestMethod]
		public void SaveLegacy_ApiWithoutTheOwnerOperations_TheProgramWritesIt() {
			List<bool> listWritten=new List<bool>();
			ClaimsLegacySaveResult result=ClaimsLegacySetting.SaveLegacy(false,false,() => throw new InvalidOperationException("not asked"),
				(isOn,eTag) => throw new InvalidOperationException("not sent"),isOn => listWritten.Add(isOn));
			Assert.AreEqual(ClaimsLegacySaveResult.SavedByProgram,result);
			CollectionAssert.AreEqual(new[] { false },listWritten);
		}

		[TestMethod]
		public void OwnerServed_NeedsBothOperations() {
			Assert.IsTrue(ApiClaims.IsOwnerServed(Capabilities(false)));
			Assert.IsFalse(ApiClaims.IsOwnerServed(Capabilities(false,"setClaimsOwner")));
			Assert.AreEqual("",ApiClaims.GetInFlightText(new ClaimsOwnerInFlight()));
		}

		private static ApiResponse<ClaimsOwner> Owner(bool isLegacy,ClaimsOwnerInFlight claimsOwnerInFlight,string eTag) {
			return new ApiResponse<ClaimsOwner>(200,new ClaimsOwner { LegacyProgram=isLegacy,PreferenceExists=true,InFlight=claimsOwnerInFlight },eTag,false,"",
				null,DateTimeOffset.UtcNow);
		}
	}
}
