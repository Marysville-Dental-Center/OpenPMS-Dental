// READS-S3 (docs/port-notes/READS-S3.md): a family in a scratch database that has something in every part of the Family module, and the same as facts for the stand-in of the API: the rows as they are stored,
// the rest worked out here. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using CodeBase;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using Crud=OpenPmsDentalBusiness.Crud;
using Carrier=OpenPmsDentalBusiness.Carrier;
using ClaimProc=OpenPmsDentalBusiness.ClaimProc;
using Employer=OpenPmsDentalBusiness.Employer;
using Interval=OpenPmsDentalBusiness.Interval;
using Patient=OpenPmsDentalBusiness.Patient;
using Recall=OpenPmsDentalBusiness.Recall;

namespace OpenPmsApi.Tests {
	internal sealed class FamilyDb {
		public const string FIELD="School";
		///<summary>Shown in the super family's list, and its definition is gone.</summary>
		public const string FIELD_GONE="Old field";
		public readonly DateTime DateHistory=new DateTime(2025,3,14);
		///<summary>The guarantor, head of the super family, with everything.</summary>
		public Patient Anna=null!;
		///<summary>A child of the family: guardians, no insurance.</summary>
		public Patient Ben=null!;
		///<summary>Of the family and merged into Anna.</summary>
		public Patient Merged=null!;
		///<summary>Of another family: subscriber, guardian, responsible party.</summary>
		public Patient Olga=null!;
		///<summary>Guarantor of another family of the super family.</summary>
		public Patient Dora=null!;
		public Patient Clone=null!;
		private long _provNum;

		///<summary>In the database that is connected now, whose lists are in memory.</summary>
		public static FamilyDb Fill() {
			FamilyDb familyDb=new FamilyDb();
			familyDb.FillAll();
			return familyDb;
		}

		private Patient Add(string fName,DateTime birthdate,Action<Patient>? action=null) {
			Patient patient=new Patient { LName="Sampleton",FName=fName,PatStatus=PatientStatus.Patient,PriProv=_provNum,Birthdate=birthdate,BillingType=Defs.GetDefsForCategory(DefCat.BillingTypes,true)[0].DefNum,
				ImageFolder="Sampleton"+fName };
			action?.Invoke(patient);
			patient.PatNum=Crud.PatientCrud.Insert(patient);
			if(patient.Guarantor==0) {
				patient.Guarantor=patient.PatNum;
			}
			Crud.PatientCrud.Update(patient);
			return patient;
		}

		private static void AddDisplayFields(DisplayFieldCategory displayFieldCategory,params string[] arrayMore) {
			List<DisplayField> listDisplayFields=DisplayFields.GetDefaultList(displayFieldCategory);
			listDisplayFields.AddRange(arrayMore.Select(x => new DisplayField { InternalName=x,Category=displayFieldCategory }));
			if(displayFieldCategory==DisplayFieldCategory.SuperFamilyGridCols) {
				listDisplayFields.AddRange(new[] { FIELD,FIELD_GONE }.Select(x => new DisplayField { InternalName="",Description=x,ColumnWidth=80,Category=displayFieldCategory }));
			}
			for(int i=0;i<listDisplayFields.Count;i++) {
				listDisplayFields[i].ItemOrder=i;
				Crud.DisplayFieldCrud.Insert(listDisplayFields[i]);
			}
		}

