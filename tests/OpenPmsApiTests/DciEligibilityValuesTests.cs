// READS-INS, piece 2 (docs/port-notes/READS-INS.md): what the older eligibility request says of the patient and the subscriber, asked of the stand-in API: by their keys, and refused when a birth date is not
// shown to the user. No database exists in this suite, so a read that still goes there fails. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using CodeBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness.Api;
using B=OpenPmsDentalBusiness;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class DciEligibilityValuesTests {
		private TasksKit _kit=null!;
		private readonly FakeTasksApi _api=new FakeTasksApi();
		private readonly Dictionary<long,JsonObject> _dictPatients=new Dictionary<long,JsonObject>();

		[TestInitialize]
		public void TestInitialize() {
			_kit=new TasksKit();
			_kit.Server.FuncRaw=x => {
				IEnumerable<long> enumerablePatNums=Regex.Match(Uri.UnescapeDataString(x.PathAndQuery),"PatNums=([0-9,]+)(&|$)").Groups[1].Value.Split(',').Select(long.Parse);
				_api.DictAnswers["/patients"]=new JsonObject { ["Items"]=new JsonArray(enumerablePatNums.Where(_dictPatients.ContainsKey).Select(y => (JsonNode?)_dictPatients[y].DeepClone()).ToArray()) };
				return _api.Answer(x);
			};
			B.Providers.FillCacheFromTable(B.Crud.ProviderCrud.ListToTable(new List<B.Provider> { new B.Provider { ProvNum=4,FName="Paul",LName="Primary",IsHidden=true } }));
			ApiRouting.FuncIsReadRoutedOverride=x => x==ApiArea.InsuranceSetup;
		}

		[TestCleanup]
		public void TestCleanup() {
			ApiRouting.FuncIsReadRoutedOverride=null;
			_kit.Dispose();
		}

		private JsonObject Serve(long patNum,Action<B.Patient> action) {
			B.Patient patient=PatientsKit.MakePatient(patNum);
			action(patient);
			return _dictPatients[patNum]=PatientsKit.ToJson(patient);
		}

		private string GetAsked() {
			return string.Join(" / ",_api.ListAsked.Select(x => Uri.UnescapeDataString(x.request)));
		}

		[TestMethod]
		public void PatientAndSubscriber_InOneQuestion_NotTheGuarantor() {
			Serve(5,x => x.Guarantor=7);
			Serve(7,x => x.FName="Gus");
			Serve(6,x => {
				x.FName="Sue";
				x.Gender=B.PatientGender.Female;
				x.Birthdate=DateTime.MinValue;
			});
			B.DciEligibilityValues dciEligibilityValues=B.DciEligibilityValues.Read(5,6);
			Assert.AreEqual("GET /patients?PatNums=5,6&Limit=1000",GetAsked());
			Assert.AreEqual("Ann Example 02/03/1990 False",dciEligibilityValues.Patient!.FName+" "+dciEligibilityValues.Patient.LName+" "+dciEligibilityValues.Patient.Birthdate+" "
				+dciEligibilityValues.Patient.IsFemale);
			Assert.AreEqual("Sue 01/01/0001 True",dciEligibilityValues.Subscriber!.FName+" "+dciEligibilityValues.Subscriber.Birthdate+" "+dciEligibilityValues.Subscriber.IsFemale);
			Assert.AreEqual(("Paul","Primary"),dciEligibilityValues.ProviderPrimary);
			Assert.IsNull(dciEligibilityValues.ProviderDefault);
		}

		[TestMethod]
		public void OwnSubscriber_IsAskedOnce() {
			Serve(5,x => { });
			B.DciEligibilityValues dciEligibilityValues=B.DciEligibilityValues.Read(5,5);
			Assert.AreEqual("GET /patients?PatNums=5&Limit=1000",GetAsked());
			Assert.AreEqual(dciEligibilityValues.Patient!.Birthdate,dciEligibilityValues.Subscriber!.Birthdate);
		}

		[TestMethod]
		public void RelationshipCode_ByTheRelationship_NothingChosenIsOther() {
			Assert.AreEqual("18,01,19,34",string.Join(",",new[] { B.Relat.Self,B.Relat.Spouse,B.Relat.Child,(B.Relat)(-1) }.Select(B.DciEligibilityValues.GetRelationshipCode)));
			Assert.IsTrue(Enum.GetValues(typeof(B.Relat)).Cast<B.Relat>().Where(x => x>B.Relat.Child).All(x => B.DciEligibilityValues.GetRelationshipCode(x)=="34"));
		}

		[TestMethod]
		public void PatientGone_IsNobody() {
			B.DciEligibilityValues dciEligibilityValues=B.DciEligibilityValues.Read(5,0);
			Assert.IsNull(dciEligibilityValues.Patient);
			Assert.IsNull(dciEligibilityValues.Subscriber);
			Assert.IsNull(dciEligibilityValues.ProviderPrimary);
		}

		///<summary>A person without a birth date went out as born on 01/01/0001.</summary>
		[TestMethod]
		public void NoBirthDateInTheChart_IsRefused_AndSaysWhose() {
			string GetProblem(long patNumSubscriber) {
				try {
					B.DciEligibilityValues.Read(5,patNumSubscriber).CheckBirthdates(patNumSubscriber==5);
					return "";
				}
				catch(ODException ex) {
					Assert.IsFalse(ex.Message.Contains("Example") || ex.Message.Contains("0001"),"No name and no date in the message.");
					return ex.Message;
				}
			}
			void ServeBoth(bool hasPatient,bool hasSubscriber) {
				Serve(5,x => x.Birthdate=hasPatient ? new DateTime(1990,2,3) : DateTime.MinValue);
				Serve(6,x => x.Birthdate=hasSubscriber ? new DateTime(1979,1,2) : DateTime.MinValue);
			}
			ServeBoth(true,true);
			Assert.AreEqual("",GetProblem(6));
			Assert.AreEqual("",GetProblem(0),"No subscriber.");
			ServeBoth(true,false);
			StringAssert.StartsWith(GetProblem(6),"The subscriber has no birth date in the chart.");
			ServeBoth(false,true);
			StringAssert.StartsWith(GetProblem(6),"The patient has no birth date in the chart.");
			Assert.IsFalse(GetProblem(6).Contains("subscriber"));
			ServeBoth(false,false);
			StringAssert.StartsWith(GetProblem(6),"The patient has no birth date in the chart.\r\nThe subscriber has no birth date in the chart.");
			Assert.IsFalse(GetProblem(5).Contains("subscriber"),"One person is named once.");
		}

		[TestMethod]
		[DataRow(5L)]
		[DataRow(6L)]
		public void BirthDateNotShown_IsRefusedWithTheReason_NeverSentBlank(long patNum) {
			Serve(5,x => { });
			Serve(6,x => { });
			_dictPatients[patNum].Remove("Birthdate");
			ODException odException=Assert.ThrowsExactly<ODException>(() => B.DciEligibilityValues.Read(5,6));
			StringAssert.Contains(odException.Message,B.GroupPermissions.GetDesc(B.EnumPermType.PatientDOBView));
			Assert.IsFalse(odException.Message.Contains("Example"),"No name in the message.");
		}
	}
}
