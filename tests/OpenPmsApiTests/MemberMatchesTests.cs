// PLAIN-READS (docs/port-notes/PLAIN-READS.md, "The members of an enrollment file"): the patients that the members of an 834 file are, from one question for the file. No database exists in this suite. Synthetic data
// only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.PatientsArea;
using B=OpenPmsDentalBusiness;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class MemberMatchesTests {
		private PlainRowsKit _kit=null!;
		private readonly Dictionary<string,long[]> _dictPatients=new Dictionary<string,long[]>();
		private readonly List<int> _listCountsAsked=new List<int>();

		[TestInitialize]
		public void TestInitialize() {
			_kit=new PlainRowsKit(ApiArea.Patients);
			_kit.Server.SetupLists=new FakeSetupListsApi();
			_kit.Server.SetupLists.Serve(ApiOperations.SearchPatients,call => {
				JsonArray jsonArray=call.Body["Members"]!.AsArray();
				_listCountsAsked.Add(jsonArray.Count);
				return new JsonObject { ["Items"]=new JsonArray(),["HasMore"]=false,["Matches"]=new JsonArray(jsonArray.Select(x => (JsonNode?)new JsonObject { ["PatNums"]=new JsonArray(
					(_dictPatients.GetValueOrDefault((string?)x!["LName"]+" "+(string?)x["FName"]+" "+(string?)x["Birthdate"])??Array.Empty<long>()).Select(y => (JsonNode?)y).ToArray()) }).ToArray()) };
			});
			MemberMatches.FuncIsServedOverride=() => true;
		}

		[TestCleanup]
		public void TestCleanup() {
			MemberMatches.FuncIsServedOverride=null;
			_kit.Dispose();
		}

		private static B.Patient MakeMember(string lName,string fName="Dana",int year=1990) {
			return new B.Patient { LName=lName,FName=fName,Birthdate=year==0 ? DateTime.MinValue : new DateTime(year,5,6) };
		}

		private static string GetPatNums(B.Patient patient,List<B.PatientFor834Import> listPatients) {
			return string.Join(",",B.PatientFor834Import.GetPatientLimitedsByNameAndBirthday(patient,listPatients).Select(x => x.PatNum).OrderBy(x => x));
		}

		[TestMethod]
		public void AFile_IsOneQuestion_AndEachMemberFindsItsPatients() {
			Assert.IsTrue(MemberMatches.IsOn());
			_dictPatients["Sampleton Dana 1990-05-06"]=new[] { 31L };
			_dictPatients["Zimmer Dana 1990-05-06"]=new[] { 41L,42L };
			B.Patient[] arrayMembers=new[] { MakeMember("Zimmer"),MakeMember("Sampleton"),MakeMember("Nobody"),MakeMember("Sampleton",year:0),MakeMember("Sampleton",fName:" "),MakeMember("SAMPLETON ") };
			List<B.PatientFor834Import> listPatients=MemberMatches.Find(arrayMembers);
			CollectionAssert.AreEqual(new[] { "41,42","31","","","","31" },arrayMembers.Select(x => GetPatNums(x,listPatients)).ToList());
			CollectionAssert.AreEqual(new[] { 3 },_listCountsAsked,"Nobody is asked for without a name and a birth date, and the same member once.");
			CollectionAssert.AreEqual(new[] { "POST /patients/Search" },_kit.TakeRequests(),"No name stands in the URL.");
		}

		[TestMethod]
		public void ALongFile_IsAskedInParts() {
			_dictPatients["Member1400 Dana 1990-05-06"]=new[] { 77L };
			List<B.PatientFor834Import> listPatients=MemberMatches.Find(Enumerable.Range(0,2100).Select(x => MakeMember("Member"+x)));
			CollectionAssert.AreEqual(new[] { 1000,1000,100 },_listCountsAsked);
			Assert.AreEqual(77L,listPatients.Single().PatNum);
			Assert.AreEqual("Member1400",listPatients.Single().LName);
			_listCountsAsked.Clear();
			Assert.AreEqual(0,MemberMatches.Find(new List<B.Patient>()).Count);
			Assert.AreEqual(0,_listCountsAsked.Count);
		}

		///<summary>At Import, some time after the preview: only who had no match is asked for again, and nobody whom the user chose by hand.</summary>
		[TestMethod]
		public void AtTheImport_OnlyThoseWithoutAMatch_AreAskedForOnceMore() {
			_dictPatients["Sampleton Dana 1990-05-06"]=new[] { 31L };
			B.Patient patientChosen=MakeMember("Chosen");
			patientChosen.PatNum=55;
			B.Patient[] arrayMembers=new[] { MakeMember("Sampleton"),MakeMember("Added"),MakeMember("Nobody"),patientChosen };
			List<B.PatientFor834Import> listPatients=MemberMatches.Find(arrayMembers.Take(3));
			_dictPatients["Added Dana 1990-05-06"]=new[] { 32L };
			_listCountsAsked.Clear();
			MemberMatches.AddNewOnes(arrayMembers,listPatients);
			CollectionAssert.AreEqual(new[] { 2 },_listCountsAsked);
			CollectionAssert.AreEqual(new[] { "31","32","","" },arrayMembers.Select(x => GetPatNums(x,listPatients)).ToList());
		}

		///<summary>An API that does not know the question must not look like one that found nobody: each member would become a new patient.</summary>
		[TestMethod]
		public void AnAnswerWithoutMatches_OrWithTooFew_IsRefused() {
			foreach(JsonObject jsonObject in new[] { new JsonObject { ["Items"]=new JsonArray(),["HasMore"]=false },new JsonObject { ["Matches"]=new JsonArray() },
				new JsonObject { ["Matches"]=new JsonArray(new JsonObject()) } })
			{
				_kit.Server.SetupLists!.Serve(ApiOperations.SearchPatients,call => jsonObject.DeepClone());
				Assert.AreEqual("invalid_answer",Assert.ThrowsExactly<ApiException>(() => MemberMatches.Find(new[] { MakeMember("Sampleton") })).Code);
			}
		}

		[TestMethod]
		public void WithoutTheMember_OrWithPatientsReadFromTheDatabase_ItIsNotAsked() {
			MemberMatches.FuncIsServedOverride=null;
			Assert.IsFalse(MemberMatches.IsOn());
			MemberMatches.FuncIsServedOverride=() => true;
			ApiRouting.FuncIsReadRoutedOverride=x => false;
			Assert.IsFalse(MemberMatches.IsOn());
		}
	}
}
