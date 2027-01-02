// READS-G10: the Insurance Verification List with what stands beside it for each line (docs/port-notes/READS-INS.md, section 6).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.InsuranceSetup;
using DbInsPlan=OpenPmsDentalBusiness.InsPlan;
using DbInsSub=OpenPmsDentalBusiness.InsSub;
using DbInsVerify=OpenPmsDentalBusiness.InsVerify;
using DbPatient=OpenPmsDentalBusiness.Patient;
using FieldShown=OpenPmsDentalBusiness.PatientFieldShown;
using FieldViewPlace=OpenPmsDentalBusiness.Api.PatientsArea.PatientImports.FieldViewPlace;

namespace ApiTrialTests.Reads {
	public static class VerifyListReads {
		private static readonly List<long> _listAll=new List<long> { -1 };

		public static IEnumerable<ReadTrial> Get() {
			yield return new ReadTrial("Insurance Verification List") { Operations=new[] { ApiOperations.ListInsVerifyWorklist },Rights=new[] { EnumPermType.InsuranceVerification,EnumPermType.InsPlanVerifyList },Cases=GetCases };
			yield return new ReadTrial("InsVerifyHists.GetForInsVerify") { Operations=new[] { OpenPmsDentalBusiness.Api.Rows.ApiRowTables.Get<OpenPmsDentalBusiness.InsVerifyHist>().List! },Rights=new[] { EnumPermType.InsuranceVerification,EnumPermType.InsPlanVerifyList },
				Cases=x => x.User.ClinicIsRestricted ? Array.Empty<ReadCase>() : x.GetNums("SELECT InsVerifyNum FROM insverifyhist GROUP BY InsVerifyNum ORDER BY COUNT(*) DESC,InsVerifyNum LIMIT 5")
					.Select(y => new ReadCase("InsVerifyNum "+y,() => InsVerifyHists.GetForInsVerify(y)) { Rules=new ReadRules { ColumnsLeftOut=new[] { "SecurityHash" } } }) };//nothing checks it any more, and the API does not send it
		}

