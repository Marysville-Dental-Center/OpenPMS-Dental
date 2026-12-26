// MAINT-API-1 and MAINT-API-2 (docs/specs/maintenance-api.md, section 5): every area of this build routed with no setting, its schema step, the
// unavailable refusal (no address, not served, the API down) and fail-fast after an outage, without a server or database.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness.Api;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class ApiAreaTests {
		private const string ADDRESS="api.example.com:8443";

		///<summary>Capabilities that list every maintenance operation in an enabled part, besides the fake's own, and (SP-RECALL) the recalls area
		///with its feature RecallsArea and the settings operations it uses.</summary>
		private static SystemCapabilities CapabilitiesServingMaintenance() {
			SystemCapabilities systemCapabilities=FakeApiServer.MakeCapabilities();
			SystemPart systemPart=new SystemPart { Name="maintenance",Enabled=true };
			systemPart.Resources.Add(new SystemPartResourcesItem { Path="/maintitems",Since="1.1",
				Operations=ApiRouting.GetOperationIds(ApiArea.Maintenance).ToList() });
			systemCapabilities.Parts.Add(systemPart);
			return systemCapabilities;
		}

		///<summary>OS-EMAIL: capabilities that serve every area of this build: maintenance's operations, and the e-mail area's and the opt-outs'
		///with their features (EmailArea on /emailmessages, CommOptOutArea on /patients); SP-RECALL's and SP-STMT's parts too.</summary>
		public static SystemCapabilities CapabilitiesServingEveryArea() {
			SystemCapabilities systemCapabilities=CapabilitiesServingMaintenance();
			systemCapabilities.Parts.Add(FakeEmailApi.MakePart());
			systemCapabilities.Parts.Add(FakeRecallsApi.MakePart());//SP-RECALL: the recall operations with RecallsArea on /recalls
			SystemPart systemPartSettings=new SystemPart { Name="system",Enabled=true };
			systemPartSettings.Resources.Add(new SystemPartResourcesItem { Path="/settings",Since="1.0",
				Operations=new System.Collections.Generic.List<string> { "getSettingValues","updateSettingValues" } });
			systemCapabilities.Parts.Add(systemPartSettings);
			systemCapabilities.Parts.Add(FakeStatementsApi.MakePart());
			systemCapabilities.Parts.Add(FakeStatementsApi.MakeMergePart());
			return systemCapabilities;
		}

		[TestMethod]
		public void IsRouted_EveryAreaOfThisBuild_WithoutAnySetting() {
			//Owner, 2026-12-05: an area routes with the release that brings it, on every computer; no switch, no setting.
			ApiFailFast apiFailFast=new ApiFailFast(new ManualTimeProvider());
			foreach(ApiArea apiArea in ApiRouting.AreasInThisBuild) {
				Assert.IsTrue(ApiRouting.IsRouted(apiArea,true,CapabilitiesServingEveryArea,apiFailFast,ADDRESS),apiArea.ToString());
			}
			CollectionAssert.AreEqual(new[] { ApiArea.Maintenance,ApiArea.Email,ApiArea.CommOptOut,ApiArea.Recalls,ApiArea.Statements,ApiArea.PatientMerge },
				ApiRouting.GetAreasServed(CapabilitiesServingEveryArea()).ToList());
		}

		[TestMethod]
		public void IsRouted_EmailAndOptOuts_NeedTheirFeature_ElseUnavailableNeverDirect() {
			//OS-EMAIL and OS-OPTOUT: the operations alone are not enough. An implementation without the feature leaves the tables to clients, but
			//this program never writes them itself (the release rule): the writes are refused with the reason.
			ApiFailFast apiFailFast=new ApiFailFast(new ManualTimeProvider());
			SystemCapabilities systemCapabilitiesNoFeature=CapabilitiesServingMaintenance();
			systemCapabilitiesNoFeature.Parts.Add(FakeEmailApi.MakePart(isEmailArea:false,isCommOptOutArea:false));
			foreach(ApiArea apiArea in new[] { ApiArea.Email,ApiArea.CommOptOut }) {
				ApiAreaUnavailableException ex=Assert.ThrowsExactly<ApiAreaUnavailableException>(
					() => ApiRouting.IsRouted(apiArea,true,() => systemCapabilitiesNoFeature,apiFailFast,ADDRESS),apiArea.ToString());
				Assert.AreEqual(ApiAreaUnavailableException.CODE_NOT_SERVED,ex.Code,apiArea.ToString());
			}
			Assert.IsTrue(ApiRouting.IsRouted(ApiArea.Maintenance,true,() => systemCapabilitiesNoFeature,apiFailFast,ADDRESS));
			SystemCapabilities systemCapabilitiesEmailOnly=CapabilitiesServingMaintenance();
			systemCapabilitiesEmailOnly.Parts.Add(FakeEmailApi.MakePart(isEmailArea:true,isCommOptOutArea:false));
			Assert.IsTrue(ApiRouting.IsRouted(ApiArea.Email,true,() => systemCapabilitiesEmailOnly,apiFailFast,ADDRESS));
			Assert.ThrowsExactly<ApiAreaUnavailableException>(() => ApiRouting.IsRouted(ApiArea.CommOptOut,true,() => systemCapabilitiesEmailOnly,
				apiFailFast,ADDRESS));
			Assert.AreEqual("e-mail",ApiRouting.GetAreaText(ApiArea.Email));
			Assert.AreEqual("communication opt-outs",ApiRouting.GetAreaText(ApiArea.CommOptOut));
		}

		[TestMethod]
		public void IsRouted_Statements_NeedsEveryFeature_StatementsAreaStatementsAndAging() {
			//SP-STMT: the operations alone are not enough; the API lists StatementsArea on /statements, Statements and Aging on /workflow/jobs only
			//once it does every write of the area.
			ApiFailFast apiFailFast=new ApiFailFast(new ManualTimeProvider());
			Assert.IsTrue(ApiRouting.IsRouted(ApiArea.Statements,true,CapabilitiesServingEveryArea,apiFailFast,ADDRESS));
			foreach(string feature in new[] { ApiStatements.FeatureStatementsArea,ApiStatements.FeatureStatements,ApiStatements.FeatureAging }) {
				SystemCapabilities systemCapabilities=CapabilitiesServingMaintenance();
				systemCapabilities.Parts.Add(FakeStatementsApi.MakePart(new[] { feature }));
				ApiAreaUnavailableException ex=Assert.ThrowsExactly<ApiAreaUnavailableException>(
					() => ApiRouting.IsRouted(ApiArea.Statements,true,() => systemCapabilities,apiFailFast,ADDRESS),feature);
				Assert.AreEqual(ApiAreaUnavailableException.CODE_NOT_SERVED,ex.Code);
				Assert.AreEqual("The OpenPMS API does not serve the statements area (statements and aging) in a version this program can use, so the statements "
					+"area (statements and aging) cannot be used until it does. Ask the administrator to update the OpenPMS API.",ex.Message);
			}
			SystemCapabilities systemCapabilitiesNoOp=CapabilitiesServingMaintenance();
			systemCapabilitiesNoOp.Parts.Add(FakeStatementsApi.MakePart(null,"getStatementPdf"));
			Assert.ThrowsExactly<ApiAreaUnavailableException>(() => ApiRouting.IsRouted(ApiArea.Statements,true,() => systemCapabilitiesNoOp,apiFailFast,ADDRESS),
				"An operation missing: not served.");
			CollectionAssert.AreEqual(new[] { ApiArea.Maintenance,ApiArea.Email,ApiArea.CommOptOut,ApiArea.Recalls,ApiArea.Statements,ApiArea.PatientMerge },
				ApiRouting.GetAreasServed(CapabilitiesServingEveryArea()).ToList());
			CollectionAssert.AreEqual(new[] { ApiArea.Maintenance },ApiRouting.GetAreasServed(systemCapabilitiesNoOp).ToList());
		}

		[TestMethod]
		public void IsRouted_NoAddress_UnavailableWithoutAsking() {
			bool isAsked=false;
			ApiAreaUnavailableException ex=Assert.ThrowsExactly<ApiAreaUnavailableException>(() => ApiRouting.IsRouted(ApiArea.Maintenance,false,
				() => { isAsked=true; return null; },new ApiFailFast(new ManualTimeProvider()),""));
			Assert.AreEqual(ApiAreaUnavailableException.CODE_NO_ADDRESS,ex.Code);
			Assert.AreEqual("Maintenance works through the OpenPMS API, and no OpenPMS API address is set on this computer. Ask the administrator to set it "
				+"in the connection settings tool (OpenPMS API).",ex.Message);
			Assert.IsFalse(isAsked,"Nothing to ask without an address; never written straight to the database instead.");
		}

		[TestMethod]
		public void StepLevel_EveryArea_IsAStepOfThisBuild() {
			//The release that routes an area carries a schema step, so a computer on an earlier release stops at the version guard.
			string folder=System.IO.Path.Combine(FindRepoRoot(),"db","migrations");
			foreach(ApiArea apiArea in ApiRouting.AreasInThisBuild) {
				string level=ApiRouting.GetStepLevel(apiArea);
				Assert.AreEqual(1,System.IO.Directory.GetFiles(folder,level+"_*.sql").Length,apiArea+": step "+level+" not found in db/migrations.");
			}
		}

		///<summary>A sheet or an eForm that is imported changes the patient and the medical history: with the chart's area on too it is one save with one line in the Audit Trail, as the
		///program writes; with patients alone it is two.</summary>
		[TestMethod]
		public void Patients_IsNotSwitchedOnWithoutTheChart() {
			Assert.IsTrue(!ApiRouting.AreasInThisBuild.Contains(ApiArea.Patients) || ApiRouting.AreasInThisBuild.Contains(ApiArea.Clinical),
				"Switch the chart's area on with patients, or before it (docs/port-notes/MA-ROUTE-PAT.md).");
		}

		///<summary>These areas' own saves write procedures to the database in their old way. With procedures saved through the API and one of these not, such a save stops in the middle
		///(ProceduresArea.CheckDirect), or its plain SQL writes procedurelog beside the API.</summary>
		[DataTestMethod]
		[DataRow(ApiArea.Appointments,"Edit Appointment, moving, breaking and recall appointments add, change and delete procedures")]
		[DataRow(ApiArea.InsuranceSetup,"dropping or changing a discount plan and the write-off update of all patients change procedures")]
		[DataRow(ApiArea.TreatmentPlans,"reading or saving a treatment plan changes the priorities, statuses and discount amounts of procedures")]
		[DataRow(ApiArea.SetupLists,"merging billing types writes procedurelog")]
		[DataRow(ApiArea.Patients,"merging referral sources writes procedurelog")]
		[DataRow(ApiArea.Statements,"deleting statements writes procedurelog")]
		public void Procedures_IsNotSwitchedOnWithoutTheAreasThatWriteProcedures(ApiArea apiArea,string reason) {
			Assert.IsTrue(!ApiRouting.AreasInThisBuild.Contains(ApiArea.Procedures) || ApiRouting.AreasInThisBuild.Contains(apiArea),
				"Procedures is in ApiRouting.AreasInThisBuild without "+apiArea+": "+reason+", which would stop or write beside the API. Switch both on in the same release "
				+"(docs/specs/api-migration.md, section 5).");
		}

		///<summary>A source file of the repository, for what a window does that no test can drive.</summary>
		internal static string ReadSource(params string[] arrayParts) {
			return System.IO.File.ReadAllText(System.IO.Path.Combine(FindRepoRoot(),System.IO.Path.Combine(arrayParts)));
		}

		internal static string FindRepoRoot() {
			System.IO.DirectoryInfo? directoryInfo=new System.IO.DirectoryInfo(AppContext.BaseDirectory);
			while(directoryInfo!=null && !System.IO.Directory.Exists(System.IO.Path.Combine(directoryInfo.FullName,"db","migrations"))) {
				directoryInfo=directoryInfo.Parent;
			}
			return directoryInfo?.FullName??throw new InvalidOperationException("The repository root was not found.");
		}

		[TestMethod]
		public void IsRouted_Served_True_ElseUnavailable_NeverFalse() {
			ApiFailFast apiFailFast=new ApiFailFast(new ManualTimeProvider());
			Assert.IsTrue(ApiRouting.IsRouted(ApiArea.Maintenance,true,CapabilitiesServingMaintenance,apiFailFast,ADDRESS));
			ApiAreaUnavailableException ex=Assert.ThrowsExactly<ApiAreaUnavailableException>(
				() => ApiRouting.IsRouted(ApiArea.Maintenance,true,FakeApiServer.MakeCapabilities,apiFailFast,ADDRESS));
			Assert.AreEqual(ApiAreaUnavailableException.CODE_NOT_SERVED,ex.Code);
			Assert.AreEqual("The OpenPMS API does not serve maintenance in a version this program can use, so maintenance cannot be used until it does. "
				+"Ask the administrator to update the OpenPMS API.",ex.Message);
			Assert.ThrowsExactly<ApiAreaUnavailableException>(() => ApiRouting.IsRouted(ApiArea.Maintenance,true,() => null,apiFailFast,ADDRESS),
				"Capabilities that could not be read: not served.");
			SystemCapabilities systemCapabilitiesV2=CapabilitiesServingMaintenance();
			systemCapabilitiesV2.ApiVersion="2.0";
			Assert.ThrowsExactly<ApiAreaUnavailableException>(() => ApiRouting.IsRouted(ApiArea.Maintenance,true,() => systemCapabilitiesV2,
				apiFailFast,ADDRESS),"Another major version: not served.");
			SystemCapabilities systemCapabilitiesPartOff=CapabilitiesServingMaintenance();
			systemCapabilitiesPartOff.Parts.Single(x => x.Name=="maintenance").Enabled=false;
			Assert.ThrowsExactly<ApiAreaUnavailableException>(() => ApiRouting.IsRouted(ApiArea.Maintenance,true,() => systemCapabilitiesPartOff,
				apiFailFast,ADDRESS),"Its part turned off on the server: not served.");
		}

		[TestMethod]
		public void IsRouted_ApiDown_UnavailableThenFailsFastUntilAnAnswer() {
			ManualTimeProvider manualTimeProvider=new ManualTimeProvider();
			ApiFailFast apiFailFast=new ApiFailFast(manualTimeProvider);
			int countAsked=0;
			Func<SystemCapabilities?> funcDown=() => {
				countAsked++;
				throw new ApiException("createAuthSession",0,"","","No connection could be made.");
			};
			ApiAreaUnavailableException ex=Assert.ThrowsExactly<ApiAreaUnavailableException>(
				() => ApiRouting.IsRouted(ApiArea.Maintenance,true,funcDown,apiFailFast,ADDRESS));
			Assert.AreEqual(ApiAreaUnavailableException.CODE_NOT_ANSWERING,ex.Code);
			Assert.AreEqual("The OpenPMS API at api.example.com:8443 is not answering; maintenance cannot be used until it is back.",ex.Message);
			Assert.AreEqual(1,countAsked);
			manualTimeProvider.Advance(TimeSpan.FromSeconds(29));
			Assert.ThrowsExactly<ApiAreaUnavailableException>(() => ApiRouting.IsRouted(ApiArea.Maintenance,true,funcDown,apiFailFast,ADDRESS));
			Assert.AreEqual(1,countAsked,"The call fails at once, without waiting for the connect time-out.");
			//PERF-FIX (performance-fixes.md, 2.1): no time limit; only an answer ends it (the transport's, or the background recheck's).
			manualTimeProvider.Advance(TimeSpan.FromMinutes(10));
			Assert.ThrowsExactly<ApiAreaUnavailableException>(() => ApiRouting.IsRouted(ApiArea.Maintenance,true,CapabilitiesServingMaintenance,apiFailFast,
				ADDRESS),"Capabilities kept from the opening are no answer.");
			apiFailFast.NoteSuccess();
			Assert.IsTrue(ApiRouting.IsRouted(ApiArea.Maintenance,true,CapabilitiesServingMaintenance,apiFailFast,ADDRESS),"An answer came: tried again.");
			Assert.IsFalse(apiFailFast.IsFailing());
			//An answer that refuses (a status) is not an outage, and the computer's setup (no user signed in, no certificate) is none either: neither fails fast.
			Assert.ThrowsExactly<ApiException>(() => ApiRouting.IsRouted(ApiArea.Maintenance,true,
				() => throw new ApiException("createAuthSession",401,"unauthorized","","Refused."),apiFailFast,ADDRESS));
			Assert.ThrowsExactly<ApiConfigurationException>(() => ApiRouting.IsRouted(ApiArea.Maintenance,true,
				() => throw new ApiConfigurationException("No user is signed in."),apiFailFast,ADDRESS));
			Assert.IsFalse(apiFailFast.IsFailing());
		}
	}
}
