// READS-INS, piece 6 (docs/port-notes/READS-INS.md): the Insurance Verification List, read through the OpenPMS API: one call for a list, with what the window shows beside it for the row that is chosen.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json.Nodes;
using CodeBase;
using OpenPmsDentalBusiness.Api.PatientsArea;
using OpenPmsDentalBusiness.Api.Rows;
using DbPatientFieldShown=OpenPmsDentalBusiness.PatientFieldShown;

namespace OpenPmsDentalBusiness.Api.InsuranceSetup {
	///<summary>The days that are typed in the window, for one kind of plan. The dates are those of the appointments, whole days.</summary>
	public sealed class VerifyDays {
		public DateTime DateFrom { get; }
		public DateTime DateTo { get; }
		public int PatientEnrollmentDays { get; }
		public int BenefitEligibilityDays { get; }

		public VerifyDays(DateTime dateFrom,DateTime dateTo,int patientEnrollmentDays,int benefitEligibilityDays) {
			DateFrom=dateFrom;
			DateTo=dateTo;
			PatientEnrollmentDays=patientEnrollmentDays;
			BenefitEligibilityDays=benefitEligibilityDays;
		}
	}

	///<summary>A row of the list that came through the API, with what is shown of it when it is chosen.</summary>
	public sealed class VerifyWorklistRow:InsVerifyGridObject {
		public InsVerifyWorklistItem Item { get; }

		internal VerifyWorklistRow(InsVerifyWorklistItem insVerifyWorklistItem) {
			Item=insVerifyWorklistItem;
			IsForMedicaidPlan=insVerifyWorklistItem.IsMedicaid??false;
		}

		public string SubscriberName => Patients.GetNameFL(Item.SubscriberLName??"",Item.SubscriberFName??"",Item.SubscriberPreferred??"",Item.SubscriberMiddleI??"");

		public DbPatientFieldShown Birthdate => ToBirthdate(Item.PatNum,Item.Birthdate);

		public DbPatientFieldShown SubscriberBirthdate => ToBirthdate(Item.Subscriber??0,Item.SubscriberBirthdate);

		///<summary>As the API sends it: the number, or its mask. One that did not come is a mask too.</summary>
		public DbPatientFieldShown SubscriberSSN => DbPatientFieldShown.Ssn(Item.Subscriber??0,Item.SubscriberSSN??"xxxxxxxxx",PatientImports.FieldViewPlace.InsVerificationList);

		///<summary>Empty when it is not known; what is no date is a mask, and so is one that did not come.</summary>
		private static DbPatientFieldShown ToBirthdate(long patNum,string? birthdate) {
			if(birthdate=="") {
				return DbPatientFieldShown.Birthdate(patNum,DateTime.MinValue,PatientImports.FieldViewPlace.InsVerificationList);
			}
			return DateTime.TryParseExact(birthdate,"yyyy-MM-dd",CultureInfo.InvariantCulture,DateTimeStyles.None,out DateTime date)
				? DbPatientFieldShown.Birthdate(patNum,date,PatientImports.FieldViewPlace.InsVerificationList) : DbPatientFieldShown.BirthdateLeftOut(patNum,PatientImports.FieldViewPlace.InsVerificationList);
		}
	}

	public static class VerifyWorklists {
		///<summary>As InsVerifies.GetVerifyGridList is asked: listClinicNums with -1, or empty, is all, and 0 is none; listRegionDefNums with 0 or -1 is all; defNumStatus below 1 and userNum -1 are all;
		///listCarrierNums empty is all. isPastDue: the days back that the practice has set, which the server knows, in place of the days of the appointments.</summary>
		public static ApiListQuestion Ask(InsVerifyListType insVerifyListType,bool isPastDue,VerifyDays verifyDaysStandard,VerifyDays verifyDaysMedicaid,List<long> listClinicNums,List<long> listRegionDefNums,
			long defNumStatus,long userNum,List<long> listCarrierNums)
		{
			List<(string,string?)> listParameters=new List<(string,string?)>();
			if(insVerifyListType!=InsVerifyListType.Medicaid) {
				AddDays(listParameters,verifyDaysStandard,isPastDue,"");
			}
			if(insVerifyListType!=InsVerifyListType.Standard) {
				AddDays(listParameters,verifyDaysMedicaid,isPastDue,"Medicaid");
			}
			bool isAllClinics=listClinicNums.Count==0 || listClinicNums.Contains(-1);
			listParameters.Add(("PastDue",isPastDue ? "true" : ""));
			listParameters.Add(("Filing",insVerifyListType==InsVerifyListType.Both ? "" : insVerifyListType.ToString()));
			listParameters.Add(("ClinicNums",isAllClinics ? "" : ToText(listClinicNums)));
			//The clinics to choose from are those of the regions, so with clinics chosen the regions say nothing more.
			listParameters.Add(("Regions",!isAllClinics || listRegionDefNums.Any(x => x<1) ? "" : ToText(listRegionDefNums)));
			listParameters.Add(("DefNum",defNumStatus<1 ? "" : ToText(defNumStatus)));
			listParameters.Add(("UserNum",userNum<0 ? "" : ToText(userNum)));
			listParameters.Add(("CarrierNums",ToText(listCarrierNums)));
			return new ApiListQuestion(ApiOperations.ListInsVerifyWorklist,listParameters);
		}

