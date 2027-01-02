// SP-STMT, last part (owner, 2026-12-12: "Merge through the API (Recommended)"): Merge Patients through the OpenPMS API (mergePatients, feature
// PatientMerge on /patients; specification OpenPMS-Dental-API 1d7ec5c). The window's per-field question (which fields both patients have with
// different values, worded as the program's merge asked it), the request the adapter sends, the API's refusals, and the area needing its feature.
// The merge itself (steps 1 to 18 of the specification, the scenarios of the program's former PatientsTests.MergeTwoPatientPointOfNoReturn tests)
// is the service's to test. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness.Api;
using B=OpenPmsDentalBusiness;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class PatientMergeApiTests {
		private const string ADDRESS="https://api.example.com:8443";
		private FakeApiServer _server=null!;
		private ApiTransport _transport=null!;
		private ApiSession _session=null!;
		private FakeStatementsApi Fake => _server.Statements!;

		[TestInitialize]
		public void TestInitialize() {
			_server=ApiTestKit.StartServer();
			_server.Statements=new FakeStatementsApi();
			_transport=ApiTestKit.CreateTransport(_server.Address,new List<string>());
			_session=ApiSession.Open(_transport,TimeProvider.System,7,ApiAuthMethod.Password,"WORKSTATION-1",null);
			ApiPatientMerge.FuncGetSessionOverride=() => _session;
		}

		[TestCleanup]
		public void TestCleanup() {
			ApiPatientMerge.FuncGetSessionOverride=null;
			_transport.Dispose();
			_server.Dispose();
		}

		private static B.PatField PatField(string name,string value) {
			return new B.PatField { FieldName=name,FieldValue=value };
		}

		[TestMethod]
		public void PatFieldConflicts_OnlyFieldsBothHaveWithDifferentValues_InTheMergedPatientsOrder() {
			List<B.PatField> listInto=new List<B.PatField> { PatField("Referred by","Website"),PatField("Language note","None"),PatField("Locker","12") };
			List<B.PatField> listFrom=new List<B.PatField> { PatField("Locker","14"),PatField("Referred by","Website"),PatField("Only merged","x"),
				PatField("Language note","Spanish") };
			List<PatFieldConflict> listConflicts=ApiPatientMerge.GetPatFieldConflicts(listInto,listFrom);
			CollectionAssert.AreEqual(new[] { "Locker","Language note" },listConflicts.Select(x => x.FieldName).ToList(),
				"A field with the same value, or that only the merged patient has, asks nothing (the API moves it).");
			Assert.AreEqual("12",listConflicts[0].ValueInto);
			Assert.AreEqual("14",listConflicts[0].ValueFrom);
		}

		[TestMethod]
		public void PatFieldQuestion_WordForWordAsTheProgramsMergeAsked() {
			string question=ApiPatientMerge.GetPatFieldQuestion(new PatFieldConflict { FieldName="Locker",ValueInto="12",ValueFrom="14" });
			Assert.AreEqual("The two patients being merged have different values set for the patient field:\r\n\"Locker\"\r\n\r\n"
				+"The merge into patient has the value: \"12\"\r\nThe merge from patient has the value: \"14\"\r\n\r\n"
				+"Would you like to overwrite the merge into value with the merge from value?\r\n(Cancel will abort the merge)",question);
		}

		[TestMethod]
		public void Merge_SendsBothPatientsAndTheFieldsKeptFromTheMergedPatient_WithAnIdempotencyKey() {
			Guid guidAttempt=Guid.NewGuid();
			PatientMerged patient=ApiPatientMerge.Merge(6002,6001,new List<string> { "Locker","Locker","Language note" },guidAttempt);
			Assert.AreEqual(6001L,patient.PatNum,"The API answers with the kept patient.");
			Assert.AreEqual(2,patient.FilesNotMoved,"And with the files that stayed behind, which the window tells staff.");
			MergePatientsRequest mergePatientsRequest=Fake.ListMerges.Single();
			Assert.AreEqual(6002L,mergePatientsRequest.PatNumFrom);
			Assert.AreEqual(6001L,mergePatientsRequest.PatNumInto);
			CollectionAssert.AreEqual(new[] { "Locker","Language note" },mergePatientsRequest.PatFieldsFromMerged!.ToList());
			Assert.AreEqual("POST /patients/Merge",Fake.ListRequests.Single());
			RecordedRequest recordedRequest=_server.GetRequests().Last(x => x.PathAndQuery.EndsWith("/patients/Merge",StringComparison.Ordinal));
			Assert.AreEqual(ApiPatientMerge.MakeKey(6002,6001,guidAttempt),recordedRequest.GetHeader("Idempotency-Key"));
			StringAssert.StartsWith(ApiPatientMerge.MakeKey(6002,6001,guidAttempt),"opms-merge6002-6001-");
		}

		[TestMethod]
		public void Merge_Refused_ApiExceptionWithTheCode_NothingDoneByTheProgram() {
			foreach((int status,string code) in new[] { (422,"insurance_and_discount_plan"),(422,"same_patient"),(409,"image_storage_unsupported"),
				(403,"forbidden") })
			{
				Fake.MergeRefusal=(status,code);
				ApiException ex=Assert.Throws<ApiException>(() => ApiPatientMerge.Merge(6002,6001,new List<string>(),Guid.NewGuid()),code);
				Assert.AreEqual(code,ex.Code);
				Assert.AreEqual(status,ex.Status);
			}
		}

		///<summary>PARITY-WEB: what is asked when both had insurance. Never a number; without the names it is said all the same. A server that doesn't tell the coverages, as 1.0.0, asks nothing.</summary>
		[TestMethod]
		public void OrderQuestion_NamesThePatientAndTheCarriers() {
			Assert.AreEqual(0,ApiPatientMerge.GetCarriersToOrder(7654321,null).Count);
			Assert.AreEqual(0,ApiPatientMerge.GetCarriersToOrder(7654321,new List<long>()).Count);
			StringAssert.Contains(ApiPatientMerge.GetOrderQuestion("Sample, Jane",new[] { "Example Dental","Sample Mutual" }),
				"Look at the order of the insurances of Sample, Jane: Example Dental, Sample Mutual came with the merged chart.");
			StringAssert.Contains(ApiPatientMerge.GetOrderQuestion("Sample, Jane",new string[0]),"Sample, Jane: insurance came with the merged chart.");
		}

		[TestMethod]
		public void Merge_TooManyFields_RefusedBeforeAsking() {
			List<string> listFields=Enumerable.Range(0,ApiPatientMerge.MaxPatFieldsFromMerged+1).Select(x => "Field "+x).ToList();
			Assert.ThrowsExactly<ArgumentException>(() => ApiPatientMerge.Merge(6002,6001,listFields,Guid.NewGuid()));
			Assert.AreEqual(0,Fake.ListMerges.Count);
		}

		[TestMethod]
		public void Routing_PatientMerge_NeedsTheOperationAndTheFeature_SameReleaseAsStatements() {
			ApiFailFast apiFailFast=new ApiFailFast(new ManualTimeProvider());
			SystemCapabilities systemCapabilities=new SystemCapabilities { ApiVersion="1.0" };
			systemCapabilities.Parts.Add(FakeStatementsApi.MakeMergePart());
			Assert.IsTrue(ApiRouting.IsRouted(ApiArea.PatientMerge,true,() => systemCapabilities,apiFailFast,ADDRESS));
			SystemCapabilities systemCapabilitiesNoFeature=new SystemCapabilities { ApiVersion="1.0" };
			SystemPart systemPart=FakeStatementsApi.MakeMergePart();
			systemPart.Resources[0].Features!.Clear();
			systemCapabilitiesNoFeature.Parts.Add(systemPart);
			ApiAreaUnavailableException ex=Assert.ThrowsExactly<ApiAreaUnavailableException>(
				() => ApiRouting.IsRouted(ApiArea.PatientMerge,true,() => systemCapabilitiesNoFeature,apiFailFast,ADDRESS));
			Assert.AreEqual(ApiAreaUnavailableException.CODE_NOT_SERVED,ex.Code);
			Assert.AreEqual("The OpenPMS API does not serve Merge Patients in a version this program can use, so Merge Patients cannot be used until it "
				+"does. Ask the administrator to update the OpenPMS API.",ex.Message);
			Assert.AreEqual(ApiRouting.GetStepLevel(ApiArea.Statements),ApiRouting.GetStepLevel(ApiArea.PatientMerge));
		}
	}
}
