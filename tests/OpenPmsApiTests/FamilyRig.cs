// READS-S3 (docs/port-notes/READS-S3.md; docs/specs/api-reads.md, section 15): getFamilyModule from a stand-in, over rows that a test makes or reads from its scratch database. The facts of the answer
// (ages, masks, history dates, who was merged) are worked out here by themselves, not by the program. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json.Nodes;
using CodeBase;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Rows;
using B=OpenPmsDentalBusiness;

namespace OpenPmsApi.Tests {
	///<summary>What the API knows of one patient's family.</summary>
	internal sealed class FamilyFacts {
		public long PatNum;
		///<summary>In the order of the answer, the guarantor first.</summary>
		public List<B.Patient> Members=new List<B.Patient>();
		public DateTime Today=DateTime.Today;
		public bool IsBirthdateMasked;
		public bool IsSsnMasked;
		public Dictionary<long,long> DictSpecialties=new Dictionary<long,long>();
		public HashSet<long> Merged=new HashSet<long>();
		public List<B.Patient> OtherPatients=new List<B.Patient>();
		public B.PatientNote PatientNote=new B.PatientNote();
		public List<(B.PatPlan patPlan,B.InsSub insSub,B.InsPlan insPlan,B.Carrier carrier,B.Employer? employer)> Insurance=new List<(B.PatPlan,B.InsSub,B.InsPlan,B.Carrier,B.Employer?)>();
		public List<PatPlanInvalid> InvalidPatPlans=new List<PatPlanInvalid>();
		public List<B.Benefit> Benefits=new List<B.Benefit>();
		public List<FamilyModuleInsHistoryItem> InsHistory=new List<FamilyModuleInsHistoryItem>();
		public List<B.InsPending> InsPendings=new List<B.InsPending>();
		public B.DiscountPlanSub? DiscountPlanSub;
		public B.DiscountPlan? DiscountPlan;
		public List<B.Recall> Recalls=new List<B.Recall>();
		public List<B.PatField> PatFields=new List<B.PatField>();
		public List<B.RefAttach> RefAttaches=new List<B.RefAttach>();
		public List<B.Guardian> Guardians=new List<B.Guardian>();
		public List<B.PatRestriction> PatRestrictions=new List<B.PatRestriction>();
		public B.PayorType? PayorType;
		public DateTime DateDischarge;
		public ApiDocument? Picture;
		public List<B.Patient> SuperFamilyMembers=new List<B.Patient>();
		public List<B.PatField> PatFieldsSuperFamily=new List<B.PatField>();
		public List<B.Patient> Clones=new List<B.Patient>();
		public List<B.Popup> PopUps=new List<B.Popup>();
		///<summary>Left out of the answer though it was asked for.</summary>
		public string PartMissing="";

		private static JsonObject ToJson<T>(T row) where T:B.TableBase {
			return ApiRowValues.ToJson(ApiRowTables.Get<T>(),row);
		}

		private static JsonArray ToArray<T>(IEnumerable<T> listRows) where T:B.TableBase {
			return ScreenPractice.ToArray(listRows.Select(ToJson));
		}

		private static JsonArray ToFacts(IEnumerable<object> listFacts) {
			return ScreenPractice.ToArray(listFacts.Select(ScreenPractice.ToNode));
		}

		private JsonObject ToMember(B.Patient patient) {
			JsonObject jsonObject=ToJson(patient);
			if(IsBirthdateMasked && patient.Birthdate.Year>1880) {
				jsonObject.Remove("Birthdate");
			}
			if(IsSsnMasked && patient.SSN.Length>4) {
				jsonObject["SSN"]=new string('x',patient.SSN.Length-4)+patient.SSN.Substring(patient.SSN.Length-4);
			}
			return jsonObject;
		}