		private static void AddDays(List<(string,string?)> listParameters,VerifyDays verifyDays,bool isPastDue,string suffix) {
			if(!isPastDue) {
				listParameters.Add(("DateFrom"+suffix,ToText(verifyDays.DateFrom)));
				listParameters.Add(("DateTo"+suffix,ToText(verifyDays.DateTo)));
			}
			listParameters.Add(("PatientEnrollmentDays"+suffix,ToText(verifyDays.PatientEnrollmentDays)));
			listParameters.Add(("BenefitEligibilityDays"+suffix,ToText(verifyDays.BenefitEligibilityDays)));
		}

		private static string ToText(long number) => number.ToString(CultureInfo.InvariantCulture);

		private static string ToText(DateTime date) => date.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture);

		private static string ToText(IEnumerable<long> enumerableNums) => string.Join(",",enumerableNums.Distinct().OrderBy(x => x).Select(x => ToText(x)));

		///<summary>The rows, in the order of the appointments. Throws ApiException (invalid_answer) for an answer that cannot be used.</summary>
		public static List<InsVerifyGridObject> Read(JsonObject jsonObject) {
			return InsuranceLists.Read<InsVerifyWorklist>(ApiOperations.ListInsVerifyWorklist,jsonObject).Items.Select(ToRow).ToList();
		}

		private static InsVerifyGridObject ToRow(InsVerifyWorklistItem insVerifyWorklistItem) {
			VerifyWorklistRow verifyWorklistRow=new VerifyWorklistRow(insVerifyWorklistItem);
			InsVerify insVerify=ToInsVerify(insVerifyWorklistItem.InsVerify,insVerifyWorklistItem);
			if(insVerify.VerifyType==VerifyTypes.InsuranceBenefit) {
				verifyWorklistRow.InsVerifyPlan=insVerify;
				return verifyWorklistRow;
			}
			verifyWorklistRow.InsVerifyPat=insVerify;
			if(insVerifyWorklistItem.PlanInsVerify!=null) {
				verifyWorklistRow.InsVerifyPlan=ToInsVerify(insVerifyWorklistItem.PlanInsVerify,insVerifyWorklistItem);
			}
			return verifyWorklistRow;
		}

		private static InsVerify ToInsVerify(ApiInsVerify apiInsVerify,InsVerifyWorklistItem insVerifyWorklistItem) {
			if((apiInsVerify.InsVerifyNum??0)<1 || !Enum.TryParse(apiInsVerify.VerifyType,out VerifyTypes verifyTypes) || !verifyTypes.In(VerifyTypes.InsuranceBenefit,VerifyTypes.PatientEnrollment)) {
				throw ApiRowValues.MakeInvalidAnswer(ApiOperations.ListInsVerifyWorklist.OperationId,"InsVerify");
			}
			long clinicNum=insVerifyWorklistItem.ClinicNum??0;
			string clinicAbbr=clinicNum==0 ? "" : Clinics.GetAbbr(clinicNum);
			return new InsVerify {
				InsVerifyNum=apiInsVerify.InsVerifyNum!.Value,
				DateLastVerified=apiInsVerify.DateLastVerified?.ToDateTime(TimeOnly.MinValue)??DateTime.MinValue,
				UserNum=apiInsVerify.UserNum??0,
				VerifyType=verifyTypes,
				FKey=apiInsVerify.FKey??0,
				DefNum=apiInsVerify.DefNum??0,
				DateLastAssigned=PracticeClock.FromApi(apiInsVerify.DateLastAssigned),
				Note=apiInsVerify.Note??"",
				DateTimeEntry=PracticeClock.FromApi(apiInsVerify.DateTimeEntry),
				HoursAvailableForVerification=(double)(apiInsVerify.HoursAvailableForVerification??0),
				SecDateTEdit=PracticeClock.FromApi(apiInsVerify.SecDateTEdit),
				PatNum=insVerifyWorklistItem.PatNum,
				PlanNum=insVerifyWorklistItem.PlanNum??0,
				PatPlanNum=insVerifyWorklistItem.PatPlanNum??0,
				ClinicName=clinicAbbr=="" ? "None" : clinicAbbr,
				PatientName=(insVerifyWorklistItem.LName??"")+", "+(string.IsNullOrEmpty(insVerifyWorklistItem.Preferred) ? "" : "'"+insVerifyWorklistItem.Preferred+"' ")+(insVerifyWorklistItem.FName??""),
				CarrierName=insVerifyWorklistItem.CarrierName??"",
				AppointmentDateTime=PracticeClock.FromApi(insVerifyWorklistItem.AptDateTime),
				AptNum=insVerifyWorklistItem.AptNum,
				ClinicNum=clinicNum,
				InsSubNum=insVerifyWorklistItem.InsSubNum??0,
				CarrierNum=insVerifyWorklistItem.CarrierNum??0,
			};
		}
	}
}