		///<summary>Each list of the window, over the days with the most appointments, and by each of its filters with a value that is there.</summary>
		private static IEnumerable<ReadCase> GetCases(ReadData readData) {
			DateTime dateToday=readData.Now.Date;
			DateTime dateFrom=readData.GetDates("SELECT DATE(AptDateTime) FROM appointment WHERE AptStatus IN (1,2) GROUP BY DATE(AptDateTime) ORDER BY COUNT(*) DESC,DATE(AptDateTime) DESC LIMIT 1").DefaultIfEmpty(dateToday).First();
			VerifyDays verifyDays=new VerifyDays(dateFrom,dateFrom.AddDays(20),30,90);
			VerifyDays verifyDaysMedicaid=new VerifyDays(dateFrom,dateFrom.AddDays(10),10,20);
			List<long> listClinicNumsAll=!PrefC.HasClinicsEnabled ? new List<long>() : readData.User.ClinicIsRestricted ? readData.GetClinicNums() : _listAll;
			ReadCase Make(string name,InsVerifyListType insVerifyListType=InsVerifyListType.Both,bool isPastDue=false,List<long>? listClinicNums=null,List<long>? listRegions=null,long defNum=0,long userNum=-1,List<long>? listCarrierNums=null) {
				listClinicNums=listClinicNums??listClinicNumsAll;
				listRegions=listRegions??_listAll;
				listCarrierNums=listCarrierNums??new List<long>();
				return new ReadCase(name,() => Show(GetDirect(dateToday,insVerifyListType,isPastDue,verifyDays,verifyDaysMedicaid,listClinicNums,listRegions,defNum,userNum,listCarrierNums)),
					() => Show(VerifyWorklists.Read(InsuranceLists.ReadNow(VerifyWorklists.Ask(insVerifyListType,isPastDue,verifyDays,verifyDaysMedicaid,listClinicNums,listRegions,defNum,userNum,listCarrierNums))))) {
					Rules=new ReadRules { Keys={ [ReadResult.NAME]="NumPat,NumPlan" },TablesWithoutOrder=new[] { ReadResult.NAME } } };//the window sorts them itself
			}
			yield return Make("all, from "+dateFrom.ToString("yyyy-MM-dd"));
			yield return Make("Standard",InsVerifyListType.Standard);
			yield return Make("Medicaid",InsVerifyListType.Medicaid);
			yield return Make("past due",isPastDue:true);
			yield return Make("unassigned",userNum:0);
			foreach(long userNum in readData.GetNums("SELECT UserNum FROM insverify WHERE UserNum!=0 GROUP BY UserNum ORDER BY COUNT(*) DESC,UserNum LIMIT 2")) {
				yield return Make("UserNum "+userNum,userNum:userNum);
			}
			foreach(long defNum in readData.GetNums("SELECT DefNum FROM insverify WHERE DefNum!=0 GROUP BY DefNum ORDER BY COUNT(*) DESC,DefNum LIMIT 2")) {
				yield return Make("DefNum "+defNum,defNum:defNum);
			}
			List<long> listCarrierNums=readData.GetNums("SELECT CarrierNum FROM insplan INNER JOIN inssub ON inssub.PlanNum=insplan.PlanNum GROUP BY CarrierNum ORDER BY COUNT(*) DESC,CarrierNum LIMIT 2");
			if(listCarrierNums.Count>0) {
				yield return Make("CarrierNums "+string.Join(",",listCarrierNums),listCarrierNums:listCarrierNums);
			}
			if(!PrefC.HasClinicsEnabled) {
				yield break;
			}
			yield return Make("no clinic",listClinicNums:new List<long> { 0 });
			List<long> listClinicNums=readData.GetClinicNums().FindAll(x => x!=0).Take(2).ToList();
			if(listClinicNums.Count>0) {
				yield return Make("ClinicNums 0,"+string.Join(",",listClinicNums),listClinicNums:listClinicNums.Prepend(0).ToList());
				yield return Make("ClinicNum "+listClinicNums[0],listClinicNums:listClinicNums.Take(1).ToList());
			}
			foreach(long region in readData.User.ClinicIsRestricted ? new List<long>() : readData.GetNums("SELECT Region FROM clinic WHERE Region!=0 GROUP BY Region ORDER BY COUNT(*) DESC,Region LIMIT 1")) {
				yield return Make("Region "+region,listRegions:new List<long> { region });
			}
		}

		///<summary>As the window asks the database.</summary>
		private static List<InsVerifyGridObject> GetDirect(DateTime dateToday,InsVerifyListType insVerifyListType,bool isPastDue,VerifyDays verifyDays,VerifyDays verifyDaysMedicaid,List<long> listClinicNums,
			List<long> listRegions,long defNum,long userNum,List<long> listCarrierNums)
		{
			(DateTime dateFrom,DateTime dateTo) GetDays(VerifyDays verifyDaysOf,PrefName prefName) => isPastDue ? (dateToday.AddDays(-PrefC.GetInt(prefName)),dateToday.AddDays(-1)) : (verifyDaysOf.DateFrom,verifyDaysOf.DateTo);
			(DateTime dateFrom,DateTime dateTo)=GetDays(verifyDays,PrefName.InsVerifyDaysFromPastDueAppt);
			(DateTime dateFromMedicaid,DateTime dateToMedicaid)=GetDays(verifyDaysMedicaid,PrefName.InsVerifyDaysFromPastDueApptMedicaid);
			return InsVerifies.GetVerifyGridList(dateFrom,dateTo,dateToday.AddDays(-verifyDays.PatientEnrollmentDays),dateToday.AddDays(-verifyDays.BenefitEligibilityDays),listClinicNums,listRegions,defNum,userNum,
				listCarrierNums,PrefC.GetBool(PrefName.InsVerifyExcludePatVerify),PrefC.GetBool(PrefName.ShowFeaturePatientClone) && PrefC.GetBool(PrefName.InsVerifyExcludePatientClones),dateFromMedicaid,dateToMedicaid,
				dateToday.AddDays(-verifyDaysMedicaid.PatientEnrollmentDays),dateToday.AddDays(-verifyDaysMedicaid.BenefitEligibilityDays),insVerifyListType);
		}