		private void AddInsurance(byte ordinal,long subscriber,string carrierName,string employerName) {
			Carrier carrier=new Carrier { CarrierName=carrierName,Phone="(555)555-0142" };
			carrier.CarrierNum=Crud.CarrierCrud.Insert(carrier);
			long employerNum=employerName=="" ? 0 : Crud.EmployerCrud.Insert(new Employer { EmpName=employerName });
			InsPlan insPlan=new InsPlan { CarrierNum=carrier.CarrierNum,EmployerNum=employerNum,GroupName="Example Group",GroupNum="G"+ordinal,PlanNote="Sample plan note" };
			insPlan.PlanNum=Crud.InsPlanCrud.Insert(insPlan);
			InsSub insSub=new InsSub { PlanNum=insPlan.PlanNum,Subscriber=subscriber,SubscriberID="SUB"+ordinal,DateEffective=new DateTime(2026,1,1),SubscNote="Sample note" };
			insSub.InsSubNum=Crud.InsSubCrud.Insert(insSub);
			Crud.PatPlanCrud.Insert(new PatPlan { PatNum=Anna.PatNum,Ordinal=ordinal,InsSubNum=insSub.InsSubNum,Relationship=subscriber==Anna.PatNum ? Relat.Self : Relat.Spouse });
			foreach((InsBenefitType insBenefitType,int percent,double amount) in new[] { (InsBenefitType.Limitations,-1,1500d),(InsBenefitType.Deductible,-1,50d),(InsBenefitType.CoInsurance,80,-1d) }) {
				Crud.BenefitCrud.Insert(new Benefit { PlanNum=insPlan.PlanNum,BenefitType=insBenefitType,Percent=percent,MonetaryAmt=amount,TimePeriod=BenefitTimePeriod.CalendarYear,
					CovCatNum=insBenefitType==InsBenefitType.CoInsurance ? CovCats.GetFirstOrDefault(x => x.EbenefitCat==EbenefitCategory.Restorative)?.CovCatNum??0 : 0,
					CoverageLevel=insBenefitType==InsBenefitType.CoInsurance ? BenefitCoverageLevel.None : BenefitCoverageLevel.Individual });
			}
		}