		private PatientMemberFacts ToFacts(B.Patient patient) {
			DateTime dateEnd=patient.DateTimeDeceased.Year>1880 ? patient.DateTimeDeceased.Date : Today;
			int months=(dateEnd.Year-patient.Birthdate.Year)*12+dateEnd.Month-patient.Birthdate.Month-(dateEnd.Day<patient.Birthdate.Day ? 1 : 0);
			bool hasAge=patient.Birthdate.Year>=1880 && patient.Birthdate<=dateEnd;
			return new PatientMemberFacts { PatNum=patient.PatNum,AgeYears=hasAge ? months/12 : (int?)null,AgeMonths=hasAge ? months%12 : (int?)null,IsMerged=Merged.Contains(patient.PatNum),
				Specialty=DictSpecialties.TryGetValue(patient.PatNum,out long defNum) ? defNum : (long?)null };
		}

		private static Recall ToApi(B.Recall recall) {
			DateOnly? ToDate(DateTime date) => date.Year<1880 ? (DateOnly?)null : DateOnly.FromDateTime(date);
			return new Recall { RecallNum=recall.RecallNum,PatNum=recall.PatNum,DateDueCalc=ToDate(recall.DateDueCalc),DateDue=ToDate(recall.DateDue),DatePrevious=ToDate(recall.DatePrevious),
				DateScheduled=ToDate(recall.DateScheduled),DateTStamp=PracticeClock.ToApi(recall.DateTStamp),DisableUntilBalance=(decimal)recall.DisableUntilBalance,DisableUntilDate=ToDate(recall.DisableUntilDate),
				IsDisabled=recall.IsDisabled,Note=recall.Note,Priority=recall.Priority.ToString(),RecallStatus=recall.RecallStatus==0 ? (long?)null : recall.RecallStatus,RecallTypeNum=recall.RecallTypeNum,
				TimePatternOverride=recall.TimePatternOverride,RecallInterval=new RecallRecallInterval { Years=recall.RecallInterval.Years,Months=recall.RecallInterval.Months,Weeks=recall.RecallInterval.Weeks,
					Days=recall.RecallInterval.Days } };
		}

		public JsonObject ToAnswer(string parts) {
			JsonObject jsonObject=new JsonObject {
				["PatNum"]=PatNum,["Covers"]=new JsonArray(Members.Select(x => (JsonNode)x.PatNum).ToArray()),["ETags"]=new JsonArray(),
				["Family"]=new JsonObject { ["Guarantor"]=Members[0].PatNum,["SuperFamily"]=null,["Members"]=ScreenPractice.ToArray(Members.Select(ToMember)) },
				["MemberFacts"]=ToFacts(Members.Select(ToFacts)),
				["OtherPatients"]=ToFacts(OtherPatients.Select(x => new PatientNames { PatNum=x.PatNum,LName=x.LName,FName=x.FName,MiddleI=x.MiddleI,Preferred=x.Preferred })),
			};
			foreach(string part in parts.Split(',')) {
				Add(jsonObject,part);
			}
			if(PartMissing!="") {
				Assert(jsonObject.Remove(PartMissing));
			}
			return jsonObject;
		}

		private static void Assert(bool isTrue) {
			Microsoft.VisualStudio.TestTools.UnitTesting.Assert.IsTrue(isTrue);
		}

