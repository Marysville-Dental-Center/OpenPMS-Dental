// READS-INS, piece 2 (docs/port-notes/READS-INS.md): what Edit Insurance Plan reads, over the stand-in API: one question as it opens, by the coverage or by the subscription; the rows and the lists of the
// answer as the window works with them; a plan that is gone; how it is now before a save; what is asked at a click; carriers and employers from the lists in memory. No database exists in this suite, so
// a read that still goes there fails. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Text.Json.Nodes;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.InsuranceSetup;
using B=OpenPmsDentalBusiness;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class InsPlanEditDataTests {
		private const string EDIT="/insplans/5/Edit";
		private static readonly InsPlanEditKeys _keys=new InsPlanEditKeys(5,7,9);
		private TasksKit _kit=null!;
		private readonly FakeTasksApi _api=new FakeTasksApi();
		private int _status=200;

		[TestInitialize]
		public void TestInitialize() {
			_kit=new TasksKit();
			_kit.Server.FuncRaw=x => (_status==200 ? _api.Answer(x) : null)??new FakeRawAnswer { Status=_status==200 ? 404 : _status,ContentType="application/problem+json",
				Body=Encoding.UTF8.GetBytes(new JsonObject { ["type"]="about:blank",["title"]="No.",["status"]=_status==200 ? 404 : _status,["code"]=_status==200 ? "not_found" : "unavailable" }.ToJsonString()) };
			ApiRouting.FuncIsReadRoutedOverride=x => x==ApiArea.InsuranceSetup;
		}

		[TestCleanup]
		public void TestCleanup() {
			ApiRouting.FuncIsReadRoutedOverride=null;
			_kit.Dispose();
		}

		#region The stand-in
		private static List<B.Benefit> MakeBenefits() {
			return new List<B.Benefit> {
				InsuranceKit.Filled(new B.Benefit { BenefitNum=20,PlanNum=5,BenefitType=B.InsBenefitType.CoInsurance,CovCatNum=6,Percent=80,MonetaryAmt=-1,TimePeriod=B.BenefitTimePeriod.CalendarYear }),
				InsuranceKit.Filled(new B.Benefit { BenefitNum=21,PatPlanNum=9,BenefitType=B.InsBenefitType.Limitations,Percent=-1,MonetaryAmt=1500,TimePeriod=B.BenefitTimePeriod.CalendarYear }),
			};
		}

		private static JsonObject MakeName(long patNum,string lName) => new JsonObject { ["PatNum"]=patNum,["LName"]=lName,["FName"]="Sam",["Preferred"]="Al",["MiddleI"]="Q" };

		private static JsonObject MakeMember(long patNum,string lName,string patStatus) {
			JsonObject jsonObject=MakeName(patNum,lName);
			jsonObject["PatStatus"]=patStatus;
			return jsonObject;
		}

		private static JsonObject MakeSubscribers(int count,bool hasMore,params string[] arrayLNames) {
			return new JsonObject { ["Items"]=new JsonArray(arrayLNames.Select((x,i) => (JsonNode)new JsonObject { ["InsSubNum"]=i+30,["PatNum"]=i+40,["LName"]=x,["FName"]=x=="" ? "" : "Sam" }).ToArray()),
				["Count"]=count,["HasMore"]=hasMore };
		}

		private static JsonObject MakeEdit(long planNum=5) {
			return new JsonObject {
				["Plan"]=InsuranceKit.ToJson(new B.InsPlan { PlanNum=planNum,GroupName="Example Works",GroupNum="100",CarrierNum=3,PlanType="",FeeSched=4 }),
				["InsSub"]=InsuranceKit.ToJson(new B.InsSub { InsSubNum=7,PlanNum=5,Subscriber=10,SubscriberID="A1" }),
				["PatPlan"]=InsuranceKit.ToJson(new B.PatPlan { PatPlanNum=9,PatNum=11,Ordinal=1,InsSubNum=7 }),
				["Benefits"]=InsPlanEditCalls.ToJson(MakeBenefits()),
				["SubstitutionLinks"]=new JsonArray(new JsonObject { ["SubstitutionLinkNum"]=50,["CodeNum"]=60,["SubstitutionCode"]="D2140",["SubstOnlyIf"]="Always" }),
				["Carrier"]=null,["EmployerName"]="",
				["Subscriber"]=MakeName(10,"Sampleton"),["Patient"]=MakeName(11,"Example"),
				["SubscriberFamily"]=new JsonArray(MakeMember(12,"Guarantor","Patient"),MakeMember(10,"Sampleton","NonPatient"),MakeMember(11,"Example","Archived")),
				["Adjustments"]=new JsonArray(new JsonObject { ["ClaimProcNum"]=70,["PlanNum"]=5,["ProcDate"]="2026-03-02",["InsPayAmt"]=12.5,["DedApplied"]=3,["ETag"]="\"c1\"" }),
				["OtherSubscriptionCount"]=2,["OtherSubscribers"]=MakeSubscribers(2,false,"","Sampleton"),
				["DateLastBenefitRequest"]="2026-04-05",["DateBenefitsVerified"]="2026-05-06",["DateEligibilityVerified"]=null,
				["Covers"]=new JsonObject { ["PatNums"]=new JsonArray(10,11) },["ServerDateTime"]="2026-09-01T09:00:00-07:00" };
		}

		private static bool IsNotKnown(B.TableBase row,string column) {
			return (bool)typeof(B.TableBase).GetMethod("IsColumnNotKnown",BindingFlags.Instance|BindingFlags.NonPublic)!.Invoke(row,new object[] { column })!;
		}

		private string GetAsked() {
			string asked=string.Join(", ",_api.ListAsked.Select(x => x.request));
			_api.ListAsked.Clear();
			return asked;
		}
		#endregion The stand-in

		[TestMethod]
		public void Opening_IsOneQuestion_WithAllThatTheWindowShows() {
			_api.DictAnswers[EDIT]=MakeEdit();
			InsPlanEditData insPlanEditData=InsPlanEditData.Read(_keys);
			Assert.AreEqual("GET "+EDIT+"?PatPlanNum=9",GetAsked());
			Assert.AreEqual((5L,"Example Works",7L,"A1",9L),(insPlanEditData.Plan!.PlanNum,insPlanEditData.Plan.GroupName,insPlanEditData.Sub!.InsSubNum,insPlanEditData.Sub.SubscriberID,
				insPlanEditData.PatPlan!.PatPlanNum));
			Assert.AreEqual("Sampleton, 'Al' Sam Q; Example, 'Al' Sam Q",insPlanEditData.SubscriberName+"; "+insPlanEditData.PatientName);
			//The benefits as they were, whosever they are, and none of a percentage or an amount as the program keeps it: what is sent again is the same.
			CollectionAssert.AreEquivalent(new[] { "20 5 0 80 -1","21 0 9 -1 1500" },
				insPlanEditData.Benefits.Select(x => x.BenefitNum+" "+x.PlanNum+" "+x.PatPlanNum+" "+x.Percent+" "+x.MonetaryAmt).ToList());
			Assert.AreEqual(InsPlanEditCalls.ToJson(MakeBenefits()).ToJsonString(),InsPlanEditCalls.ToJson(insPlanEditData.Benefits.OrderBy(x => x.BenefitNum)).ToJsonString());
			B.SubstitutionLink substitutionLink=insPlanEditData.GetSubstitutionLinks(5).Single();
			Assert.AreEqual("50 5 60 D2140",substitutionLink.SubstitutionLinkNum+" "+substitutionLink.PlanNum+" "+substitutionLink.CodeNum+" "+substitutionLink.SubstitutionCode);
			substitutionLink.SubstitutionCode="D2150";
			Assert.AreEqual("D2140",insPlanEditData.GetSubstitutionLinks(5).Single().SubstitutionCode,"The window changes a copy.");
			Assert.AreEqual((2,false,"/Sampleton, Sam"),(insPlanEditData.OtherSubscriptionCount,insPlanEditData.HasMoreSubscribers,string.Join("/",insPlanEditData.OtherSubscribers)));
			Assert.AreEqual((new DateTime(2026,4,5),new DateTime(2026,5,6),DateTime.MinValue),
				(insPlanEditData.DateLastBenefitRequest,insPlanEditData.DateBenefitsVerified,insPlanEditData.DateEligibilityVerified));
			Assert.AreEqual("",GetAsked(),"Nothing more was asked.");
		}

		///<summary>What staff decided about a limit and the yearly maximum is no column of the table: from the member of the answer, and undecided where the API leaves it out.</summary>
		[TestMethod]
		public void Opening_TakesTheDecisionAboutTheYearlyMaximum() {
			JsonObject jsonObjectEdit=MakeEdit();
			jsonObjectEdit["Benefits"]!.AsArray().Select(x => x!.AsObject()).Single(x => (long)x["BenefitNum"]! ==21)["YearlyMaximum"]="Separate";
			_api.DictAnswers[EDIT]=jsonObjectEdit;
			CollectionAssert.AreEquivalent(new[] { (20L,B.EnumYearlyMaximum.Undecided),(21L,B.EnumYearlyMaximum.Separate) },
				InsPlanEditData.Read(_keys).Benefits.Select(x => (x.BenefitNum,x.YearlyMaximum)).ToList());
		}

		[TestMethod]
		public void Adjustment_HasWhatTheListShows_AndTheRestIsNotKnown() {
			_api.DictAnswers[EDIT]=MakeEdit();
			B.ClaimProc claimProc=InsPlanEditData.GetAdjustments(_keys).Single();
			Assert.AreEqual((70L,11L,7L,5L,B.ClaimProcStatus.Adjustment,new DateTime(2026,3,2),12.5,3d),
				(claimProc.ClaimProcNum,claimProc.PatNum,claimProc.InsSubNum,claimProc.PlanNum,claimProc.Status,claimProc.ProcDate,claimProc.InsPayAmt,claimProc.DedApplied));
			Assert.AreEqual("True False",IsNotKnown(claimProc,nameof(B.ClaimProc.FeeBilled))+" "+IsNotKnown(claimProc,nameof(B.ClaimProc.InsPayAmt)),
				"A row that is not whole is never saved whole.");
		}

		[TestMethod]
		public void WithoutACoverage_TheSubscriptionIsNamed_AndFromTheListOfPlansNeither() {
			JsonObject jsonObject=MakeEdit();
			jsonObject["PatPlan"]=null;
			jsonObject["Patient"]=null;
			jsonObject["Adjustments"]=new JsonArray();
			_api.DictAnswers[EDIT]=jsonObject;
			InsPlanEditData insPlanEditData=InsPlanEditData.Read(new InsPlanEditKeys(5,7,0));
			Assert.AreEqual("GET "+EDIT+"?InsSubNum=7",GetAsked());
			Assert.IsNull(insPlanEditData.PatPlan);
			Assert.AreEqual((7L,"",0),(insPlanEditData.Sub!.InsSubNum,insPlanEditData.PatientName,insPlanEditData.Adjustments.Count));
			jsonObject["InsSub"]=null;
			jsonObject["Subscriber"]=null;
			insPlanEditData=InsPlanEditData.Read(new InsPlanEditKeys(5,0,0));
			Assert.AreEqual("GET "+EDIT,GetAsked());
			Assert.IsNull(insPlanEditData.Sub);
			Assert.AreEqual("",insPlanEditData.SubscriberName);
		}

		[TestMethod]
		public void PlanThatIsGone_IsNoError_AndNoAnswerIs() {
			Assert.IsNull(InsPlanEditData.Read(_keys).Plan);
			InsPlanEditData insPlanEditData=InsPlanEditData.ReadNow(_keys);
			Assert.IsNull(insPlanEditData.GetPlanOfCoverage());
			Assert.IsTrue(insPlanEditData.IsPlanOfSubscriptionGone(5));
			_status=503;
			Assert.ThrowsExactly<ApiException>(() => InsPlanEditData.Read(_keys));
			_status=200;
			_api.DictAnswers[EDIT]=MakeEdit();
			_api.DictAnswers[EDIT].Remove("OtherSubscribers");
			Assert.AreEqual("invalid_answer",Assert.ThrowsExactly<ApiException>(() => InsPlanEditData.Read(_keys)).Code,"A part that is not there must not look empty.");
		}

		///<summary>Before a save with a plan picked from the list: the plan shown, and the one that the coverage is still on.</summary>
		[TestMethod]
		public void HowItIsNow_WithAPlanPicked_HasTheCoveragesPlanToo() {
			_api.DictAnswers["/insplans/6/Edit"]=MakeEdit(6);
			JsonObject jsonObjectBefore=MakeEdit();
			jsonObjectBefore["Plan"]!["GroupName"]="Before";
			_api.DictAnswers[EDIT]=jsonObjectBefore;
			InsPlanEditData insPlanEditData=InsPlanEditData.ReadNow(new InsPlanEditKeys(6,7,9));
			Assert.AreEqual("GET /insplans/6/Edit?PatPlanNum=9, GET "+EDIT,GetAsked());
			Assert.AreEqual((6L,5L),(insPlanEditData.Plan!.PlanNum,insPlanEditData.GetPlanOfCoverage()!.PlanNum));
			Assert.AreEqual("Before",insPlanEditData.GetPlanNow(5)!.GroupName);
			Assert.IsNull(insPlanEditData.GetPlanNow(4));
			Assert.IsFalse(insPlanEditData.IsPlanOfSubscriptionGone(5));
			_api.DictAnswers[EDIT]=MakeEdit();
			insPlanEditData=InsPlanEditData.ReadNow(_keys);
			Assert.AreEqual("GET "+EDIT+"?PatPlanNum=9",GetAsked(),"Not picked: one question.");
			Assert.AreSame(insPlanEditData.Plan,insPlanEditData.GetPlanOfCoverage());
		}

		[TestMethod]
		public void OtherSubscribers_AreCountedAndListedPageByPage() {
			const string SUBSCRIBERS="/insplans/5/Subscribers";
			JsonObject Page(int count,bool hasMore,params string[] arrayLNames) {
				JsonObject jsonObject=MakeSubscribers(count,hasMore,arrayLNames);
				jsonObject["Covers"]=new JsonObject { ["PatNums"]=new JsonArray() };
				return jsonObject;
			}
			_api.DictAnswers[SUBSCRIBERS]=Page(501,true);
			Assert.AreEqual(501,InsPlanEditData.CountOtherSubscriptions(_keys));
			StringAssert.StartsWith(GetAsked(),"GET "+SUBSCRIBERS+"?ExceptInsSubNum=7&Limit=");
			Func<RecordedRequest,FakeRawAnswer?> funcRaw=_kit.Server.FuncRaw!;
			_kit.Server.FuncRaw=x => {
				_api.DictAnswers[SUBSCRIBERS]=x.PathAndQuery.Contains("Offset=2") ? Page(3,false,"Third") : Page(3,true,"First","Second");
				return funcRaw(x);
			};
			Assert.AreEqual("First, Sam/Second, Sam/Third, Sam",string.Join("/",InsPlanEditData.GetOtherSubscribers(_keys)));
			Assert.AreEqual("GET "+SUBSCRIBERS+"?ExceptInsSubNum=7&Limit=1000, GET "+SUBSCRIBERS+"?ExceptInsSubNum=7&Offset=2&Limit=1000",GetAsked());
		}

		[TestMethod]
		public void AtAClick_ItAsksOnlyThat() {
			_api.DictAnswers["/insplans/5/BenefitNotes"]=new JsonObject { ["InsSubNum"]=30,["BenefitNotes"]="A synthetic note" };
			Assert.AreEqual("A synthetic note",InsPlanEditData.GetBenefitNotesOfOther(_keys));
			Assert.AreEqual("GET /insplans/5/BenefitNotes?ExceptInsSubNum=7",GetAsked());
			string Why(int claimCount,int claimProcCount,int etransCount,int payPlanCount,bool stopsChange) {
				_api.DictAnswers["/inssubs/7/Use"]=new JsonObject { ["ClaimCount"]=claimCount,["ClaimProcCount"]=claimProcCount,["EtransCount"]=etransCount,["PayPlanCount"]=payPlanCount,
					["StopsChange"]=stopsChange,["StopsDelete"]=true };
				return InsPlanEditData.GetReasonNotToChangeSubscriber(7);
			}
			Assert.AreEqual("",Why(0,4,0,0,false),"Estimates stop only a deletion.");
			StringAssert.Contains(Why(1,1,1,1,true),"existing claims");
			StringAssert.Contains(Why(0,0,1,1,true),"existing etrans");
			StringAssert.Contains(Why(0,0,0,1,true),"payment plans");
		}

		///<summary>The family comes with the plan, in the order to choose from, and has what the list shows; anything else of them is not known. Only for somebody of another family, chosen and not saved
		///yet, more is asked.</summary>
		[TestMethod]
		public void AnotherSubscriber_IsChosenFromTheFamilyOfTheStoredOne() {
			_api.DictAnswers[EDIT]=MakeEdit();
			foreach(long patNum in new[] { 10L,11L }) {//as stored, and another of the family chosen before
				B.Family family=InsPlanEditData.GetFamilyOfSubscriber(_keys,patNum);
				Assert.AreEqual("GET "+EDIT+"?PatPlanNum=9",GetAsked());
				Assert.AreEqual("12 Sam 'Al' Q Guarantor (Patient)/10 Sam 'Al' Q Sampleton (NonPatient)/11 Sam 'Al' Q Example (Archived)",
					string.Join("/",family.ListPats.Select(x => x.PatNum+" "+x.GetNameFL()+" ("+x.PatStatus+")")));
				Assert.AreEqual("True False",IsNotKnown(family.ListPats[0],nameof(B.Patient.Birthdate))+" "+IsNotKnown(family.ListPats[0],nameof(B.Patient.PatStatus)),"Never saved as a whole patient.");
			}
			B.Family familyGone=InsPlanEditData.GetFamilyOfSubscriber(_keys,99);
			Assert.AreEqual("GET "+EDIT+"?PatPlanNum=9",GetAsked());
			StringAssert.EndsWith(_kit.Server.GetRequests().Last().PathAndQuery,"/patients/99","Somebody who is not in the answer is asked for.");
			Assert.AreEqual(0,familyGone.ListPats.Length);
			_api.DictAnswers[EDIT]["SubscriberFamily"]![0]!["PatStatus"]="1";
			Assert.AreEqual("invalid_answer",Assert.ThrowsExactly<ApiException>(() => InsPlanEditData.GetFamilyOfSubscriber(_keys,10)).Code);
		}

		///<summary>The database's comparison, from the lists in memory: case, accents and trailing spaces make no difference, a phone's format neither.</summary>
		[TestMethod]
		public void CarriersAndEmployers_AreFoundInMemory() {
			B.Carrier Make(long carrierNum,string phone) => InsuranceKit.Filled(new B.Carrier { CarrierNum=carrierNum,CarrierName="Synthétic Dental",Address="1 Example St",City="Sampleton",State="OR",Zip="97000",
				Phone=phone,ElectID="12345" });
			B.Carriers.FillCacheFromTable(B.Crud.CarrierCrud.ListToTable(new List<B.Carrier> { Make(3,"(555)555-0140"),Make(4,"555.555.0140"),Make(5,"") },"Carrier"));
			B.Employers.FillCacheFromTable(B.Crud.EmployerCrud.ListToTable(new List<B.Employer> { InsuranceKit.Filled(new B.Employer { EmployerNum=2,EmpName="Example Works" }) },"Employer"));
			try {
				B.Carrier carrier=Make(0,"5555550140");
				carrier.CarrierName="SYNTHETIC dental  ";
				Assert.AreEqual(3,B.Carriers.GetIdenticalNum(carrier));
				Assert.AreEqual(4,B.Carriers.GetIdenticalNum(carrier,new B.Carrier { CarrierNum=4 }),"The one before, when it is one of them.");
				Assert.AreEqual(3,B.Carriers.GetIdenticalNum(carrier,new B.Carrier { CarrierNum=5 }));
				carrier.ElectID="12346";
				Assert.AreEqual(0,B.Carriers.GetIdenticalNum(carrier));
				Assert.AreEqual("Synthétic Dental",B.Carriers.GetCarrierDB(5).CarrierName);
				Assert.IsNull(B.Carriers.GetCarrierDB(6));
				Assert.AreEqual(2,B.Employers.GetByName("example WORKS ").EmployerNum);
				Assert.IsNull(B.Employers.GetByName("Example Work"));
				Assert.AreEqual("",GetAsked());
			}
			finally {
				B.Carriers.ClearCache();
				B.Employers.ClearCache();
			}
		}
	}
}