		private void FillAll() {
			Prefs.UpdateBoolNoCache(PrefName.EasyNoClinics,true);
			Prefs.UpdateBoolNoCache(PrefName.ShowFeatureSuperfamilies,true);
			Prefs.UpdateBoolNoCache(PrefName.ShowFeaturePatientClone,true);
			Prefs.UpdateBoolNoCache(PrefName.PatientSSNMasked,false);
			Prefs.UpdateBoolNoCache(PrefName.PatientDOBMasked,false);
			_provNum=Crud.ProviderCrud.Insert(new Provider { Abbr="DocS",LName="Sample",FName="Dana" });
			AddDisplayFields(DisplayFieldCategory.PatientInformation,"DischargeDate","ResponsParty","Guardians","Super Head");
			AddDisplayFields(DisplayFieldCategory.SuperFamilyGridCols);
			Crud.PatFieldDefCrud.Insert(new PatFieldDef { FieldName=FIELD,FieldType=PatFieldType.Text });
			long defNumSpecialty=Crud.DefCrud.Insert(new Def { Category=DefCat.ClinicSpecialty,ItemName="Ortho",ItemValue="" });
			OpenPmsDentalBusiness.DataCore.NonQ("UPDATE codegroup SET ShowInHistory=1,HistProcCode='D0120' WHERE GroupName='Exam'");
			long codeNum=Crud.ProcedureCodeCrud.Insert(new ProcedureCode { ProcCode="D0120",Descript="Example exam",AbbrDesc="Exam",ProcCat=Defs.GetDefsForCategory(DefCat.ProcCodeCats,true)[0].DefNum });
			Cache.Refresh(InvalidType.AllLocal);
			Anna=Add("Anna",new DateTime(1984,10,12),x => { x.SSN="123456789";x.HasSuperBilling=true;x.AddrNote="Sample address note"; });
			Olga=Add("Olga",new DateTime(1955,11,21),x => { x.LName="Fictional";x.Preferred="Ollie"; });
			Dora=Add("Dora",new DateTime(1970,12,10),x => { x.LName="Example";x.SuperFamily=Anna.PatNum; });
			Anna.SuperFamily=Anna.PatNum;
			Anna.ResponsParty=Olga.PatNum;
			Crud.PatientCrud.Update(Anna);
			Ben=Add("Ben",new DateTime(DateTime.Today.Year-9,10,11),x => { x.Guarantor=Anna.PatNum;x.SuperFamily=Anna.PatNum;x.Position=PatientPosition.Child; });
			Merged=Add("Anne",new DateTime(1984,10,12),x => { x.Guarantor=Anna.PatNum;x.SuperFamily=Anna.PatNum;x.PatStatus=PatientStatus.Archived; });
			Clone=Add("ANNA",new DateTime(1984,10,12),x => x.LName="SAMPLETON");
			foreach(PatientLink patientLink in new[] { new PatientLink { PatNumFrom=Merged.PatNum,PatNumTo=Anna.PatNum,LinkType=PatientLinkType.Merge },
				new PatientLink { PatNumFrom=Anna.PatNum,PatNumTo=Clone.PatNum,LinkType=PatientLinkType.Clone } })
			{
				Crud.PatientLinkCrud.Insert(patientLink);
			}
			Crud.DefLinkCrud.Insert(new DefLink { DefNum=defNumSpecialty,FKey=Clone.PatNum,LinkType=DefLinkType.Patient });
			AddInsurance(1,Olga.PatNum,"Fictional Dental","Example Works");
			AddInsurance(2,Anna.PatNum,"Sample Mutual","");
			Crud.InsPendingCrud.Insert(new InsPending { PatNum=Anna.PatNum,PatNumSubscriber=Olga.PatNum,Ordinal=3,CarrierName="Pending Dental",SubscriberID="P1",Relationship=Relat.Spouse });
			PatPlan patPlan=PatPlans.Refresh(Anna.PatNum)[0];
			Procedure procedure=new Procedure { PatNum=Anna.PatNum,CodeNum=codeNum,ProcStatus=ProcStat.EO,ProcDate=DateHistory,ProvNum=_provNum };
			procedure.ProcNum=Crud.ProcedureCrud.Insert(procedure);
			Crud.ClaimProcCrud.Insert(new ClaimProc { ProcNum=procedure.ProcNum,PatNum=Anna.PatNum,InsSubNum=patPlan.InsSubNum,PlanNum=InsSubs.GetOne(patPlan.InsSubNum).PlanNum,Status=ClaimProcStatus.InsHist,
				ProcDate=DateHistory,ProvNum=_provNum });
			Crud.RecallCrud.Insert(new Recall { PatNum=Anna.PatNum,RecallTypeNum=RecallTypes.GetFirstOrDefault(x => true)?.RecallTypeNum??1,DateDue=new DateTime(2027,1,11),DateDueCalc=new DateTime(2027,1,11),
				DatePrevious=new DateTime(2026,7,10),RecallInterval=new Interval(0,0,6,0),Note="Sample recall note",Priority=RecallPriority.ASAP });
			Crud.PatFieldCrud.Insert(new PatField { PatNum=Anna.PatNum,FieldName=FIELD,FieldValue="Sample school" });
			Crud.PatFieldCrud.Insert(new PatField { PatNum=Dora.PatNum,FieldName=FIELD_GONE,FieldValue="Sample old value" });
			long referralNum=Crud.ReferralCrud.Insert(new Referral { LName="Referrer",FName="Rae",IsDoctor=true });
			Crud.RefAttachCrud.Insert(new RefAttach { PatNum=Anna.PatNum,ReferralNum=referralNum,RefDate=new DateTime(2026,2,3),RefType=ReferralType.RefFrom,ItemOrder=1,Note="Sample" });
			Crud.GuardianCrud.Insert(new Guardian { PatNumChild=Ben.PatNum,PatNumGuardian=Anna.PatNum,Relationship=GuardianRelationship.Mother });
			Crud.GuardianCrud.Insert(new Guardian { PatNumChild=Ben.PatNum,PatNumGuardian=Olga.PatNum,Relationship=GuardianRelationship.Grandmother,IsGuardian=true });
			Crud.PatRestrictionCrud.Insert(new PatRestriction { PatNum=Anna.PatNum,PatRestrictType=PatRestrict.ApptSchedule });
			Crud.PayorTypeCrud.Insert(new PayorType { PatNum=Anna.PatNum,DateStart=new DateTime(2026,1,2),SopCode="5",Note="" });
			EhrPatients.Refresh(Anna.PatNum);
			OpenPmsDentalBusiness.DataCore.NonQ("UPDATE ehrpatient SET DischargeDate='2026-04-05' WHERE PatNum="+Anna.PatNum);
			Crud.PopupCrud.Insert(new Popup { PatNum=Anna.PatNum,Description="Sample pop-up",PopupLevel=EnumPopupLevel.Family,DateTimeEntry=new DateTime(2026,1,2) });
			PatientNotes.Refresh(Anna.PatNum,Anna.PatNum);
			Cache.Refresh(InvalidType.AllLocal);
		}