		private void Add(JsonObject jsonObject,string part) {
			switch(part) {
				case "PatientNote": jsonObject["PatientNote"]=ToJson(PatientNote); return;
				case "Insurance":
					jsonObject["Insurance"]=new JsonArray(new JsonObject { ["PatNum"]=PatNum,["Items"]=ScreenPractice.ToArray(Insurance.Select(x => new JsonObject { ["PatPlan"]=ToJson(x.patPlan),
						["InsSub"]=ToJson(x.insSub),["InsPlan"]=ToJson(x.insPlan),["Carrier"]=ToJson(x.carrier),["Employer"]=x.employer==null ? null : ToJson(x.employer),["Subscriber"]=null })) });
					jsonObject["HasInvalidPatPlans"]=InvalidPatPlans.Count>0;
					jsonObject["InvalidPatPlans"]=ToFacts(InvalidPatPlans);
					return;
				case "Benefits": jsonObject["Benefits"]=ToArray(Benefits); return;
				case "InsHistory": jsonObject["InsHistory"]=ToFacts(InsHistory); return;
				case "InsPendings": jsonObject["InsPendings"]=ToArray(InsPendings); return;
				case "DiscountPlan":
					jsonObject["DiscountPlanSub"]=DiscountPlanSub==null ? null : ToJson(DiscountPlanSub);
					jsonObject["DiscountPlan"]=DiscountPlan==null ? null : ToJson(DiscountPlan);
					return;
				case "Recalls": jsonObject["Recalls"]=ToFacts(Recalls.Select(ToApi)); return;
				case "PatFields": jsonObject["PatFields"]=ToArray(PatFields); return;
				case "Referrals": jsonObject["RefAttaches"]=ToArray(RefAttaches); return;
				case "Guardians": jsonObject["Guardians"]=ToArray(Guardians); return;
				case "PatRestrictions": jsonObject["PatRestrictions"]=ToArray(PatRestrictions); return;
				case "PayorType": jsonObject["PayorType"]=PayorType==null ? null : ToJson(PayorType); return;
				case "ResponsParty": return;//among OtherPatients
				case "Discharge": jsonObject["DischargeDate"]=DateDischarge.Year<1880 ? null : JsonValue.Create(DateDischarge.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture)); return;
				case "Picture": jsonObject["Picture"]=Picture==null ? null : ScreenPractice.ToNode(Picture); return;
				case "SuperFamily":
					jsonObject["SuperFamilyMembers"]=ToFacts(SuperFamilyMembers.Select(x => new FamilyModuleSuperFamilyMembersItem { PatNum=x.PatNum,Guarantor=x.Guarantor,LName=x.LName,FName=x.FName,
						MiddleI=x.MiddleI,Preferred=x.Preferred,PatStatus=x.PatStatus.ToString(),HasSuperBilling=x.HasSuperBilling,IsMerged=Merged.Contains(x.PatNum),
						PatFields=PatFieldsSuperFamily.FindAll(y => y.PatNum==x.PatNum).Select(y => new FamilyModuleSuperFamilyMembersItemPatFieldsItem { FieldName=y.FieldName,FieldValue=y.FieldValue }).ToList() }));
					return;
				case "Clones":
					jsonObject["Clones"]=ToFacts(Clones.Select(x => new FamilyModuleClonesItem { PatNum=x.PatNum,LName=x.LName,FName=x.FName,MiddleI=x.MiddleI,Preferred=x.Preferred,
						PatStatus=x.PatStatus.ToString(),ClinicNum=x.ClinicNum==0 ? (long?)null : x.ClinicNum,Specialty=DictSpecialties.TryGetValue(x.PatNum,out long defNum) ? defNum : (long?)null }));
					return;
				case "PopUps": jsonObject["PopUps"]=ToArray(PopUps); return;
				default: throw new InvalidOperationException("The specification has no part "+part+".");
			}
		}
	}

	///<summary>getFamilyModule. FuncGetFacts: null for a patient that does not exist.</summary>
	internal sealed class FamilyPractice:ScreenPractice {
		public const string PATH="/api/v1/familymodules/";
		public Func<long,FamilyFacts?> FuncGetFacts=MakeFamily;

		public FamilyPractice(FakeApiServer fakeApiServer):base(fakeApiServer) {
		}

		protected override bool IsOfScreen(string path) {
			return path.StartsWith(PATH,StringComparison.Ordinal);
		}

		protected override JsonObject? Make(string path,Dictionary<string,string> dictQuery,JsonObject? jsonObjectSaved) {
			return FuncGetFacts(long.Parse(path=="" ? dictQuery["PatNum"] : path.Substring(PATH.Length),CultureInfo.InvariantCulture))?.ToAnswer(dictQuery["Parts"]);
		}

		///<summary>A family of two for any number: the patient, and the next number as a child.</summary>
		public static FamilyFacts MakeFamily(long patNum) {
			FamilyFacts familyFacts=new FamilyFacts { PatNum=patNum,Members=new List<B.Patient> { PatientsKit.MakePatient(patNum),PatientsKit.MakePatient(patNum+1) } };
			familyFacts.Members[1].Guarantor=patNum;
			familyFacts.Members[1].FName="Ben";
			return familyFacts;
		}
	}
}