		private static DataTable Show(List<InsVerifyGridObject> listInsVerifyGridObjects) {
			DataTable table=new DataTable();
			foreach(string name in new[] { "NumPat","NumPlan","PatNum","PatPlanNum","PlanNum","AptNum","AptDateTime","Clinic","Patient","Carrier","IsMedicaid","VerifyPat","VerifyPlan","Subscriber","SubscriberID",
				"SubscriberBirthdate","SubscriberSSN","Birthdate","GroupName","GroupNum","PlanNote","Employer","CarrierPhone" }) {
				table.Columns.Add(name);
			}
			foreach(InsVerifyGridObject insVerifyGridObject in listInsVerifyGridObjects) {
				DbInsVerify insVerify=insVerifyGridObject.InsVerifyPat??insVerifyGridObject.InsVerifyPlan;
				table.Rows.Add(new object?[] { insVerifyGridObject.InsVerifyPat?.InsVerifyNum??0,insVerifyGridObject.InsVerifyPlan?.InsVerifyNum??0,insVerify.PatNum,insVerify.PatPlanNum,insVerify.PlanNum,insVerify.AptNum,
					insVerify.AppointmentDateTime,insVerify.ClinicName,insVerify.PatientName,insVerify.CarrierName,insVerifyGridObject.IsForMedicaidPlan,Show(insVerifyGridObject.InsVerifyPat),Show(insVerifyGridObject.InsVerifyPlan) }
					.Concat(insVerifyGridObject is VerifyWorklistRow verifyWorklistRow ? GetBeside(verifyWorklistRow) : GetBeside(insVerify)).ToArray());
			}
			return table;
		}

		private static string Show(DbInsVerify? insVerify) {
			return insVerify==null ? "" : string.Join("|",insVerify.VerifyType,insVerify.FKey,insVerify.UserNum,insVerify.DefNum,insVerify.Note,insVerify.DateLastVerified.ToString("yyyy-MM-dd"),
				insVerify.DateLastAssigned.ToString("yyyy-MM-dd HH:mm:ss"));
		}

		private static object?[] GetBeside(VerifyWorklistRow verifyWorklistRow) {
			InsVerifyWorklistItem insVerifyWorklistItem=verifyWorklistRow.Item;
			return new object?[] { verifyWorklistRow.SubscriberName,insVerifyWorklistItem.SubscriberID??"",verifyWorklistRow.SubscriberBirthdate.Text,verifyWorklistRow.SubscriberSSN.Text,verifyWorklistRow.Birthdate.Text,
				insVerifyWorklistItem.GroupName??"",insVerifyWorklistItem.GroupNum??"",insVerifyWorklistItem.PlanNote??"",insVerifyWorklistItem.EmpName??"",insVerifyWorklistItem.CarrierPhone??"" };
		}

		///<summary>As the window reads it when a line is chosen.</summary>
		private static object?[] GetBeside(DbInsVerify insVerify) {
			DbInsSub insSub=InsSubs.GetOne(PatPlans.GetByPatPlanNum(insVerify.PatPlanNum).InsSubNum);
			DbPatient? patientSubscriber=Patients.GetPat(insSub.Subscriber);
			DbInsPlan insPlan=InsPlans.GetPlan(insSub.PlanNum,null);
			return new object?[] { patientSubscriber?.GetNameFL()??"",insSub.SubscriberID,patientSubscriber==null ? "" : FieldShown.Birthdate(patientSubscriber.PatNum,patientSubscriber.Birthdate,FieldViewPlace.InsVerificationList).Text,
				patientSubscriber==null ? "" : FieldShown.Ssn(patientSubscriber.PatNum,patientSubscriber.SSN,FieldViewPlace.InsVerificationList).Text,
				FieldShown.Birthdate(insVerify.PatNum,Patients.GetPat(insVerify.PatNum).Birthdate,FieldViewPlace.InsVerificationList).Text,insPlan.GroupName,insPlan.GroupNum,insPlan.PlanNote,
				Employers.GetName(insPlan.EmployerNum),Carriers.GetCarrier(insPlan.CarrierNum).Phone };
		}
	}
}