		///<summary>As the database has it now, while the program still reads it there.</summary>
		public FamilyFacts GetFacts(long patNum) {
			Patient patient=Patients.GetPat(patNum);
			FamilyFacts familyFacts=new FamilyFacts { PatNum=patNum,Members=Patients.GetFamily(patNum).ListPats.ToList(),PatientNote=PatientNotes.Refresh(patNum,patient.Guarantor) };
			familyFacts.Merged.Add(Merged.PatNum);
			familyFacts.DictSpecialties=Crud.DefLinkCrud.SelectMany("SELECT * FROM deflink WHERE LinkType="+(int)DefLinkType.Patient).ToDictionary(x => x.FKey,x => x.DefNum);
			foreach(PatPlan patPlan in PatPlans.Refresh(patNum)) {
				InsSub insSub=InsSubs.GetOne(patPlan.InsSubNum);
				InsPlan insPlan=InsPlans.GetPlan(insSub.PlanNum,null);
				familyFacts.Insurance.Add((patPlan,insSub,insPlan,Carriers.GetCarrier(insPlan.CarrierNum),insPlan.EmployerNum==0 ? null : Employers.GetEmployer(insPlan.EmployerNum)));
				familyFacts.Benefits.AddRange(Crud.BenefitCrud.SelectMany("SELECT * FROM benefit WHERE PlanNum="+insPlan.PlanNum));
			}
			if(patNum==Anna.PatNum && familyFacts.Insurance.Count>0) {
				//Each group that has the code and shows in the history; the exam has no quadrant
				familyFacts.InsHistory.AddRange(Crud.CodeGroupCrud.SelectMany("SELECT * FROM codegroup WHERE ShowInHistory=1 AND ProcCodes LIKE '%D0120%'").Select(x => new FamilyModuleInsHistoryItem {
					PatPlanNum=familyFacts.Insurance[0].patPlan.PatPlanNum,CodeGroupNum=x.CodeGroupNum,Quadrant="",Dates=new List<DateOnly> { DateOnly.FromDateTime(DateHistory) } }));
			}
			familyFacts.InsPendings=InsPendings.GetForPat(patNum);
			familyFacts.DiscountPlanSub=DiscountPlanSubs.GetSubForPat(patNum);
			familyFacts.DiscountPlan=familyFacts.DiscountPlanSub==null ? null : DiscountPlans.GetPlan(familyFacts.DiscountPlanSub.DiscountPlanNum);
			familyFacts.Recalls=Recalls.GetList(familyFacts.Members.Select(x => x.PatNum).ToList());
			familyFacts.PatFields=PatFields.Refresh(patNum).ToList();
			familyFacts.RefAttaches=RefAttaches.Refresh(patNum);
			familyFacts.Guardians=Guardians.Refresh(patNum);
			familyFacts.PatRestrictions=Crud.PatRestrictionCrud.SelectMany("SELECT * FROM patrestriction WHERE PatNum="+patNum);
			familyFacts.PayorType=PayorTypes.GetCurrentType(patNum);
			familyFacts.DateDischarge=EhrPatients.Refresh(patNum).DischargeDate;
			if(patient.SuperFamily!=0) {
				familyFacts.SuperFamilyMembers=Patients.GetBySuperFamily(patient.SuperFamily);
				familyFacts.PatFieldsSuperFamily=Crud.PatFieldCrud.SelectMany("SELECT * FROM patfield WHERE PatNum IN("+string.Join(",",familyFacts.SuperFamilyMembers.Select(x => x.PatNum))+")");
			}
			familyFacts.Clones=PatientLinks.GetPatientsLinked(patNum);
			familyFacts.PopUps=Popups.GetForPatient(patient);
			familyFacts.OtherPatients=new[] { Olga,Dora,Anna }.Where(x => familyFacts.Members.TrueForAll(y => y.PatNum!=x.PatNum)).Select(x => Patients.GetPat(x.PatNum)).ToList();
			return familyFacts;
		}

		///<summary>What the module asks the database for one patient; the drawing itself is the same both ways.</summary>
		public static void ReadDirect(long patNum) {
			FamilyModules.LoadData loadData=FamilyModules.GetLoadData(patNum,doCreateSecLog:true);
			Popups.GetForPatient(loadData.Pat);
			if(loadData.ListPatPlans.Count>0) {
				List<Procedure> listProcedures=Procedures.GetProcsByStatusForPat(patNum,new[] { ProcStat.EO,ProcStat.C });
				ClaimProcs.GetForProcs(listProcedures.Select(x => x.ProcNum).ToList());
			}
			InsPendings.GetForPat(patNum);
			EhrPatients.Refresh(patNum);
			PatientLinks.IsPatientAClone(patNum);
			foreach(InsSub insSub in loadData.ListInsSubs.Where(x => loadData.Fam.GetPatient(x.Subscriber)==null)) {
				Patients.GetLim(insSub.Subscriber);
			}
		}
	}
}
