// The reports: a search text with an apostrophe, and the amounts and lists of the treatment reports. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;
using EhrLaboratories;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalGraph;
using OpenPmsDentalGraph.Cache;
using OpenPmsDentalGraph.Enumerations;
using UnitTestsCore;

namespace BPROCTests {
	[TestClass]
	public class ReportBugsDbTests {
		private static readonly DateTime DATE=new DateTime(2003,5,6);

		[TestInitialize]
		public void TestInitialize() {
			ProcDb.Begin();
			TreatPlanT.ClearTreatPlanTable();//the reports of presented treatment show every plan of the dates
		}

		private static string Unique(string text) {
			return text+Guid.NewGuid().ToString("N").Substring(0,8);
		}

		#region A search text with an apostrophe
		[TestMethod]
		public void PatientNotes_FindsATextWithAnApostrophe_AndPercentAndUnderscoreAsBefore() {
			string word=Unique("can't walk ");
			Patient patient=PatientT.CreatePatient(famFinUrgNote:"Note: "+word+" far");
			Assert.AreEqual(1,Reports.GetTable(FormSearchPatNotes.GetQuery(word)).Rows.Count);
			Assert.AreEqual(1,Reports.GetTable(FormSearchPatNotes.GetQuery(word.Replace("walk","%"))).Rows.Count);
			Assert.AreEqual(1,Reports.GetTable(FormSearchPatNotes.GetQuery(word.Replace("walk","w_lk"))).Rows.Count);
			Assert.AreEqual(0,Reports.GetTable(FormSearchPatNotes.GetQuery(word+"x")).Rows.Count);
		}

		[TestMethod]
		public void RawReports_FindANameWithAnApostrophe() {
			string lName=Unique("O'Test");
			PatientT.CreatePatient(lName:lName,fName:"Pat");
			ReferralT.CreateReferralWithoutRefAttach(0,lName:lName,fName:"Ref");
			foreach(int condition in new[] { 0,1 }) {//LIKE, =
				string queryPatients="";
				string queryReferrals="";
				WindowRig.Run(() => {
					using FormRpPatients formRpPatients=new FormRpPatients();
					queryPatients=AddFilter(formRpPatients,"TextBox","TextSQL","FROM patient ",lName,condition);
					using FormRpReferrals formRpReferrals=new FormRpReferrals();
					queryReferrals=AddFilter(formRpReferrals,"textBox","textSQL","FROM referral ",lName,condition);
				});
				Assert.AreEqual(1,Reports.GetTable(queryPatients).Rows.Count,queryPatients);
				Assert.AreEqual(1,Reports.GetTable(queryReferrals).Rows.Count,queryReferrals);
			}
		}

		///<summary>Adds the filter "LName" with the text as the user does, and gives the query the window made, for the column LName.</summary>
		private static string AddFilter(Form form,string fieldText,string fieldSql,string from,string text,int condition) {
			object dropListFilter=WindowRig.Get<object>(form,"DropListFilter");
			dropListFilter.GetType().GetProperty("SelectedItem")!.SetValue(dropListFilter,"LName");
			WindowRig.Call(form,"DropListFilter_SelectedIndexChanged");
			OpenPmsDental.UI.ListBox listConditions=WindowRig.Get<OpenPmsDental.UI.ListBox>(form,"listConditions");
			listConditions.SelectedIndex=condition==0 ? 0 : Enumerable.Range(0,listConditions.Items.Count).First(x => listConditions.Items.GetTextShowingAt(x)=="=");
			WindowRig.Get<Control>(form,fieldText).Text=text;
			WindowRig.Call(form,"butAddFilter_Click");
			string sql=WindowRig.Get<Control>(form,fieldSql).Text;
			return "SELECT LName "+sql.Substring(sql.IndexOf(from,StringComparison.Ordinal));
		}

		[TestMethod]
		public void InsuranceAging_FiltersByCarrierAndGroupWithAnApostrophe() {
			string name=Unique("Tester's ");
			InsPlan insPlan=InsPlanT.CreateInsPlan(CarrierT.CreateCarrier(name).CarrierNum,groupName:name);
			Patient patient=PatientT.CreatePatient();
			InsSub insSub=InsSubT.CreateInsSub(patient.PatNum,insPlan.PlanNum);
			Procedure procedure=ProcedureT.CreateProcedure(patient,"Z7411",ProcStat.C,"",100);
			ClaimProcT.CreateClaimProc(patient.PatNum,procedure.ProcNum,insPlan.PlanNum,insSub.InsSubNum,insPayEst:60);
			RpAgingParamObject rpAgingParamObject=new RpAgingParamObject { IsDetailedBreakdown=true,IsForInsAging=true,IsIncludeNeg=true,IsIncludeInsNoBal=true,IsWoAged=true,
				CarrierNameFilter=name,GroupNameFilter=name };
			Assert.AreEqual(1,RpInsAging.GetInsAgingTable(rpAgingParamObject).Rows.Count);
		}

		[TestMethod]
		public void PatientLists_FindAnAllergyAndAMedicationWithAnApostrophe() {
			string name=Unique("Baker's ");
			Patient patient=PatientT.CreatePatient(birthDate:DateTime.Today.AddYears(-40).AddDays(-10));
			AllergyT.CreateAllergy(patient.PatNum,AllergyDefT.CreateAllergyDef(name).AllergyDefNum);
			Medication medication=new Medication { MedName=name };
			medication.MedicationNum=Medications.Insert(medication);
			MedicationPats.Insert(new MedicationPat { PatNum=patient.PatNum,MedicationNum=medication.MedicationNum });
			DataTable table=EhrPatListElements.GetListOrderBy2014(new List<EhrPatListElement2014> {
				new EhrPatListElement2014 { Restriction=EhrRestrictionType.Allergy,CompareString=name },
				new EhrPatListElement2014 { Restriction=EhrRestrictionType.Medication,CompareString=name },
				new EhrPatListElement2014 { Restriction=EhrRestrictionType.Birthdate,CompareString="40",Operand=EhrOperand.Equals },
			});
			Assert.AreEqual(1,table.Rows.Count);
			Assert.AreEqual(patient.PatNum,PIn.Long(table.Rows[0]["PatNum"].ToString()));
		}

		///<summary>READS-EHR, part 7: without a birth date nobody has an age; the year 1 made such a patient about 2,000 years old.</summary>
		[TestMethod]
		public void PatientLists_WithoutABirthDate_AreOfNoAge() {
			string name=Unique("Sample medication ");
			Medication medication=new Medication { MedName=name };
			medication.MedicationNum=Medications.Insert(medication);
			foreach(Patient patient in new[] { PatientT.CreatePatient(birthDate:DateTime.Today.AddYears(-40).AddDays(-10)),PatientT.CreatePatient(birthDate:DateTime.MinValue) }) {
				MedicationPats.Insert(new MedicationPat { PatNum=patient.PatNum,MedicationNum=medication.MedicationNum });
			}
			Assert.AreEqual(1,EhrPatListElements.GetListOrderBy2014(new List<EhrPatListElement2014> { new EhrPatListElement2014 { Restriction=EhrRestrictionType.Medication,CompareString=name },
				new EhrPatListElement2014 { Restriction=EhrRestrictionType.Birthdate,CompareString="18",Operand=EhrOperand.GreaterThan } }).Rows.Count);
		}

		///<summary>READS-EHR, part 7: a medication of an electronic prescription without an entry in the practice's list was looked for with an entry of the number 0, which nobody has. One that has an entry goes by the entry's name alone.</summary>
		[TestMethod]
		public void PatientLists_AMedicationWithoutAnEntryInTheList_GoesByItsDescription() {
			string name=Unique("Sample medication ");
			Medication medication=new Medication { MedName=name };
			medication.MedicationNum=Medications.Insert(medication);
			Patient patient=PatientT.CreatePatient();
			void Add(long medicationNum,string descript) {
				long medicationPatNum=MedicationPats.Insert(new MedicationPat { PatNum=patient.PatNum,MedicationNum=medicationNum,MedDescript=descript });
				DataCore.NonQ("UPDATE medicationpat SET MedicationNum="+POut.Long(medicationNum)+",MedDescript='"+POut.String(descript)+"' WHERE MedicationPatNum="+POut.Long(medicationPatNum));
			}
			int Count(string text) => EhrPatListElements.GetListOrderBy2014(new List<EhrPatListElement2014> { new EhrPatListElement2014 { Restriction=EhrRestrictionType.Medication,CompareString=text } })
				.Select("PatNum="+patient.PatNum).Length;
			Add(medication.MedicationNum,name+" other words");
			Assert.AreEqual(1,Count(name.ToUpperInvariant()));
			Assert.AreEqual(0,Count(name+" other"),"It has an entry, and the entry's name is another.");
			Add(0,name+" 10 mg tablet");
			Assert.AreEqual(2,Count(name));
			Assert.AreEqual(1,Count(name+" 10 mg"));
			Add(999999999,name+" 20 mg tablet");//its entry is gone
			Assert.AreEqual(1,Count(name+" 20 mg"));
			Add(0,"");
			Assert.AreEqual(3,Count(""),"What has no name is found by nothing.");
		}

		///<summary>READS-EHR, part 7: both days belong to the range. The day of a lab result is a text, "20260621093000-0500", and was compared with "2026-06-21": then only the years counted, and none of the last year's results was found.</summary>
		[TestMethod]
		public void PatientLists_ARangeOfDays_HasItsFirstAndItsLastDay() {
			string code=Unique("L");
			Patient patient=PatientT.CreatePatient();
			void AddResult(string dateTime) {
				EhrLab ehrLab=new EhrLab { PatNum=patient.PatNum };
				OpenPmsDentalBusiness.Crud.EhrLabResultCrud.Insert(new EhrLabResult { EhrLabNum=OpenPmsDentalBusiness.Crud.EhrLabCrud.Insert(ehrLab),ObservationIdentifierID=code,ValueType=HL70125.ST,ObservationValueText="Sample",
					ObservationDateTime=dateTime });
			}
			foreach(string dateTime in new[] { "20260620235900-0500","20260621","20260621093000-0500","20260630235900-0500","20260701","2026","" }) {
				AddResult(dateTime);
			}
			string GetLabs(DateTime dateStart,DateTime dateEnd) => string.Join(" ",EhrPatListElements.GetListOrderBy2014(new List<EhrPatListElement2014> {
				new EhrPatListElement2014 { Restriction=EhrRestrictionType.LabResult,CompareString=code,LabValueType=HL70125.ST,StartDate=dateStart,EndDate=dateEnd } }).Rows.Cast<DataRow>().Select(x => x["ObservationDateTime"].ToString())
				.OrderBy(x => x,StringComparer.Ordinal));
			DateTime dateFirst=new DateTime(2026,6,21);
			DateTime dateLast=new DateTime(2026,6,30);
			Assert.AreEqual("20260621 20260621093000-0500 20260630235900-0500",GetLabs(dateFirst,dateLast));
			Assert.AreEqual("20260620235900-0500 20260621 20260621093000-0500 20260630235900-0500",GetLabs(DateTime.MinValue,dateLast));
			Assert.AreEqual("20260621 20260621093000-0500 20260630235900-0500 20260701",GetLabs(dateFirst,DateTime.MinValue));
			Assert.AreEqual(7,EhrPatListElements.GetListOrderBy2014(new List<EhrPatListElement2014> { new EhrPatListElement2014 { Restriction=EhrRestrictionType.LabResult,CompareString=code,LabValueType=HL70125.ST } }).Rows.Count,"Without a range each counts.");
			string name=Unique("Sample medication ");
			foreach(DateTime date in new[] { dateFirst.AddDays(-1),dateFirst,dateLast,dateLast.AddDays(1),DateTime.MinValue }) {
				MedicationPats.Insert(new MedicationPat { PatNum=patient.PatNum,MedDescript=name,DateStart=date });
			}
			Medication medication=new Medication { MedName=name };
			medication.MedicationNum=Medications.Insert(medication);
			DataCore.NonQ("UPDATE medicationpat SET MedicationNum="+POut.Long(medication.MedicationNum)+" WHERE PatNum="+POut.Long(patient.PatNum));
			int CountMedications(DateTime dateStart,DateTime dateEnd) => EhrPatListElements.GetListOrderBy2014(new List<EhrPatListElement2014> {
				new EhrPatListElement2014 { Restriction=EhrRestrictionType.Medication,CompareString=name,StartDate=dateStart,EndDate=dateEnd } }).Rows.Count;
			Assert.AreEqual(2,CountMedications(dateFirst,dateLast));
			Assert.AreEqual(3,CountMedications(DateTime.MinValue,dateLast),"One without a day is in no range.");
			Assert.AreEqual(5,CountMedications(DateTime.MinValue,DateTime.MinValue));
		}

		[TestMethod]
		public void LaserLabels_CarriersWithAnApostrophe_FromTheFirstToTheLastOne() {
			string name=Unique("Tester's ");
			CarrierT.CreateCarrier(name+"A","1 First St","Anytown");
			CarrierT.CreateCarrier(name+"B","2 Second St","Anytown");
			CarrierT.CreateCarrier(name+"C","Third Road","Anytown");
			CarrierT.CreateCarrier(name+"D","4 Fourth St","Anytown");
			Assert.AreEqual(1,Reports.GetTable(FormRpLaserLabels.GetQueryCarriers(name+"B2 Second St")).Rows.Count);
			CollectionAssert.AreEqual(new[] { name+"A",name+"B",name+"C" },
				Reports.GetTable(FormRpLaserLabels.GetQueryCarriers(name+"A1 First St",name+"CThird Road")).Select().Select(x => x["CarrierName"].ToString()).ToArray());
		}
		#endregion

		///<summary>The numbers were compared as text: clinic 100000 came before clinic 99000.</summary>
		[TestMethod]
		public void DailyProductionAndIncome_TheClinicsAreInTheOrderOfTheirNumbers() {
			int offset=Random.Shared.Next(900);
			List<Clinic> listClinics=new List<Clinic> { new Clinic { ClinicNum=0 } };
			Patient patient=PatientT.CreatePatient();
			foreach(long clinicNum in new[] { 100000L+offset,99000L+offset,0L }) {
				Clinic clinic=new Clinic { Description="Clinic "+clinicNum };
				if(clinicNum!=0) {
					clinic=ClinicT.CreateClinic("Clinic "+clinicNum);
					DataCore.NonQ("UPDATE clinic SET ClinicNum="+clinicNum+" WHERE ClinicNum="+POut.Long(clinic.ClinicNum));
					clinic.ClinicNum=clinicNum;
					listClinics.Insert(1,clinic);
				}
				Procedure procedure=ProcedureT.CreateProcedure(patient,"D2391",ProcStat.C,"",100,DATE.AddYears(-1));
				DataCore.NonQ("UPDATE procedurelog SET ClinicNum="+clinicNum+" WHERE ProcNum="+POut.Long(procedure.ProcNum));
			}
			Clinics.RefreshCache();
			DataTable table=RpProdInc.GetDailyData(DATE.AddYears(-1),DATE.AddYears(-1),new List<Provider>(),listClinics,true,false,true,true,true,PPOWriteoffDateCalc.ProcDate).Tables["DailyProd"]!;
			CollectionAssert.AreEqual(new[] { "Unassigned","Clinic "+(99000+offset),"Clinic "+(100000+offset) },table.Select().Select(x => x["Clinic"].ToString()).ToArray());
		}

		[TestMethod]
		public void IncompleteNotes_APromptWithASpaceInItsName_OfABrokenAppointment() {
			Patient patient=PatientT.CreatePatient();
			Procedure procedure=ProcedureT.CreateProcedure(patient,"D9986",ProcStat.C,"",0,DATE);
			ProcNoteT.CreateProcNote(patient.PatNum,procedure.ProcNum,note:"Called: [Prompt:\"Reason for Call\"]");
			Procedure procedureDone=ProcedureT.CreateProcedure(patient,"D9986",ProcStat.C,"",0,DATE);
			ProcNoteT.CreateProcNote(patient.PatNum,procedureDone.ProcNum,note:"Called: no answer");
			foreach(bool includeNoNotes in new[] { false,true }) {
				string query=RpProcNote.GetQuery(new List<long>(),new List<long>(),DATE,DATE,includeNoNotes,false,RpProcNote.ProcNoteGroupBy.Procedure,true,new string[0]);
				Assert.AreEqual(1,Reports.GetTable(query).Select("PatNum="+patient.PatNum).Length,"includeNoNotes "+includeNoNotes);
			}
		}

		[TestMethod]
		public void Prescriptions_OneWhoseProviderIsNotThere_IsShown() {
			string lName=Unique("Test");
			Patient patient=PatientT.CreatePatient(lName:lName);
			RxPats.Insert(new RxPat { PatNum=patient.PatNum,RxDate=DATE,Drug=lName+" drug",ProvNum=PrefC.GetLong(PrefName.PracticeDefaultProv) });
			RxPats.Insert(new RxPat { PatNum=patient.PatNum,RxDate=DATE.AddDays(1),Drug=lName+" drug",ProvNum=999999999 });
			foreach(DataTable table in new[] { RpPrescriptions.GetPrescriptionTable(true,lName),RpPrescriptions.GetPrescriptionTable(false,lName) }) {
				Assert.AreEqual(2,table.Rows.Count);
				Assert.AreNotEqual("",table.Rows[0]["abbr"].ToString());
				Assert.AreEqual("",table.Rows[1]["abbr"].ToString());
			}
		}

		[TestMethod]
		public void ProcedureCodes_ByCategory_InTheOrderOfDefinitions() {
			string code=Unique("Z").Substring(0,8);
			Def defLast=DefT.CreateDefinition(DefCat.ProcCodeCats,Unique("Last "));
			Def defFirst=DefT.CreateDefinition(DefCat.ProcCodeCats,Unique("First "));
			defLast.ItemOrder=9001;
			defFirst.ItemOrder=9000;
			Defs.Update(defLast);
			Defs.Update(defFirst);
			Defs.RefreshCache();
			ProcedureCodeT.CreateProcCode(code+"1",procCat:defLast.DefNum);
			ProcedureCodeT.CreateProcCode(code+"3",procCat:defFirst.DefNum);
			ProcedureCodeT.CreateProcCode(code+"2",procCat:defFirst.DefNum);
			long feeSchedNum=FeeSchedT.CreateFeeSched(FeeScheduleType.Normal,code);
			CollectionAssert.AreEqual(new[] { code+"2",code+"3",code+"1" },
				RpProcCodes.GetData(feeSchedNum,0,0,true,true).Select().Select(x => x["Code"].ToString()).Where(x => x.StartsWith(code)).ToArray());
		}

		#region Production and Income
		///<summary>Each amount three times on one day: with a provider, without one, and with one who is not in the database.</summary>
		[TestMethod]
		public void ProductionAndIncome_TheDayIsAsInTheMonth_AlsoWithoutAProvider() {
			DateTime date=new DateTime(2003,3,4);//no other test has rows on it
			Patient patient=PatientT.CreatePatient(lName:Unique("Test"));
			InsPlan insPlan=InsPlanT.CreateInsPlan(CarrierT.CreateCarrier(Unique("Carrier ")).CarrierNum);
			InsSub insSub=InsSubT.CreateInsSub(patient.PatNum,insPlan.PlanNum);
			long adjType=DefT.CreateDefinition(DefCat.AdjTypes,Unique("Adj "),"+").DefNum;
			long claimPaymentNum=ClaimPaymentT.CreateClaimPayment(date,456,"1","","","Carrier",date,0,0,0).ClaimPaymentNum;
			Provider provider=Providers.GetProv(PrefC.GetLong(PrefName.PracticeDefaultProv));
			long[] arrayProvNums=new[] { provider.ProvNum,0,999999999 };
			for(int i=0;i<arrayProvNums.Length;i++) {
				Procedure procedure=ProcedureT.CreateProcedure(patient,"Z7411",ProcStat.C,"",new double[] { 1000,200,30 }[i],date,doInsert:false);
				procedure.ProvNum=arrayProvNums[i];
				Procedures.Insert(procedure);
				AdjustmentT.MakeAdjustment(patient.PatNum,new double[] { 100,20,3 }[i],date,date,provNum:arrayProvNums[i],adjType:adjType);
				ClaimProc claimProc=ClaimProcT.CreateClaimProc(patient.PatNum,procedure.ProcNum,insPlan.PlanNum,insSub.InsSubNum,date,cps:ClaimProcStatus.Received,
					insPayAmt:new double[] { 400,50,6 }[i]);
				claimProc.ProvNum=arrayProvNums[i];
				claimProc.DateCP=date;
				claimProc.WriteOff=new double[] { 40,7,2 }[i];
				claimProc.ClaimPaymentNum=claimPaymentNum;
				ClaimProcs.Update(claimProc);
				ClaimSnapshots.Insert(new ClaimSnapshot { ProcNum=procedure.ProcNum,ClaimProcNum=claimProc.ClaimProcNum,ClaimType="P",Writeoff=new double[] { 30,8,4 }[i] });
			}
			DataCore.NonQ("UPDATE claimsnapshot SET DateTEntry="+POut.Date(date)+" WHERE ProcNum IN (SELECT ProcNum FROM procedurelog WHERE PatNum="+POut.Long(patient.PatNum)+")");
			List<Provider> listProviders=new List<Provider> { Providers.GetUnearnedProv(),provider };
			AssertDayAsInMonth(date,listProviders,true,null,"1230 123 456 0 -49 -42 -7");
			AssertDayAsInMonth(date,new List<Provider> { provider },false,null,"1000 100 400 0 -40 -30 -10");
			AssertDayAsInMonth(date,new List<Provider> { Providers.GetUnearnedProv() },false,null,"200 20 50 0 -7 -8 1");//"No Provider" in the window's list
			AssertDayAsInMonth(date,new List<Provider>(),true,null,"1230 123 456 0 -49 -42 -7");
			DataTable table=RpProdInc.GetProviderDataForClinics(date,date,new List<Provider>(),new List<Clinic>(),true,true,false,PPOWriteoffDateCalc.ProcDate).Tables["Total"];
			CollectionAssert.AreEqual(new[] { provider.Abbr,Providers.GetUnearnedProv().Abbr },table.Select().Select(x => x["Provider"].ToString()).ToArray());//a provider who is not in the list, then none
		}

		///<summary>Amounts of a claim that belong to no procedure, or to another clinic and provider than the procedure; a capitation claim; a preauthorization that is on
		///a check by mistake; and patients' payments whose splits have another date than the payment.</summary>
		[TestMethod]
		public void ProductionAndIncome_TheDayIsAsInTheMonth_EveryLineOfAClaim() {
			DateTime date=new DateTime(2003,2,3);//no other test has rows on it
			Patient patient=PatientT.CreatePatient(lName:Unique("Test"));
			Clinic clinic=ClinicT.CreateClinic(Unique("Clinic "));
			Provider provider=Providers.GetProv(ProviderT.CreateProvider(Unique("P")));
			InsPlan insPlan=InsPlanT.CreateInsPlan(CarrierT.CreateCarrier(Unique("Carrier ")).CarrierNum);
			InsSub insSub=InsSubT.CreateInsSub(patient.PatNum,insPlan.PlanNum);
			long claimPaymentNum=ClaimPaymentT.CreateClaimPayment(date,155,"1","","","Carrier",date,0,0,0).ClaimPaymentNum;
			Procedure procedure=ProcedureT.CreateProcedure(patient,"Z7411",ProcStat.C,"",500,date,provNum:PrefC.GetLong(PrefName.PracticeDefaultProv));
			void AddLine(long procNum,ClaimProcStatus claimProcStatus,double insPayAmt,double writeOff,double writeOffSnapshot) {
				ClaimProc claimProc=ClaimProcT.CreateClaimProc(patient.PatNum,procNum,insPlan.PlanNum,insSub.InsSubNum,date,cps:claimProcStatus,insPayAmt:insPayAmt);
				claimProc.ProvNum=provider.ProvNum;
				claimProc.ClinicNum=clinic.ClinicNum;
				claimProc.DateCP=date;
				claimProc.WriteOff=writeOff;
				claimProc.ClaimPaymentNum=claimPaymentNum;
				ClaimProcs.Update(claimProc);
				ClaimSnapshots.Insert(new ClaimSnapshot { ProcNum=procNum,ClaimProcNum=claimProc.ClaimProcNum,ClaimType="P",Writeoff=writeOffSnapshot });
				DataCore.NonQ("UPDATE claimsnapshot SET DateTEntry="+POut.Date(date)+" WHERE ClaimProcNum="+POut.Long(claimProc.ClaimProcNum));
			}
			AddLine(procedure.ProcNum,ClaimProcStatus.Received,60,12,10);
			AddLine(0,ClaimProcStatus.Received,25,5,4);//by total
			AddLine(procedure.ProcNum,ClaimProcStatus.CapClaim,70,0,0);
			AddLine(procedure.ProcNum,ClaimProcStatus.Preauth,900,0,0);
			void AddPayment(double amount,DateTime datePayment,DateTime dateSplit) {
				Payment payment=PaymentT.MakePayment(patient.PatNum,amount,datePayment,provNum:provider.ProvNum,clinicNum:clinic.ClinicNum);
				DataCore.NonQ("UPDATE paysplit SET DatePay="+POut.Date(dateSplit)+" WHERE PayNum="+POut.Long(payment.PayNum));
			}
			AddPayment(33,date.AddDays(1),date);
			AddPayment(1000,date,date.AddMonths(-1));
			AssertDayAsInMonth(date,new List<Provider> { provider },true,null,"500 0 155 33 -17 -14 -3");
			AssertDayAsInMonth(date,new List<Provider> { provider },false,clinic,"0 0 155 33 -17 -14 -3");
		}

		///<summary>The report of the day, of its month and of the year with that month only. Expected: production, adjustments, insurance income, patients' income, write-offs; and,
		///by "both", write-off estimates and their adjustments.</summary>
		private static void AssertDayAsInMonth(DateTime date,List<Provider> listProviders,bool hasAllProvs,Clinic? clinic,string expected) {
			DateTime dateFirst=new DateTime(date.Year,date.Month,1);
			DateTime dateLast=dateFirst.AddMonths(1).AddDays(-1);
			List<Clinic> listClinics=new List<Clinic>();
			if(clinic!=null) {
				listClinics.Add(clinic);
			}
			string[] arrayExpected=expected.Split(' ');
			foreach(PPOWriteoffDateCalc writeoffType in new[] { PPOWriteoffDateCalc.InsPayDate,PPOWriteoffDateCalc.ProcDate,PPOWriteoffDateCalc.ClaimPayDate }) {
				bool isBoth=writeoffType==PPOWriteoffDateCalc.ClaimPayDate;
				bool isInsPayDate=writeoffType==PPOWriteoffDateCalc.InsPayDate;
				string expectedNow=string.Join(" ",arrayExpected.Take(4).Concat(isBoth ? arrayExpected.Skip(5) : arrayExpected.Skip(4).Take(1)));
				string Get(DataSet dataSet,string table,string columnAdjustments) {
					string columns="Production,"+columnAdjustments+",Ins Income,Pt Income,"+(isBoth ? "Writeoff Est,Writeoff Adj" : "Writeoff");
					return string.Join(" ",columns.Split(',').Select(x => dataSet.Tables[table].Select().Sum(y => PIn.Double(y[x].ToString())).ToString("0.##")));
				}
				Assert.AreEqual(expectedNow,Get(RpProdInc.GetMonthlyData(dateFirst,dateLast,listProviders,listClinics,isInsPayDate,hasAllProvs,clinic==null,isBoth,false),
					"Total","Adjustments"),"month, "+writeoffType);
				Assert.AreEqual(expectedNow,Get(RpProdInc.GetAnnualData(dateFirst,dateLast,listProviders,listClinics,isInsPayDate,hasAllProvs,clinic==null,isBoth,false),
					"Total","Adjustments"),"year, "+writeoffType);
				Assert.AreEqual(expectedNow,Get(RpProdInc.GetDailyData(date,date,listProviders,listClinics,hasAllProvs,clinic==null,false,false,false,writeoffType),
					"DailyProd","Adjust"),"day, "+writeoffType);
				Assert.AreEqual(expectedNow,Get(RpProdInc.GetProviderDataForClinics(date,date,listProviders,listClinics,hasAllProvs,clinic==null,false,writeoffType),
					"Total","Adjustments"),"by provider, "+writeoffType);
			}
		}

		///<summary>An appointment in one clinic with a planned procedure of another: Production and Income, monthly, and Monthly Production Goal.</summary>
		[TestMethod]
		public void ProductionAndIncome_ScheduledProductionIsInTheClinicOfTheProcedure_LikeItsDiscount() {
			DateTime date=new DateTime(2003,11,12);//no other test has rows on it
			Patient patient=PatientT.CreatePatient(lName:Unique("Test"));
			Clinic clinicProcedure=ClinicT.CreateClinic(Unique("Procedure "));
			Clinic clinicAppointment=ClinicT.CreateClinic(Unique("Appointment "));
			Appointment appointment=AppointmentT.CreateAppointment(patient.PatNum,date.AddHours(9),0,0,clinicNum:clinicAppointment.ClinicNum);
			ProcedureT.CreateProcedure(patient,"Z7411",ProcStat.TP,"",100,date,aptNum:appointment.AptNum,discount:10,clinicNum:clinicProcedure.ClinicNum);
			List<Clinic> listClinicsBoth=new List<Clinic> { clinicProcedure,clinicAppointment };
			foreach(bool isGoal in new[] { false,true }) {
				string Get(List<Clinic> listClinics,bool hasAllClinics,string clinic) {
					DataSet dataSet=isGoal ? RpProdGoal.GetData(date,date,new List<Provider>(),listClinics,false,hasAllClinics,PPOWriteoffDateCalc.ProcDate)
						: RpProdInc.GetMonthlyData(date,date,new List<Provider>(),listClinics,false,true,hasAllClinics,false,false);
					DataRow[] arrayRows=dataSet.Tables["Clinic"].Select().Where(x => x["Clinic"].ToString()==clinic).ToArray();
					return string.Join(" ",(isGoal ? new[] { "Scheduled","Adjusts" } : new[] { "Sched","Adjustments" }).Select(x => arrayRows.Sum(y => PIn.Double(y[x].ToString())).ToString("0.##")));
				}
				string report=isGoal ? "Monthly Production Goal" : "Production and Income";
				Assert.AreEqual("100 -10",Get(listClinicsBoth,true,clinicProcedure.Description),report);
				Assert.AreEqual("0 0",Get(listClinicsBoth,true,clinicAppointment.Description),report);
				Assert.AreEqual("100 -10",Get(new List<Clinic> { clinicProcedure },false,clinicProcedure.Description),report);
			}
		}

		///<summary>One procedure with two completed capitation lines, and a claim with a line for it and an amount by total, received on the same day.</summary>
		[TestMethod]
		public void ProviderPayrollAndNetProduction_TheFeeOnce_AndTheWholeWriteOffByTotal() {
			DateTime date=new DateTime(2003,7,8);//no other test has rows on it
			Patient patient=PatientT.CreatePatient(lName:Unique("Test"));
			Provider provider=Providers.GetProv(PrefC.GetLong(PrefName.PracticeDefaultProv));
			Procedure procedure=ProcedureT.CreateProcedure(patient,"Z7411",ProcStat.C,"",100,date,provNum:provider.ProvNum);
			DataCore.NonQ("UPDATE procedurelog SET DateComplete="+POut.Date(date)+" WHERE ProcNum="+POut.Long(procedure.ProcNum));
			AddLine(patient,provider,procedure.ProcNum,ClaimProcStatus.CapComplete,0,date);
			AddLine(patient,provider,procedure.ProcNum,ClaimProcStatus.CapComplete,0,date);
			AddSnapshot(AddLine(patient,provider,procedure.ProcNum,ClaimProcStatus.Received,12,date),10,date);
			AddSnapshot(AddLine(patient,provider,0,ClaimProcStatus.Received,20,date),15,date);//by total
			AssertPayroll(date,date,provider,"100 -10 0 -22 68");
		}

		///<summary>A procedure on the claims of two insurances is one row: its fee once, the write-off estimates of both (owner, 2026-12-27). From snapshots, and today without them.</summary>
		[TestMethod]
		public void NetProductionDetail_AProcedureOnTwoClaims_IsOneRow() {
			DateTime date=new DateTime(2003,11,12);//no other test has rows on it
			Provider provider=ProviderWithName();
			Patient patient=PatientT.CreatePatient(lName:Unique("Test"));
			Procedure procedure=ProcedureT.CreateProcedure(patient,"Z7411",ProcStat.C,"",100,date,provNum:provider.ProvNum);
			DataCore.NonQ("UPDATE procedurelog SET DateComplete="+POut.Date(date)+" WHERE ProcNum="+POut.Long(procedure.ProcNum));
			AddSnapshot(AddLine(patient,provider,procedure.ProcNum,ClaimProcStatus.NotReceived,10,date),10,date);
			AddSnapshot(AddLine(patient,provider,procedure.ProcNum,ClaimProcStatus.NotReceived,5,date),5,date);
			AddSnapshot(AddLine(patient,provider,procedure.ProcNum,ClaimProcStatus.NotReceived,0,date),-1,date);//no estimate
			Assert.AreEqual("Procedure Completed 100 15 85",GetNetProductionRows(date,provider,true));
			Procedure procedureToday=ProcedureT.CreateProcedure(patient,"Z7411",ProcStat.C,"",100,DateTime.Today,provNum:provider.ProvNum);
			DataCore.NonQ("UPDATE procedurelog SET DateComplete="+POut.Date(DateTime.Today)+" WHERE ProcNum="+POut.Long(procedureToday.ProcNum));
			InsSub insSub=InsSubT.CreateInsSub(patient.PatNum,InsPlanT.CreateInsPlan(CarrierT.CreateCarrier(Unique("Test")).CarrierNum).PlanNum);
			PatPlanT.CreatePatPlan(1,patient.PatNum,insSub.InsSubNum);
			foreach(double writeOffEst in new double[] { 10,10,-1 }) {//the same amount on two claims of the first insurance counts twice
				ClaimProc claimProc=AddLine(patient,provider,procedureToday.ProcNum,ClaimProcStatus.NotReceived,0,DateTime.Today);
				DataCore.NonQ("UPDATE claimproc SET InsSubNum="+POut.Long(insSub.InsSubNum)+",WriteOffEst="+POut.Double(writeOffEst)+" WHERE ClaimProcNum="+POut.Long(claimProc.ClaimProcNum));
			}
			Assert.AreEqual("Procedure Completed 100 20 80",GetNetProductionRows(DateTime.Today,provider,false));
		}

		private static Provider ProviderWithName() {
			long provNum=ProviderT.CreateProvider(Unique("p"));
			Providers.RefreshCache();
			return Providers.GetProv(provNum);
		}

		private static string GetNetProductionRows(DateTime date,Provider provider,bool useSnapshotForToday) {
			return string.Join("; ",RpProdInc.GetNetProductionDetailDataSet(date,date,new List<Provider> { provider },new List<Clinic>(),false,useSnapshotForToday).Select()
				.Select(x => x["TranType"]+" "+string.Join(" ",new[] { "UCR","OrigEstWO","NPR" }.Select(y => PIn.Double(x[y].ToString()).ToString("0.##")))));
		}

		///<summary>The program writes one snapshot for a claim line. A second one, of a later day, changes nothing: the month of the first stays as it was reported, and estimate
		///and change together are the real write-off.</summary>
		[TestMethod]
		public void WriteOffEstimates_OnlyTheFirstSnapshotOfALineCounts() {
			DateTime dateFirst=new DateTime(2003,9,10);//no other test has rows in these months
			DateTime dateReceived=new DateTime(2003,10,11);
			Patient patient=PatientT.CreatePatient(lName:Unique("Test"));
			Provider provider=Providers.GetProv(PrefC.GetLong(PrefName.PracticeDefaultProv));
			Procedure procedure=ProcedureT.CreateProcedure(patient,"Z7411",ProcStat.C,"",100,dateFirst,provNum:provider.ProvNum);
			DataCore.NonQ("UPDATE procedurelog SET DateComplete="+POut.Date(dateFirst)+" WHERE ProcNum="+POut.Long(procedure.ProcNum));
			ClaimProc claimProc=AddLine(patient,provider,procedure.ProcNum,ClaimProcStatus.Received,40,dateReceived);
			AddSnapshot(claimProc,30,dateFirst);
			void AssertAll(string message) {
				Assert.AreEqual("-30 0",GetWriteOffs(dateFirst,provider),message+", the month of the estimate");
				Assert.AreEqual("0 -10",GetWriteOffs(dateReceived,provider),message+", the month of the payment");
				AssertPayroll(dateFirst,dateReceived,provider,"100 -30 0 -10 60");
			}
			AssertAll("one snapshot");
			ClaimSnapshot claimSnapshot=new ClaimSnapshot { ProcNum=procedure.ProcNum,ClaimProcNum=claimProc.ClaimProcNum,ClaimType="P",Writeoff=35 };
			Assert.AreEqual(0,ClaimSnapshots.Insert(claimSnapshot));//the program keeps the first
			Assert.AreEqual("1",DataCore.GetScalar("SELECT COUNT(*) FROM claimsnapshot WHERE ClaimProcNum="+POut.Long(claimProc.ClaimProcNum)));
			foreach(DateTime date in new[] { dateReceived,dateFirst }) {//on a later day, and at the same time with a higher number
				DataCore.NonQ("INSERT INTO claimsnapshot (ProcNum,ClaimType,Writeoff,InsPayEst,Fee,DateTEntry,ClaimProcNum,SnapshotTrigger) VALUES("+POut.Long(procedure.ProcNum)
					+",'P',35,0,100,"+POut.Date(date)+","+POut.Long(claimProc.ClaimProcNum)+",0)");
				AssertAll("another one of "+date.ToString("yyyy-MM-dd"));
			}
		}

		private static ClaimProc AddLine(Patient patient,Provider provider,long procNum,ClaimProcStatus claimProcStatus,double writeOff,DateTime dateReceived) {
			ClaimProc claimProc=ClaimProcT.CreateClaimProc(patient.PatNum,procNum,0,0,dateReceived,cps:claimProcStatus);
			claimProc.ProvNum=provider.ProvNum;
			claimProc.WriteOff=writeOff;
			claimProc.DateCP=dateReceived;
			ClaimProcs.Update(claimProc);
			if(claimProcStatus==ClaimProcStatus.Received) {
				DataCore.NonQ("UPDATE claimproc SET DateSuppReceived="+POut.Date(dateReceived)+" WHERE ClaimProcNum="+POut.Long(claimProc.ClaimProcNum));
			}
			return claimProc;
		}

		private static void AddSnapshot(ClaimProc claimProc,double writeOff,DateTime date) {
			Assert.AreNotEqual(0,ClaimSnapshots.Insert(new ClaimSnapshot { ProcNum=claimProc.ProcNum,ClaimProcNum=claimProc.ClaimProcNum,ClaimType="P",Writeoff=writeOff }));
			DataCore.NonQ("UPDATE claimsnapshot SET DateTEntry="+POut.Date(date)+" WHERE ClaimProcNum="+POut.Long(claimProc.ClaimProcNum));
		}

		///<summary>Production and Income with write-offs by "both", the month of the date: the estimates and their change. The day, the providers and the year agree.</summary>
		private static string GetWriteOffs(DateTime date,Provider provider) {
			DateTime dateFrom=new DateTime(date.Year,date.Month,1);
			DateTime dateTo=dateFrom.AddMonths(1).AddDays(-1);
			List<Provider> listProviders=new List<Provider> { provider };
			List<Clinic> listClinics=new List<Clinic>();
			string Get(DataTable table) {
				return string.Join(" ",new[] { "Writeoff Est","Writeoff Adj" }.Select(x => table.Select().Sum(y => PIn.Double(y[x].ToString())).ToString("0.##")));
			}
			string month=Get(RpProdInc.GetMonthlyData(dateFrom,dateTo,listProviders,listClinics,false,true,true,true,false).Tables["Total"]);
			Assert.AreEqual(month,Get(RpProdInc.GetAnnualData(dateFrom,dateTo,listProviders,listClinics,false,true,true,true,false).Tables["Total"]),"year");
			Assert.AreEqual(month,Get(RpProdInc.GetDailyData(dateFrom,dateTo,listProviders,listClinics,true,true,false,false,false,PPOWriteoffDateCalc.ClaimPayDate).Tables["DailyProd"]),"day");
			Assert.AreEqual(month,Get(RpProdInc.GetProviderDataForClinics(dateFrom,dateTo,listProviders,listClinics,true,true,false,PPOWriteoffDateCalc.ClaimPayDate).Tables["Total"]),"provider");
			return month;
		}

		///<summary>Provider Payroll, both ways, and Net Production Detail. Expected: production, estimated write-offs, adjustments, change in write-offs, net production.</summary>
		private static void AssertPayroll(DateTime dateFrom,DateTime dateTo,Provider provider,string expected) {
			List<Provider> listProviders=new List<Provider> { provider };
			foreach(bool isDetailed in new[] { false,true }) {
				DataRow[] arrayRows=RpProdInc.GetProviderPayrollDataForClinics(dateFrom,dateTo,listProviders,new List<Clinic>(),true,true,isDetailed).Tables[0].Select();
				Assert.AreEqual(expected,string.Join(" ",Enumerable.Range(2,5).Select(x => arrayRows.Sum(y => PIn.Double(y[x].ToString())).ToString("0.##"))),"detailed "+isDetailed);
			}
			DataTable table=RpProdInc.GetNetProductionDetailDataSet(dateFrom,dateTo,listProviders,new List<Clinic>(),true,false);
			double GetSum(string column) {
				return table.Select().Sum(x => PIn.Double(x[column].ToString()));
			}
			Assert.AreEqual(expected,string.Join(" ",new[] { GetSum("UCR"),0-GetSum("OrigEstWO"),GetSum("Adjustment"),GetSum("EstVsActualWO"),GetSum("NPR") }.Select(x => x.ToString("0.##"))));
		}

		[TestMethod]
		public void DashboardIncome_CountsTheLinesOfACheck_AsProductionAndIncome() {
			DateTime date=new DateTime(2003,8,9);//no other test has rows on it
			Patient patient=PatientT.CreatePatient(lName:Unique("Test"));
			long claimPaymentNum=ClaimPaymentT.CreateClaimPayment(date,60,"1","","","Carrier",date,0,0,0).ClaimPaymentNum;
			ClaimProcStatus[] arrayStatuses=new[] { ClaimProcStatus.Received,ClaimProcStatus.Supplemental,ClaimProcStatus.CapClaim,ClaimProcStatus.Preauth };
			for(int i=0;i<arrayStatuses.Length;i++) {
				ClaimProc claimProc=ClaimProcT.CreateClaimProc(patient.PatNum,0,0,0,date,cps:arrayStatuses[i],insPayAmt:new double[] { 10,20,30,900 }[i]);
				claimProc.DateCP=date;
				claimProc.ClaimPaymentNum=claimPaymentNum;
				ClaimProcs.Update(claimProc);
			}
			DashboardFilter dashboardFilter=new DashboardFilter { DateFrom=date,DateTo=date,UseDateFilter=true };
			Assert.AreEqual(60d,GetGraphRows(new DashboardCacheClaimPayment(),dashboardFilter).Sum(x => PIn.Double(x["GrossIncome"].ToString())));
		}
		#endregion

		#region Presented treatment
		[TestMethod]
		public void TwoPlansOfOneDate_FirstIsTheOlderOne_AndLastTheNewerOne() {
			Patient patient=PatientT.CreatePatient();
			Userod userodFirst=UserodT.CreateUser();
			Userod userodLast=UserodT.CreateUser();
			Procedure procedure=CreatePresented(patient,userodFirst.UserNum,100);
			TreatPlan treatPlan=TreatPlanT.CreateTreatPlan(patient.PatNum,"Saved",new List<Procedure> { procedure },TreatPlanStatus.Saved);
			treatPlan.DateTP=DATE;
			treatPlan.UserNumPresenter=userodLast.UserNum;
			TreatPlans.Update(treatPlan);
			foreach(bool isFirst in new[] { true,false }) {
				string presenter=isFirst ? userodFirst.UserName : userodLast.UserName;
				Assert.AreEqual(presenter,RpPresentedTreatmentProduction.GetPresentedTreatmentProductionTable(DATE,DATE,new List<long>(),true,false,true,isFirst,true,
					new List<long>(),true).Rows[0]["Presenter"],"production, first "+isFirst);
				Assert.AreEqual(presenter,RpTreatPlanPresentationStatistics.GetTreatPlanPresentationStatistics(DATE,DATE,isFirst,true,false,true,true,true,new List<long>(),
					new List<long>()).Rows[0]["Presenter"],"statistics, first "+isFirst);
			}
		}

		///<summary>A completed procedure on a saved plan that the user presented, both on DATE.</summary>
		private static Procedure CreatePresented(Patient patient,long userNum,double fee) {
			Procedure procedure=ProcedureT.CreateProcedure(patient,"Z7411",ProcStat.C,"",fee,DATE);
			TreatPlan treatPlan=TreatPlanT.CreateTreatPlan(patient.PatNum,"Saved",new List<Procedure> { procedure },TreatPlanStatus.Saved);
			treatPlan.DateTP=DATE;
			treatPlan.UserNumPresenter=userNum;
			TreatPlans.Update(treatPlan);
			return procedure;
		}

		[TestMethod]
		public void PresentationStatistics_Net_TakesTheWriteOffOfACapitationProcedureOffOnce() {
			Patient patient=PatientT.CreatePatient();
			Userod userod=UserodT.CreateUser();
			Procedure procedure=CreatePresented(patient,userod.UserNum,100);
			ClaimProc claimProc=ClaimProcT.CreateClaimProc(patient.PatNum,procedure.ProcNum,0,0,DATE,cps:ClaimProcStatus.CapComplete);
			claimProc.WriteOff=30;
			ClaimProcs.Update(claimProc);
			Procedure procedureOther=CreatePresented(patient,userod.UserNum,50);
			claimProc=ClaimProcT.CreateClaimProc(patient.PatNum,procedureOther.ProcNum,0,0,DATE,cps:ClaimProcStatus.Received);
			claimProc.WriteOff=20;
			ClaimProcs.Update(claimProc);
			DataRow Get(bool isGross) {
				return RpTreatPlanPresentationStatistics.GetTreatPlanPresentationStatistics(DATE,DATE,true,true,false,true,isGross,false,new List<long> { userod.UserNum },new List<long>()).Rows[0];
			}
			Assert.AreEqual(120d,Get(true)["GrossCompAmt"]);//100-30+50
			Assert.AreEqual(100d,Get(false)["NetCompAmt"]);//and the 20
			Assert.AreEqual(100d,Get(false)["NetTpAmt"]);
		}

		[TestMethod]
		public void PresentedTreatmentProduction_AllUsers_HasHiddenUsersAndPlansWithoutAUser() {
			Patient patient=PatientT.CreatePatient();
			Userod userodShown=UserodT.CreateUser();
			Userod userodHidden=UserodT.CreateUser(userGroupNumbers:new List<long> { UserGroupT.CreateUserGroup(Unique("Presenters ")) },isHidden:true);//no administrator, who cannot be hidden
			CreatePresented(patient,userodShown.UserNum,100);
			CreatePresented(patient,userodHidden.UserNum,40);
			CreatePresented(patient,0,7);
			Procedure procedurePlanGone=CreatePresented(patient,userodShown.UserNum,9);//its plan is not in the database: not presented, and no error
			DataCore.NonQ("DELETE FROM treatplan WHERE TreatPlanNum IN (SELECT TreatPlanNum FROM proctp WHERE ProcNumOrig="+POut.Long(procedurePlanGone.ProcNum)+")");
			double GetTotal(bool hasAllUsers,bool isDetailed) {
				return RpPresentedTreatmentProduction.GetPresentedTreatmentProductionTable(DATE,DATE,new List<long>(),true,false,true,true,hasAllUsers,
					new List<long> { userodShown.UserNum },isDetailed).Select().Sum(x => (double)x["NetProduction"]);
			}
			foreach(bool isDetailed in new[] { false,true }) {
				Assert.AreEqual(147d,GetTotal(true,isDetailed),"detailed "+isDetailed);
				Assert.AreEqual(100d,GetTotal(false,isDetailed),"detailed "+isDetailed);
			}
		}
		#endregion

		///<summary>The helper of the tests ends when a user is refused under every name.</summary>
		[TestMethod]
		public void CreateUser_AHiddenAdministrator_IsRefused_AndTheHelperEnds() {
			Exception ex=Assert.ThrowsExactly<Exception>(() => UserodT.CreateUser(isHidden:true));//without a group it is the administrators'
			StringAssert.Contains(ex.Message,"Admins cannot be hidden.");
		}

		#region Treatment Finder
		[TestMethod]
		public void TreatmentFinder_TheFamilysAmounts_CountEverybodyOfIt() {
			InsPlan insPlan=InsPlanT.CreateInsPlan(CarrierT.CreateCarrier(Unique("Carrier ")).CarrierNum);
			BenefitT.CreateAnnualMaxFamily(insPlan.PlanNum,2000);
			BenefitT.CreateAnnualMax(insPlan.PlanNum,1000);
			Patient patient=PatientT.CreatePatient();
			Patient patientChild=PatientT.CreatePatient(guarantor:patient.PatNum);
			InsSub insSub=InsSubT.CreateInsSub(patient.PatNum,insPlan.PlanNum);
			PatPlanT.CreatePatPlan(1,patient.PatNum,insSub.InsSubNum);
			PatPlanT.CreatePatPlan(1,patientChild.PatNum,insSub.InsSubNum);
			Procedure procedure=ProcedureT.CreateProcedure(patient,"Z7411",ProcStat.TP,"",100,baseUnits:1);//only the first patient has treatment planned
			ClaimProcT.CreateClaimProc(patient.PatNum,0,insPlan.PlanNum,insSub.InsSubNum,cps:ClaimProcStatus.Received,insPayAmt:200);
			ClaimProcT.CreateClaimProc(patientChild.PatNum,0,insPlan.PlanNum,insSub.InsSubNum,cps:ClaimProcStatus.Received,insPayAmt:500);
			ClaimProcT.CreateClaimProc(patientChild.PatNum,0,insPlan.PlanNum,insSub.InsSubNum,cps:ClaimProcStatus.NotReceived,insPayEst:300);
			foreach(bool isProcsGeneral in new[] { true,false }) {
				DataTable table=RpTreatmentFinder.GetTreatmentFinderList(true,true,0,DateTime.MinValue,DateTime.MinValue,0,new List<long> { 0 },new List<long> { 0 },"","",new List<long>(),
					isProcsGeneral,false);
				DataRow row=table.Select("PatNum='"+patient.PatNum+"'").Single();
				Assert.AreEqual(0,table.Select("PatNum='"+patientChild.PatNum+"'").Length);
				Assert.AreEqual(700d,PIn.Double(row["amountUsedFam"].ToString()));
				Assert.AreEqual(300d,PIn.Double(row["amountPendingFam"].ToString()));
				Assert.AreEqual(1000d,PIn.Double(row["amountRemainingFam"].ToString()));
				Assert.AreEqual(200d,PIn.Double(row["amountUsedInd"].ToString()));
				Assert.AreEqual(0d,PIn.Double(row["amountPendingInd"].ToString()));
			}
		}

		[TestMethod]
		[DataRow(true,false,"1000.00/800.00 /")]
		[DataRow(false,true,"/ 2000.00/1800.00")]
		[DataRow(true,true,"1000.00/800.00 2000.00/1800.00")]
		[DataRow(false,false,"/ /")]
		public void TreatmentFinder_AMaximumThatIsNotEntered_IsEmpty(bool hasIndividual,bool hasFamily,string expected) {
			InsPlan insPlan=InsPlanT.CreateInsPlan(CarrierT.CreateCarrier(Unique("Carrier ")).CarrierNum);
			if(hasIndividual) {
				BenefitT.CreateAnnualMax(insPlan.PlanNum,1000);
			}
			if(hasFamily) {
				BenefitT.CreateAnnualMaxFamily(insPlan.PlanNum,2000);
			}
			Patient patient=PatientT.CreatePatient();
			InsSub insSub=InsSubT.CreateInsSub(patient.PatNum,insPlan.PlanNum);
			PatPlanT.CreatePatPlan(1,patient.PatNum,insSub.InsSubNum);
			ProcedureT.CreateProcedure(patient,"Z7411",ProcStat.TP,"",100,baseUnits:1);
			ClaimProcT.CreateClaimProc(patient.PatNum,0,insPlan.PlanNum,insSub.InsSubNum,cps:ClaimProcStatus.Received,insPayAmt:200);
			DataRow row=RpTreatmentFinder.GetTreatmentFinderList(true,true,0,DateTime.MinValue,DateTime.MinValue,0,new List<long> { 0 },new List<long> { 0 },"","",new List<long>(),true,false)
				.Select("PatNum='"+patient.PatNum+"'").Single();
			Assert.AreEqual(expected,(row["annualMaxInd"]+"/"+row["amountRemainingInd"]+" "+row["annualMaxFam"]+"/"+row["amountRemainingFam"]).Replace(",",""));
		}

		///<summary>400 paid for crowns, as in the estimate. A person's limit for crowns keeps them out of the person's maximum. The family's maximum has them, whatever limit they have, and a family limit doesn't keep them out of the person's.</summary>
		[TestMethod]
		[DataRow(BenefitCoverageLevel.Family,"400 400")]
		[DataRow(BenefitCoverageLevel.Individual,"0 400")]
		public void TreatmentFinder_ALimitOfItsOwn_IsOfTheFamilyOrOfThePerson(BenefitCoverageLevel benefitCoverageLevel,string expected) {
			InsPlan insPlan=InsPlanT.CreateInsPlan(CarrierT.CreateCarrier(Unique("Carrier ")).CarrierNum);
			BenefitT.CreateAnnualMax(insPlan.PlanNum,1000);
			BenefitT.CreateAnnualMaxFamily(insPlan.PlanNum,3000);
			Benefits.Insert(new Benefit { PlanNum=insPlan.PlanNum,BenefitType=InsBenefitType.Limitations,CoverageLevel=benefitCoverageLevel,MonetaryAmt=2000,TimePeriod=BenefitTimePeriod.CalendarYear,
				CovCatNum=CovCats.GetForEbenCat(EbenefitCategory.Crowns).CovCatNum });
			Patient patient=PatientT.CreatePatient();
			InsSub insSub=InsSubT.CreateInsSub(patient.PatNum,insPlan.PlanNum);
			PatPlanT.CreatePatPlan(1,patient.PatNum,insSub.InsSubNum);
			ProcedureT.CreateProcedure(patient,"D2140",ProcStat.TP,"5",100);
			Procedure procedure=ProcedureT.CreateProcedure(patient,"D2740",ProcStat.C,"3",900,DateTime.Today);
			ClaimProcT.CreateClaimProc(patient.PatNum,procedure.ProcNum,insPlan.PlanNum,insSub.InsSubNum,DateTime.Today,cps:ClaimProcStatus.Received,insPayAmt:400);
			DataRow row=RpTreatmentFinder.GetTreatmentFinderList(true,true,0,DateTime.MinValue,DateTime.MinValue,0,new List<long> { 0 },new List<long> { 0 },"","",new List<long>(),false,false)
				.Select("PatNum='"+patient.PatNum+"'").Single();
			Assert.AreEqual(expected,PIn.Double(row["amountUsedInd"].ToString())+" "+PIn.Double(row["amountUsedFam"].ToString()));
		}

		///<summary>400 paid for orthodontics. A limit of its own, the family's or the person's, keeps it out of both sums; without one it is out of what the category General is for, as in the estimate: the family's
		///maximum always, the person's when it stands on that category.</summary>
		[TestMethod]
		[DataRow(false,null,"400 0")]
		[DataRow(true,null,"0 0")]
		[DataRow(false,BenefitCoverageLevel.Individual,"0 0")]
		[DataRow(true,BenefitCoverageLevel.Individual,"0 0")]
		[DataRow(false,BenefitCoverageLevel.Family,"0 0")]
		public void TreatmentFinder_Orthodontics_GoesByTheEstimate(bool isOnGeneral,BenefitCoverageLevel? benefitCoverageLevelOrtho,string expected) {
			InsPlan insPlan=InsPlanT.CreateInsPlan(CarrierT.CreateCarrier(Unique("Carrier ")).CarrierNum);
			void AddLimit(BenefitCoverageLevel benefitCoverageLevel,double amount,BenefitTimePeriod benefitTimePeriod,long covCatNum) {
				Benefits.Insert(new Benefit { PlanNum=insPlan.PlanNum,BenefitType=InsBenefitType.Limitations,CoverageLevel=benefitCoverageLevel,MonetaryAmt=amount,TimePeriod=benefitTimePeriod,CovCatNum=covCatNum });
			}
			long covCatNumMax=isOnGeneral ? CovCats.GetForEbenCat(EbenefitCategory.General).CovCatNum : 0;
			AddLimit(BenefitCoverageLevel.Individual,1000,BenefitTimePeriod.CalendarYear,covCatNumMax);
			AddLimit(BenefitCoverageLevel.Family,3000,BenefitTimePeriod.CalendarYear,covCatNumMax);
			if(benefitCoverageLevelOrtho!=null) {
				AddLimit(benefitCoverageLevelOrtho.Value,2000,BenefitTimePeriod.Lifetime,CovCats.GetForEbenCat(EbenefitCategory.Orthodontics).CovCatNum);
			}
			Patient patient=PatientT.CreatePatient();
			InsSub insSub=InsSubT.CreateInsSub(patient.PatNum,insPlan.PlanNum);
			PatPlanT.CreatePatPlan(1,patient.PatNum,insSub.InsSubNum);
			ProcedureT.CreateProcedure(patient,"D2140",ProcStat.TP,"5",100);
			Procedure procedure=ProcedureT.CreateProcedure(patient,"D8080",ProcStat.C,"",900,DateTime.Today);
			ClaimProcT.CreateClaimProc(patient.PatNum,procedure.ProcNum,insPlan.PlanNum,insSub.InsSubNum,DateTime.Today,cps:ClaimProcStatus.Received,insPayAmt:400);
			DataRow row=RpTreatmentFinder.GetTreatmentFinderList(true,true,0,DateTime.MinValue,DateTime.MinValue,0,new List<long> { 0 },new List<long> { 0 },"","",new List<long>(),false,false)
				.Select("PatNum='"+patient.PatNum+"'").Single();
			Assert.AreEqual(expected,PIn.Double(row["amountUsedInd"].ToString())+" "+PIn.Double(row["amountUsedFam"].ToString()));
		}

		///<summary>The maximum of the plan may stand without a category or on the one that is General. A limit for a code, for a code group, for a category or for life is one of its own.</summary>
		[TestMethod]
		public void TreatmentFinder_MaximumUsedAndPending_AreThoseOfTheTreatmentPlan() {
			CovCat covCatGeneral=CovCats.GetForEbenCat(EbenefitCategory.General);
			Assert.IsNotNull(covCatGeneral);
			long codeNumOwn=ProcedureCodeT.CreateProcCode("Z7431").CodeNum;
			long codeNumLife=ProcedureCodeT.CreateProcCode("Z7432").CodeNum;
			ProcedureCodeT.CreateProcCode("Z7433");
			long codeGroupNum=CodeGroupT.Upsert("Test Group Z7433","Z7433").CodeGroupNum;
			foreach(bool isOnGeneral in new[] { true,false }) {
				InsPlan insPlan=InsPlanT.CreateInsPlan(CarrierT.CreateCarrier(Unique("Carrier ")).CarrierNum);
				void AddLimit(double amount,BenefitTimePeriod benefitTimePeriod,long codeNum=0,long covCatNum=0,long patPlanNum=0,long codeGroupNum=0) {
					Benefits.Insert(new Benefit { PlanNum=patPlanNum==0 ? insPlan.PlanNum : 0,PatPlanNum=patPlanNum,BenefitType=InsBenefitType.Limitations,CoverageLevel=BenefitCoverageLevel.Individual,
						MonetaryAmt=amount,TimePeriod=benefitTimePeriod,CodeNum=codeNum,CovCatNum=covCatNum,CodeGroupNum=codeGroupNum });
				}
				AddLimit(1500,BenefitTimePeriod.CalendarYear,covCatNum:isOnGeneral ? covCatGeneral.CovCatNum : 0);
				AddLimit(5000,BenefitTimePeriod.Lifetime,covCatNum:covCatGeneral.CovCatNum);//no annual maximum
				AddLimit(2000,BenefitTimePeriod.CalendarYear,codeNum:codeNumOwn);
				AddLimit(3000,BenefitTimePeriod.Lifetime,codeNum:codeNumLife);
				AddLimit(700,BenefitTimePeriod.CalendarYear,codeGroupNum:codeGroupNum);//smaller than the plan's
				Patient patient=PatientT.CreatePatient();
				InsSub insSub=InsSubT.CreateInsSub(patient.PatNum,insPlan.PlanNum);
				PatPlan patPlan=PatPlanT.CreatePatPlan(1,patient.PatNum,insSub.InsSubNum);
				ProcedureT.CreateProcedure(patient,"D2140",ProcStat.TP,"5",100);
				void AddClaimProc(string procCode,double insPayAmt,double insPayEst) {
					Procedure procedure=ProcedureT.CreateProcedure(patient,procCode,ProcStat.C,"",500,DateTime.Today);
					ClaimProcT.CreateClaimProc(patient.PatNum,procedure.ProcNum,insPlan.PlanNum,insSub.InsSubNum,DateTime.Today,
						cps:insPayAmt==0 ? ClaimProcStatus.NotReceived : ClaimProcStatus.Received,insPayAmt:insPayAmt,insPayEst:insPayEst);
				}
				AddClaimProc("D2140",200,0);
				AddClaimProc("D0120",0,50);
				AddClaimProc("Z7431",70,0);
				AddClaimProc("Z7432",90,0);
				AddClaimProc("Z7433",30,0);
				void AssertAsInTreatmentPlan(string expected) {
					List<InsPlan> listInsPlans=new List<InsPlan> { insPlan };
					List<InsSub> listInsSubs=new List<InsSub> { insSub };
					List<PatPlan> listPatPlans=new List<PatPlan> { patPlan };
					List<Benefit> listBenefits=Benefits.Refresh(listPatPlans,listInsSubs);
					List<ClaimProcHist> listHist=ClaimProcs.GetHistList(patient.PatNum,listBenefits,listPatPlans,listInsPlans,DateTime.Today,listInsSubs);
					string treatmentPlan=Benefits.GetAnnualMaxDisplay(listBenefits,insPlan.PlanNum,patPlan.PatPlanNum,false)
						+" "+InsPlans.GetInsUsedDisplay(listHist,DateTime.Today,insPlan.PlanNum,patPlan.PatPlanNum,-1,listInsPlans,listBenefits,patient.PatNum,insSub.InsSubNum)
						+" "+InsPlans.GetPendingDisplay(listHist,DateTime.Today,insPlan,patPlan.PatPlanNum,-1,patient.PatNum,insSub.InsSubNum,listBenefits);
					Assert.AreEqual(expected,treatmentPlan,"Treatment Plan, on General "+isOnGeneral);
					DataRow row=RpTreatmentFinder.GetTreatmentFinderList(true,true,0,DateTime.MinValue,DateTime.MinValue,0,new List<long> { 0 },new List<long> { 0 },"","",new List<long>(),false,false)
						.Select("PatNum='"+patient.PatNum+"'").Single();
					Assert.AreEqual(expected,string.Join(" ",new[] { "annualMaxInd","amountUsedInd","amountPendingInd" }.Select(x => PIn.Double(row[x].ToString()).ToString("0.##"))),
						"Treatment Finder, on General "+isOnGeneral);
					Assert.AreEqual(PIn.Double(row["amountUsedInd"].ToString()),PIn.Double(row["amountUsedFam"].ToString()));
				}
				AssertAsInTreatmentPlan("1500 200 50");
				DataRow rowAll=RpTreatmentFinder.GetTreatmentFinderList(true,true,0,DateTime.MinValue,DateTime.MinValue,0,new List<long> { 0 },new List<long> { 0 },"","",new List<long>(),true,false)
					.Select("PatNum='"+patient.PatNum+"'").Single();
				Assert.AreEqual(390d,PIn.Double(rowAll["amountUsedInd"].ToString()),"all procedures general");
				if(!isOnGeneral) {
					AddLimit(900,BenefitTimePeriod.CalendarYear,patPlanNum:patPlan.PatPlanNum);//the patient's own
					AssertAsInTreatmentPlan("900 200 50");
				}
			}
		}

		///<summary>$1,500 without a category, which orthodontics uses up too, and $1,000 on the category General: the one with less left is shown, as the estimate uses it.</summary>
		[TestMethod]
		[DataRow(700,"1500 700 800")]
		[DataRow(400,"1000 0 1000")]
		public void TreatmentFinder_OfTwoMaximums_TheOneWithLessLeft(double amountOrtho,string expected) {
			InsPlan insPlan=InsPlanT.CreateInsPlan(CarrierT.CreateCarrier(Unique("Carrier ")).CarrierNum);
			foreach(bool isOnGeneral in new[] { true,false }) {
				Benefits.Insert(new Benefit { PlanNum=insPlan.PlanNum,BenefitType=InsBenefitType.Limitations,CoverageLevel=BenefitCoverageLevel.Individual,MonetaryAmt=isOnGeneral ? 1000 : 1500,
					TimePeriod=BenefitTimePeriod.CalendarYear,CovCatNum=isOnGeneral ? CovCats.GetForEbenCat(EbenefitCategory.General).CovCatNum : 0 });
			}
			Patient patient=PatientT.CreatePatient();
			InsSub insSub=InsSubT.CreateInsSub(patient.PatNum,insPlan.PlanNum);
			PatPlanT.CreatePatPlan(1,patient.PatNum,insSub.InsSubNum);
			ProcedureT.CreateProcedure(patient,"D2140",ProcStat.TP,"5",100);
			Procedure procedure=ProcedureT.CreateProcedure(patient,"D8080",ProcStat.C,"",900,DateTime.Today);
			ClaimProcT.CreateClaimProc(patient.PatNum,procedure.ProcNum,insPlan.PlanNum,insSub.InsSubNum,DateTime.Today,cps:ClaimProcStatus.Received,insPayAmt:amountOrtho);
			DataRow row=RpTreatmentFinder.GetTreatmentFinderList(true,true,0,DateTime.MinValue,DateTime.MinValue,0,new List<long> { 0 },new List<long> { 0 },"","",new List<long>(),false,false)
				.Select("PatNum='"+patient.PatNum+"'").Single();
			Assert.AreEqual(expected,string.Join(" ",new[] { "annualMaxInd","amountUsedInd","amountRemainingInd" }.Select(x => PIn.Double(row[x].ToString()).ToString("0.##"))));
		}

		///<summary>$1,000 a year, 300 paid and 500 pending: 200 remain. "Remaining above" 400 left out nobody for what was pending. The person's maximum, and the family's.</summary>
		[TestMethod]
		[DataRow(BenefitCoverageLevel.Individual)]
		[DataRow(BenefitCoverageLevel.Family)]
		public void TreatmentFinder_RemainingAbove_TakesOffWhatIsPending(BenefitCoverageLevel benefitCoverageLevel) {
			InsPlan insPlan=InsPlanT.CreateInsPlan(CarrierT.CreateCarrier(Unique("Carrier ")).CarrierNum);
			BenefitT.CreateAnnualMax(insPlan.PlanNum,benefitCoverageLevel,1000);
			Patient patient=PatientT.CreatePatient();
			InsSub insSub=InsSubT.CreateInsSub(patient.PatNum,insPlan.PlanNum);
			PatPlanT.CreatePatPlan(1,patient.PatNum,insSub.InsSubNum);
			ProcedureT.CreateProcedure(patient,"D2140",ProcStat.TP,"5",100);
			foreach(bool isPending in new[] { false,true }) {
				Procedure procedure=ProcedureT.CreateProcedure(patient,"D2740",ProcStat.C,"3",900,DateTime.Today);
				ClaimProcT.CreateClaimProc(patient.PatNum,procedure.ProcNum,insPlan.PlanNum,insSub.InsSubNum,DateTime.Today,cps:isPending ? ClaimProcStatus.NotReceived : ClaimProcStatus.Received,
					insPayAmt:isPending ? 0 : 300,insPayEst:isPending ? 500 : 0);
			}
			int getCount(double aboveAmount) => RpTreatmentFinder.GetTreatmentFinderList(true,true,0,DateTime.MinValue,DateTime.MinValue,aboveAmount,new List<long> { 0 },new List<long> { 0 },"","",new List<long>(),false,false)
				.Select("PatNum='"+patient.PatNum+"'").Length;
			Assert.AreEqual("1 1 0 0",string.Join(" ",getCount(0),getCount(199),getCount(200),getCount(400)));
		}

		[TestMethod]
		public void TreatmentFinder_AnEndBeforeTheStart_IsSaid() {
			List<string> listTexts=WindowRig.Run(() => {
				using FormRpTreatmentFinder form=new FormRpTreatmentFinder();
				WindowRig.Call(form,"FormRpTreatmentFinder_Load");
				WindowRig.Get<ODDatePicker>(form,"datePickerEnd").SetDateTime(DateTime.Today.AddYears(-2));
				WindowRig.Call(form,"butRefresh_Click");
				WindowRig.Get<ODDatePicker>(form,"datePickerEnd").SetDateTime(DateTime.MinValue);//no end: no limit
				WindowRig.Call(form,"butRefresh_Click");
			});
			Assert.AreEqual(1,listTexts.Count,string.Join(" | ",listTexts));
			StringAssert.Contains(listTexts[0],"End date cannot be before start date.");
		}
		#endregion

		[TestMethod]
		public void ProceduresNotBilled_AnEndBeforeTheStart_IsSaid_AndTheListStays() {
			DateTime dateFrom=DateTime.MinValue;
			DateTime dateTo=DateTime.MinValue;
			List<string> listTexts=WindowRig.Run(() => {
				using Form formOwner=new Form();
				using FormRpProcNotBilledIns form=new FormRpProcNotBilledIns(formOwner);
				WindowRig.Call(form,"FormProcNotAttach_Load");
				ODDatePicker datePickerTo=WindowRig.Get<ODDatePicker>(WindowRig.Get<object>(form,"dateRangePicker"),"datePickerTo");
				datePickerTo.SetDateTime(DateTime.Today.AddDays(-3));
				WindowRig.Call(form,"butRefresh_Click");
				datePickerTo.SetDateTime(DateTime.MinValue);
				WindowRig.Call(form,"butRefresh_Click");
				dateFrom=WindowRig.Get<DateTime>(form,"_myReportDateFrom");
				dateTo=WindowRig.Get<DateTime>(form,"_myReportDateTo");
			});
			Assert.AreEqual(2,listTexts.Count,string.Join(" | ",listTexts));
			StringAssert.Contains(listTexts[0],"End date cannot be before start date.");
			StringAssert.Contains(listTexts[1],"Please enter a start date and an end date.");
			Assert.AreEqual(DateTime.Today,dateFrom);
			Assert.AreEqual(DateTime.Today,dateTo.Date);
		}

		///<summary>With automatic groups each group is made by the claims that it has itself, not by those of the last one: who has the primary claim gets the secondary one. An error names its patient, also when that
		///is the last one of the list.</summary>
		[TestMethod]
		public void ProceduresNotBilled_NewClaims_EachGroupByItsOwnClaims_AndAnErrorNamesItsPatient() {
			string end=Unique("zz");
			InsPlan insPlanPri=InsPlanT.CreateInsPlan(CarrierT.CreateCarrier(Unique("First Mutual ")).CarrierNum);
			InsPlan insPlanSec=InsPlanT.CreateInsPlan(CarrierT.CreateCarrier(Unique("Second Mutual ")).CarrierNum);
			Patient[] arrayPatients=new[] { "Ann","Bob" }.Select(x => PatientT.CreatePatient(lName:end+x,fName:x)).ToArray();
			long[] arraySubNums=arrayPatients.Select(x => InsSubT.CreateInsSub(x.PatNum,insPlanPri.PlanNum).InsSubNum).ToArray();
			for(int i=0;i<2;i++) {
				PatPlanT.CreatePatPlan(1,arrayPatients[i].PatNum,arraySubNums[i]);
			}
			long insSubNumSec=InsSubT.CreateInsSub(arrayPatients[0].PatNum,insPlanSec.PlanNum).InsSubNum;
			PatPlanT.CreatePatPlan(2,arrayPatients[0].PatNum,insSubNumSec);
			Procedure procedureAnn=ProcedureT.CreateProcedure(arrayPatients[0],"D2740",ProcStat.C,"3",900,DateTime.Today);
			long claimNum=OpenPmsDentalBusiness.Crud.ClaimCrud.Insert(new Claim { PatNum=arrayPatients[0].PatNum,PlanNum=insPlanPri.PlanNum,InsSubNum=arraySubNums[0],ClaimType="P",ClaimStatus="S",DateService=DateTime.Today,
				DateSent=DateTime.Today,ProvTreat=procedureAnn.ProvNum,ProvBill=procedureAnn.ProvNum });
			ClaimProcT.CreateClaimProc(arrayPatients[0].PatNum,procedureAnn.ProcNum,insPlanPri.PlanNum,arraySubNums[0],DateTime.Today,cps:ClaimProcStatus.NotReceived,claimNum:claimNum);
			ClaimProcT.CreateClaimProc(arrayPatients[0].PatNum,procedureAnn.ProcNum,insPlanSec.PlanNum,insSubNumSec,DateTime.Today,cps:ClaimProcStatus.Estimate);
			void AddOfBob(PlaceOfService placeOfService) {
				Procedure procedure=ProcedureT.CreateProcedure(arrayPatients[1],"D2740",ProcStat.C,"4",900,DateTime.Today);
				DataCore.NonQ("UPDATE procedurelog SET PlaceService="+POut.Int((int)placeOfService)+" WHERE ProcNum="+POut.Long(procedure.ProcNum));
				ClaimProcT.CreateClaimProc(arrayPatients[1].PatNum,procedure.ProcNum,insPlanPri.PlanNum,arraySubNums[1],DateTime.Today,cps:ClaimProcStatus.Estimate);
			}
			AddOfBob(PlaceOfService.Office);
			string GetClaims(int idxPatient) => DataCore.GetScalar("SELECT GROUP_CONCAT(ClaimType ORDER BY ClaimNum) FROM claim WHERE PatNum="+POut.Long(arrayPatients[idxPatient].PatNum));
			List<string> Press(bool isAutoGroup) => WindowRig.Run(() => {
				using Form formOwner=new Form();
				using FormRpProcNotBilledIns form=new FormRpProcNotBilledIns(formOwner);
				WindowRig.Call(form,"FormProcNotAttach_Load");
				WindowRig.Get<OpenPmsDental.UI.CheckBox>(form,"checkAutoGroupProcs").Checked=isAutoGroup;
				GridOD gridMain=WindowRig.Get<GridOD>(form,"gridMain");
				for(int i=0;i<gridMain.ListGridRows.Count;i++) {
					gridMain.SetSelected(i,gridMain.ListGridRows[i].Cells[0].Text.Contains(end));
				}
				WindowRig.Call(form,"butNewClaims_Click");
			},form => {
				System.Windows.Forms.Button? button=form.Controls.Find("butOK",true).OfType<System.Windows.Forms.Button>().FirstOrDefault();
				button?.BeginInvoke(new Action(() => button.PerformClick()));
				return button!=null;
			});
			long clearinghouseWas=PrefC.GetLong(PrefName.ClearinghouseDefaultDent);
			bool isHiddenWas=PrefC.GetBool(PrefName.EasyHidePublicHealth);
			Prefs.UpdateLong(PrefName.ClearinghouseDefaultDent,1);
			try {
				Prefs.UpdateBool(PrefName.EasyHidePublicHealth,false);
				string messages=string.Join(" | ",Press(isAutoGroup:true));
				Assert.AreEqual("P,S",GetClaims(0),messages);
				Assert.AreEqual("P",GetClaims(1),messages);
				StringAssert.Contains(messages,"Number of claims created: 2");
				//two places of service in one group: refused while Public Health is shown
				AddOfBob(PlaceOfService.Office);
				AddOfBob(PlaceOfService.PatientsHome);
				messages=string.Join(" | ",Press(isAutoGroup:false));
				StringAssert.Contains(messages,arrayPatients[1].PatNum+" "+end+"Bob, Bob - ");
				StringAssert.Contains(messages,"Clicking OK will create up to 0 claims");
				StringAssert.Contains(messages,"Number of claims created: 0");
				//hidden: nobody tells the places apart, so the claim is announced and made
				Prefs.UpdateBool(PrefName.EasyHidePublicHealth,true);
				messages=string.Join(" | ",Press(isAutoGroup:false));
				StringAssert.Contains(messages,"Clicking OK will create up to 1 claims");
				StringAssert.Contains(messages,"Number of claims created: 1");
			}
			finally {
				Prefs.UpdateBool(PrefName.EasyHidePublicHealth,isHiddenWas);
				Prefs.UpdateLong(PrefName.ClearinghouseDefaultDent,clearinghouseWas);
			}
		}

		#region Capitation, Unearned Allocation, Hidden Payment Splits, Referral Analysis, Discount Plans
		[TestMethod]
		public void Capitation_TheFeeIsOfAllUnits() {
			string carrierName=Unique("Capitation ");
			InsPlan insPlan=InsPlanT.CreateInsPlan(CarrierT.CreateCarrier(carrierName).CarrierNum);
			insPlan.PlanType="c";
			InsPlans.Update(insPlan);
			Patient patient=PatientT.CreatePatient();
			InsSub insSub=InsSubT.CreateInsSub(patient.PatNum,insPlan.PlanNum);
			Procedure procedure=ProcedureT.CreateProcedure(patient,"Z7421",ProcStat.C,"",100,DATE,baseUnits:2);
			ClaimProc claimProc=ClaimProcT.CreateClaimProc(patient.PatNum,procedure.ProcNum,insPlan.PlanNum,insSub.InsSubNum,DATE,cps:ClaimProcStatus.CapComplete);
			DataCore.NonQ("UPDATE claimproc SET WriteOff=180 WHERE ClaimProcNum="+POut.Long(claimProc.ClaimProcNum));
			double fee=100*(procedure.UnitQty+2);
			foreach(bool isMedical in new[] { true,false }) {
				DataRow row=RpCapitation.GetCapitationTable(DATE,DATE,carrierName,isMedical).Rows.Cast<DataRow>().Single();
				Assert.AreEqual(fee,PIn.Double(row[row.Table.Columns.Count-2].ToString()));
				Assert.AreEqual(fee-180,PIn.Double(row[row.Table.Columns.Count-1].ToString()));
			}
		}

		[TestMethod]
		public void Capitation_AProcedureWhosePlanIsGone_IsInNoCarriersReport() {
			DateTime date=new DateTime(2003,7,9);
			string carrierName=Unique("Capitation ");
			InsPlan insPlan=InsPlanT.CreateInsPlan(CarrierT.CreateCarrier(carrierName).CarrierNum);
			insPlan.PlanType="c";
			InsPlans.Update(insPlan);
			Patient patient=PatientT.CreatePatient();
			InsSub insSub=InsSubT.CreateInsSub(patient.PatNum,insPlan.PlanNum);
			Procedure procedure=ProcedureT.CreateProcedure(patient,"Z7421",ProcStat.C,"",100,date);
			Procedure procedureGone=ProcedureT.CreateProcedure(patient,"Z7421",ProcStat.C,"",70,date);
			long planNumGone=PIn.Long(DataCore.GetScalar("SELECT MAX(PlanNum)+1000 FROM insplan"));
			long insSubNumGone=PIn.Long(DataCore.GetScalar("SELECT MAX(InsSubNum)+1000 FROM inssub"));
			ClaimProcT.CreateClaimProc(patient.PatNum,procedure.ProcNum,insPlan.PlanNum,insSub.InsSubNum,date,cps:ClaimProcStatus.CapComplete);
			ClaimProcT.CreateClaimProc(patient.PatNum,procedureGone.ProcNum,planNumGone,insSubNumGone,date,cps:ClaimProcStatus.CapComplete);
			string Read(string carrier) {
				return string.Join(" ",RpCapitation.GetCapitationTable(date,date,carrier,true).Rows.Cast<DataRow>()
					.Select(x => x[0]+":"+PIn.Double(x[x.Table.Columns.Count-2].ToString())/(procedure.UnitQty+procedure.BaseUnits)));
			}
			Assert.AreEqual(carrierName+":100",Read(carrierName));
			Assert.AreEqual("",Read(Unique("Another ")));
		}

		///<summary>The database gave them patient by patient, and otherwise for a user of some clinics.</summary>
		[TestMethod]
		public void UnearnedAllocation_ProceduresOfOneDay_StandInTheOrderInWhichTheyWereEntered() {
			string lName="Alloc"+Guid.NewGuid().ToString("N").Substring(0,8);
			Clinic clinic=ClinicT.CreateClinic(lName);
			Patient guarantor=PatientT.CreatePatient(lName:lName,fName:"Ann",clinicNum:clinic.ClinicNum);
			Patient child=PatientT.CreatePatient(lName:lName,fName:"Bob",clinicNum:clinic.ClinicNum,guarantor:guarantor.PatNum);
			PaySplitT.CreatePrepayment(guarantor.PatNum,10,DATE);
			foreach((Patient patient,double fee) in new[] { (child,11d),(guarantor,12),(child,13),(guarantor,14) }) {
				ProcedureT.CreateProcedure(patient,"D0220",ProcStat.C,"",fee,DATE);
			}
			foreach(List<long> listClinicNums in new[] { new List<long>(),new List<long> { clinic.ClinicNum } }) {
				DataTable table=RpUnearnedIncome.GetUnearnedAllocationData(listClinicNums,new List<long>(),new List<long>(),true,false);
				Assert.AreEqual("11.00,12.00,13.00,14.00",string.Join(",",table.Select().Where(x => x["Patient"].ToString()!.Contains(lName)).Select(x => x["Fee"])));
			}
		}

		[TestMethod]
		public void UnearnedAllocation_WithProviders_ListsTheFamilysProceduresOnce_SinceItsFirstPrepayment() {
			long provNumFirst=ProviderT.CreateProvider(Unique("z"));
			long provNumLast=ProviderT.CreateProvider(Unique("a"));
			long provNumBetween=ProviderT.CreateProvider(Unique("m"));
			Clinic clinic=ClinicT.CreateClinic(Unique("Allocation "));
			Patient patient=PatientT.CreatePatient(clinicNum:clinic.ClinicNum);
			PaySplitT.CreatePrepayment(patient.PatNum,500,DATE,provNum:provNumFirst);
			PaySplitT.CreatePrepayment(patient.PatNum,50,DATE.AddDays(20),provNum:provNumBetween);
			PaySplitT.CreatePrepayment(patient.PatNum,70,DATE.AddDays(60),provNum:provNumLast);//nothing was completed since
			ProcedureT.CreateProcedure(patient,"Z7422",ProcStat.C,"",100,DATE.AddDays(10));
			ProcedureT.CreateProcedure(patient,"Z7423",ProcStat.C,"",40,DATE.AddDays(30));
			ProcedureT.CreateProcedure(patient,"Z7424",ProcStat.C,"",30,DATE.AddDays(-1));//before the first prepayment
			DataTable table=RpUnearnedIncome.GetUnearnedAllocationData(new List<long> { clinic.ClinicNum },new List<long>(),new List<long>(),true,true);
			string abbrFirst=DataCore.GetScalar("SELECT Abbr FROM provider WHERE ProvNum="+POut.Long(provNumFirst));
			string abbrBetween=DataCore.GetScalar("SELECT Abbr FROM provider WHERE ProvNum="+POut.Long(provNumBetween));
			CollectionAssert.AreEqual(new[] { abbrFirst+" 500 140",abbrBetween+" 50 40","Z7422 100","Z7423 40" },GetAllocationRows(table),string.Join("; ",GetAllocationRows(table)));
			table=RpUnearnedIncome.GetUnearnedAllocationData(new List<long> { clinic.ClinicNum },new List<long>(),new List<long>(),true,false);
			CollectionAssert.AreEqual(new[] { " 620 140","Z7422 100","Z7423 40" },GetAllocationRows(table),string.Join("; ",GetAllocationRows(table)));
		}

		///<summary>A row of a family: provider, prepaid, remaining. A row of a procedure: code, remaining.</summary>
		private static string[] GetAllocationRows(DataTable table) {
			return table.Rows.Cast<DataRow>().Select(x => x["Code"].ToString()!="" ? x["Code"]+" "+PIn.Double(x["RemAmt"].ToString())
				: (table.Columns.Contains("Prov") ? x["Prov"].ToString() : "")+" "+PIn.Double(x["FamUnearned"].ToString())+" "+PIn.Double(x["FamRemAmt"].ToString())).ToArray();
		}

		[TestMethod]
		public void ReferralAnalysis_TheHeadingSaysAllProviders_OrNamesTheChosen() {
			ProviderT.CreateProvider(Unique("a"));
			ProviderT.CreateProvider(Unique("b"));
			Providers.RefreshCache();
			List<Provider> listProviders=Providers.GetListReports();
			List<string> listHeadings=new List<string>();
			List<string> listTexts=WindowRig.Run(() => {
				using FormRpReferralAnalysis form=new FormRpReferralAnalysis();
				WindowRig.Call(form,"FormReferralAnalysis_Load");
				OpenPmsDental.UI.ListBox listProv=WindowRig.Get<OpenPmsDental.UI.ListBox>(form,"listProv");
				WindowRig.Call(form,"butOK_Click");//the report is made, and its windows are closed
				listHeadings.Add(form.GetProviderSubTitle());
				listProv.ClearSelected();
				listProv.SetSelected(1);
				listHeadings.Add(form.GetProviderSubTitle());
				listProv.SetSelected(2);
				listHeadings.Add(form.GetProviderSubTitle());
			});
			CollectionAssert.AreEqual(new[] { "All Providers","Prov: "+listProviders[0].GetLongDesc(),listProviders[0].Abbr+", "+listProviders[1].Abbr },listHeadings,
				string.Join(" | ",listHeadings.Concat(listTexts)));
		}

		[TestMethod]
		public void DiscountPlans_APlanWhoseFeeScheduleOrTypeIsGone_IsListed() {
			string description=Unique("Plan ");
			DiscountPlan discountPlan=DiscountPlanT.CreateDiscountPlan(description);
			DataCore.NonQ("UPDATE discountplan SET FeeSchedNum=0,DefNum=0 WHERE DiscountPlanNum="+POut.Long(discountPlan.DiscountPlanNum));
			Patient patient=PatientT.CreatePatient();
			DiscountPlanSubT.CreateDiscountPlanSub(patient.PatNum,discountPlan.DiscountPlanNum);
			DataRow row=RpDiscountPlan.GetTable(description).Rows.Cast<DataRow>().Single();
			Assert.AreEqual(("",""),(row["FeeSched"].ToString(),row["AdjType"].ToString()));
			StringAssert.StartsWith(row["PatientName"].ToString(),patient.LName+", "+patient.FName);
		}
		#endregion

		#region Payroll, Net Production Detail, Monthly Production Goal: days, hours, patients; who has nobody or no clinic to choose
		[TestMethod]
		public void Payroll_InDetail_HasTheAmountsOfAPatientWhoIsNotInTheDatabase() {
			DateTime date=new DateTime(2003,12,3);//no other test has rows on it
			Provider provider=Providers.GetProv(PrefC.GetLong(PrefName.PracticeDefaultProv));
			Patient patient=PatientT.CreatePatient(lName:Unique("Test"));
			Patient patientGone=PatientT.CreatePatient(lName:Unique("Gone"));
			foreach(Patient patientCur in new[] { patient,patientGone }) {
				Procedure procedure=ProcedureT.CreateProcedure(patientCur,"Z7411",ProcStat.C,"",patientCur==patient ? 100 : 40,date,provNum:provider.ProvNum);
				DataCore.NonQ("UPDATE procedurelog SET DateComplete="+POut.Date(date)+" WHERE ProcNum="+POut.Long(procedure.ProcNum));
			}
			DataCore.NonQ("DELETE FROM patient WHERE PatNum="+POut.Long(patientGone.PatNum));
			AssertPayroll(date,date,provider,"140 0 0 0 140");
			DataTable table=RpProdInc.GetProviderPayrollDataForClinics(date,date,new List<Provider> { provider },new List<Clinic>(),true,true,true).Tables[0];
			CollectionAssert.AreEqual(new[] { patient.GetNameLFnoPref()+" 100","Patient not found 40" },
				table.Select().Select(x => x[1].ToString().Trim().TrimEnd(',')+" "+PIn.Double(x[2].ToString())).ToArray());
		}

		[TestMethod]
		public void NetProductionDetail_TodayAmongOtherDays_IsNoticed() {
			DateTime today=new DateTime(2003,5,6,14,0,0);
			bool IsAsked(int daysFrom,int daysTo) {
				return RpProdInc.IsTodayAndOtherDays(today.Date.AddDays(daysFrom),today.Date.AddDays(daysTo),today);
			}
			Assert.IsTrue(IsAsked(-7,0));
			Assert.IsTrue(IsAsked(-7,7));
			Assert.IsTrue(IsAsked(0,3));
			Assert.IsFalse(IsAsked(0,0));
			Assert.IsFalse(IsAsked(-7,-1));
			Assert.IsFalse(IsAsked(1,7));
		}

		[TestMethod]
		public void ProductionGoal_TheHoursOfOverlappingSchedules_CountOnce_InAnyOrder() {
			(TimeSpan,TimeSpan) Range(double from,double to) {
				return (TimeSpan.FromHours(from),TimeSpan.FromHours(to));
			}
			(TimeSpan,TimeSpan)[] arrayRanges={ Range(8,10),Range(9,12),Range(11,13),Range(14,15),Range(8.5,9),Range(15,16.5) };
			int[][] arrayOrders={ new[] { 0,1,2,3,4,5 },new[] { 5,4,3,2,1,0 },new[] { 0,2,1,4,3,5 },new[] { 2,0,5,3,1,4 },new[] { 1,3,0,5,2,4 },new[] { 3,0,4,2,5,1 } };
			foreach(int[] arrayOrder in arrayOrders) {
				Assert.AreEqual(7.5,RpProdGoal.GetHours(arrayOrder.Select(x => arrayRanges[x])),0.0001,string.Join(",",arrayOrder));
			}
			Assert.AreEqual(0d,RpProdGoal.GetHours(new (TimeSpan,TimeSpan)[0]));
		}

		[TestMethod]
		public void ProductionGoal_OneClinicInTheMorningAndOneInTheAfternoon_IsNoConflict() {
			DateTime date=new DateTime(2003,12,4);
			long provNum=ProviderT.CreateProvider(Unique("g"));
			Clinic clinicA=ClinicT.CreateClinic(Unique("Goal A "));
			Clinic clinicB=ClinicT.CreateClinic(Unique("Goal B "));
			long opNumA=OperatoryT.CreateOperatory("A","A",clinicNum:clinicA.ClinicNum).OperatoryNum;
			long opNumB=OperatoryT.CreateOperatory("B","B",clinicNum:clinicB.ClinicNum).OperatoryNum;
			List<long> listScheduleNums=new List<long>();
			void AddSchedule(double from,double to,long opNum) {
				listScheduleNums.Add(ScheduleT.CreateSchedule(date,TimeSpan.FromHours(from),TimeSpan.FromHours(to),ScheduleType.Provider,provNum:provNum,listOpNums:new List<long> { opNum }).ScheduleNum);
			}
			string GetConflicts() {
				return string.Join(" ",Schedules.GetClinicOverlapsForProv(date,date,provNum,new List<long> { clinicA.ClinicNum,clinicB.ClinicNum })
					.Select(x => x.StartTime.TotalHours+"-"+x.StopTime.TotalHours).OrderBy(x => x,StringComparer.Ordinal));
			}
			try {
				AddSchedule(8,12,opNumA);
				AddSchedule(12,17,opNumB);
				Assert.AreEqual("",GetConflicts());
				AddSchedule(13,14,opNumA);//within the other
				Assert.AreEqual("12-17 13-14",GetConflicts());
			}
			finally {
				listScheduleNums.ForEach(x => ScheduleT.DeleteSchedule(x));
			}
		}

		[TestMethod]
		public void ProductionGoal_AScheduleWithoutAnOperatory_CountsInEachClinic_AndOnceInTheTotal() {
			DateTime date=new DateTime(2003,12,9);
			long provNum=ProviderT.CreateProvider(Unique("g"));
			DataCore.NonQ("UPDATE provider SET HourlyProdGoalAmt=100 WHERE ProvNum="+POut.Long(provNum));
			Clinic clinicA=ClinicT.CreateClinic(Unique("Goal A "));
			Clinic clinicB=ClinicT.CreateClinic(Unique("Goal B "));
			OperatoryT.CreateOperatory("A","A",provDentist:provNum,clinicNum:clinicA.ClinicNum);
			long opNumB=OperatoryT.CreateOperatory("B","B",provDentist:provNum,clinicNum:clinicB.ClinicNum).OperatoryNum;
			List<long> listScheduleNums=new List<long>();
			void AddSchedule(double from,double to,List<long> listOpNums) {
				listScheduleNums.Add(ScheduleT.CreateSchedule(date,TimeSpan.FromHours(from),TimeSpan.FromHours(to),ScheduleType.Provider,provNum:provNum,listOpNums:listOpNums).ScheduleNum);
			}
			try {
				AddSchedule(8,12,new List<long>());
				AddSchedule(11,14,new List<long> { opNumB });
				DataSet dataSet=RpProdGoal.GetData(date,date,new List<Provider> { Providers.GetProv(provNum) },new List<Clinic> { clinicA,clinicB },false,false,PPOWriteoffDateCalc.ProcDate);
				CollectionAssert.AreEqual(new[] { 400d,600d },dataSet.Tables["Clinic"].Select().Select(x => PIn.Double(x["Prod Goal"].ToString())).ToArray());
				Assert.AreEqual(600d,PIn.Double(dataSet.Tables["Total"].Select().Single()["Prod Goal"].ToString()));
			}
			finally {
				listScheduleNums.ForEach(x => ScheduleT.DeleteSchedule(x));
			}
		}

		[TestMethod]
		public void ProductionGoal_OnlyTheFirstSnapshotOfALineCounts() {
			DateTime dateFirst=new DateTime(2003,12,5);
			DateTime dateReceived=new DateTime(2003,12,8);
			Provider provider=Providers.GetProv(PrefC.GetLong(PrefName.PracticeDefaultProv));
			Patient patient=PatientT.CreatePatient(lName:Unique("Test"));
			Procedure procedure=ProcedureT.CreateProcedure(patient,"Z7411",ProcStat.C,"",100,dateFirst,provNum:provider.ProvNum);
			ClaimProc claimProc=AddLine(patient,provider,procedure.ProcNum,ClaimProcStatus.Received,40,dateReceived);
			AddSnapshot(claimProc,30,dateFirst);
			DataCore.NonQ("INSERT INTO claimsnapshot (ProcNum,ClaimType,Writeoff,InsPayEst,Fee,DateTEntry,ClaimProcNum,SnapshotTrigger) VALUES("+POut.Long(procedure.ProcNum)
				+",'P',35,0,100,"+POut.Date(dateReceived)+","+POut.Long(claimProc.ClaimProcNum)+",0)");
			DataTable table=RpProdGoal.GetData(dateFirst,dateReceived,new List<Provider> { provider },new List<Clinic>(),false,true,PPOWriteoffDateCalc.ClaimPayDate).Tables["Total"];
			Assert.AreEqual("100 -30 -10 60",string.Join(" ",new[] { "Production","Writeoff Est","Writeoff Adj","Tot Prod" }
				.Select(x => table.Select().Sum(y => PIn.Double(y[x].ToString())).ToString("0.##"))));
		}

		///<summary>The production of a day by provider: its write-off estimates by the snapshots of that day, at any time of it, and of two of one line the first.</summary>
		[TestMethod]
		public void DashboardProviders_ByClaimDate_OnlyTheFirstSnapshotOfALineCounts() {
			RunWithTwoSnapshots(new DateTime(2007,11,30),(provider,date) => {
				string Get(DateTime day) {
					return DashboardQueries.GetProvList(day).Select("ProvNum="+POut.Long(provider.ProvNum)).Single()["production"].ToString();
				}
				Assert.AreEqual("70",Get(date),"the day of the estimate");
				Assert.AreEqual("0",Get(date.AddDays(1)),"the day of the second snapshot");
			});
		}

		///<summary>The production of a year by month: as the day by provider. The last day of the period counts whole.</summary>
		[TestMethod]
		public void DashboardProduction_ByClaimDate_OnlyTheFirstSnapshotOfALineCounts() {
			RunWithTwoSnapshots(new DateTime(2008,10,31),(provider,date) => {
				Assert.AreEqual("0 70 0",string.Join(" ",DashboardQueries.GetProdInc(new DateTime(2007,12,1),date)[0].Skip(9).Take(3)),"up to the day of the estimate");
				Assert.AreEqual("0 70 0",string.Join(" ",DashboardQueries.GetProdInc(new DateTime(2007,12,1),new DateTime(2008,11,30))[0].Skip(9).Take(3)),"the whole year");
			});
		}

		///<summary>A procedure of 100 with an estimate of 30 in the afternoon of the date, a second snapshot of the next day, and a line without an estimate. Write-offs go by the
		///claim date. No other test has rows at these dates.</summary>
		private static void RunWithTwoSnapshots(DateTime date,Action<Provider,DateTime> action) {
			int writeOffDateWas=PrefC.GetInt(PrefName.ReportsPPOwriteoffDefaultToProcDate);
			Provider provider=Providers.GetProv(PrefC.GetLong(PrefName.PracticeDefaultProv));
			Patient patient=PatientT.CreatePatient(lName:Unique("Test"));
			Procedure procedure=ProcedureT.CreateProcedure(patient,"Z7411",ProcStat.C,"",100,date,provNum:provider.ProvNum);
			ClaimProc claimProc=AddLine(patient,provider,procedure.ProcNum,ClaimProcStatus.Received,40,date.AddDays(1));
			AddSnapshot(claimProc,30,date);
			DataCore.NonQ("UPDATE claimsnapshot SET DateTEntry="+POut.DateT(date.AddHours(14))+" WHERE ClaimProcNum="+POut.Long(claimProc.ClaimProcNum));
			DataCore.NonQ("INSERT INTO claimsnapshot (ProcNum,ClaimType,Writeoff,InsPayEst,Fee,DateTEntry,ClaimProcNum,SnapshotTrigger) VALUES("+POut.Long(procedure.ProcNum)
				+",'P',35,0,100,"+POut.Date(date.AddDays(1))+","+POut.Long(claimProc.ClaimProcNum)+",0)");
			AddSnapshot(AddLine(patient,provider,procedure.ProcNum,ClaimProcStatus.NotReceived,0,date),-1,date);//no estimate
			try {
				Prefs.UpdateInt(PrefName.ReportsPPOwriteoffDefaultToProcDate,(int)PPOWriteoffDateCalc.ClaimPayDate);
				action(provider,date);
			}
			finally {
				Prefs.UpdateInt(PrefName.ReportsPPOwriteoffDefaultToProcDate,writeOffDateWas);
			}
		}

		[TestMethod]
		public void ReportsWithProviders_WithoutAProviderOfOnesOwn_NobodyToChoose() {
			Userod userodWas=Security.CurUser;
			try {
				Userod userod=UserodT.CreateUser(userGroupNumbers:new List<long> { UserGroupT.CreateUserGroup(Unique("Reports ")) });
				foreach(long provNum in new long[] { 0,long.MaxValue/2 }) {//no provider, and one who is not in the database
					userod.ProvNum=provNum;
					Security.CurUser=userod;
					List<string> listCounts=new List<string>();
					List<string> listTexts=WindowRig.Run(() => {
						foreach((Form form,string load) in new (Form,string)[] { (new FormRpProviderPayroll(),"FormProduction_Load"),(new FormRpProdInc(),"FormProduction_Load"),
							(new FormRpPaySheet(),"FormPaymentSheet_Load"),(new FormRpNetProdDetail(),"FormProduction_Load") })
						{
							using(form) {
								WindowRig.Call(form,load);
								listCounts.Add(form.GetType().Name+" "+WindowRig.Get<OpenPmsDental.UI.ListBox>(form,"listProv").Items.Count);
								WindowRig.Call(form,"butOK_Click");
							}
						}
					});
					CollectionAssert.AreEqual(new[] { "FormRpProviderPayroll 0","FormRpProdInc 0","FormRpPaySheet 0","FormRpNetProdDetail 0" },listCounts);
					Assert.AreEqual(4,listTexts.Count(x => x.Contains("At least one provider must be selected.")),string.Join(" | ",listTexts));
				}
			}
			finally {
				Security.CurUser=userodWas;
			}
		}

		///<summary>Without the permission for all providers Net Production Detail offers the user's own provider and those of the same name, as Provider Payroll does.</summary>
		[TestMethod]
		public void NetProductionDetail_WithoutThePermissionForAllProviders_OnesOwn() {
			Userod userodWas=Security.CurUser;
			try {
				string lName=Unique("Name");
				long provNum=ProviderT.CreateProvider(Unique("p"),fName:"Pat",lName:lName);
				ProviderT.CreateProvider(Unique("p"),fName:"Pat",lName:lName);
				ProviderT.CreateProvider(Unique("p"),fName:"Sam",lName:lName);
				Providers.RefreshCache();
				Userod userod=UserodT.CreateUser(userGroupNumbers:new List<long> { UserGroupT.CreateUserGroup(Unique("Reports ")) });
				userod.ProvNum=provNum;
				Security.CurUser=userod;
				List<string> listOffered=new List<string>();
				List<string> listTexts=WindowRig.Run(() => {
					foreach(Form form in new Form[] { new FormRpProviderPayroll(),new FormRpNetProdDetail(true) }) {
						using(form) {
							WindowRig.Call(form,"FormProduction_Load");
							listOffered.Add(WindowRig.Get<OpenPmsDental.UI.ListBox>(form,"listProv").Items.Count+" "+WindowRig.Get<OpenPmsDental.UI.CheckBox>(form,"checkAllProv").Enabled);
						}
					}
				});
				Assert.AreEqual(0,listTexts.Count,string.Join(" | ",listTexts));
				CollectionAssert.AreEqual(new[] { "2 False","2 False" },listOffered);
			}
			finally {
				Security.CurUser=userodWas;
			}
		}

		[TestMethod]
		public void ProductionAndIncome_WithoutAClinicChosen_AsksForOne() {
			Userod userodWas=Security.CurUser;
			bool isOnBefore=PrefC.HasClinicsEnabled;
			Prefs.UpdateBool(PrefName.EasyNoClinics,false);
			try {
				ClinicT.CreateClinic(Unique("Limited "));
				long userGroupNum=UserGroupT.CreateUserGroup(Unique("Reports "));
				GroupPermissions.Insert(new GroupPermission { UserGroupNum=userGroupNum,PermType=EnumPermType.ReportProdIncAllProviders });
				GroupPermissions.RefreshCache();
				Userod userod=UserodT.CreateUser(userGroupNumbers:new List<long> { userGroupNum },isClinicIsRestricted:true);
				Security.CurUser=userod;
				List<string> listTexts=WindowRig.Run(() => {
					using FormRpProdInc form=new FormRpProdInc();
					WindowRig.Call(form,"FormProduction_Load");
					WindowRig.Get<OpenPmsDental.UI.CheckBox>(form,"checkAllProv").Checked=true;
					WindowRig.Get<OpenPmsDental.UI.CheckBox>(form,"checkAllClin").Checked=false;
					WindowRig.Call(form,"butOK_Click");
				});
				Assert.AreEqual("At least one clinic must be selected",string.Join(" | ",listTexts.Select(x => x.Trim().Split('.')[0])));
			}
			finally {
				Security.CurUser=userodWas;
				Prefs.UpdateBool(PrefName.EasyNoClinics,!isOnBefore);
			}
		}
		#endregion

		#region Aging
		[TestMethod]
		public void OnlyTheFirstSnapshot_IsFound_UnderAnotherNameOfTheTableToo() {
			Patient patient=PatientT.CreatePatient();
			ClaimProc claimProc=ClaimProcT.CreateClaimProc(patient.PatNum,0,0,0,DATE,cps:ClaimProcStatus.Received);
			foreach(int days in new[] { 5,0,9 }) {
				DataCore.NonQ("INSERT INTO claimsnapshot (ClaimProcNum,ProcNum,SnapshotTrigger,ClaimType,Writeoff,InsPayEst,Fee,DateTEntry) VALUES("+POut.Long(claimProc.ClaimProcNum)+",0,0,'P',"
					+POut.Int(days)+",0,0,"+POut.Date(DATE.AddDays(days))+")");
			}
			foreach(string alias in new[] { "claimsnapshot","css" }) {
				DataRow[] rowArray=Reports.GetTable("SELECT "+alias+".Writeoff FROM claimsnapshot "+(alias=="claimsnapshot" ? "" : alias)
					+" WHERE "+alias+".ClaimProcNum="+POut.Long(claimProc.ClaimProcNum)+" AND "+ClaimSnapshots.GetSqlIsFirst(alias)).Select();
				Assert.AreEqual(0d,PIn.Double(rowArray.Single()["Writeoff"].ToString()),alias);
			}
		}

		private static string GetInsAging(string lName,DateTime dateAsOf) {
			RpAgingParamObject rpAgingParamObject=new RpAgingParamObject {//as FormRpInsAging
				AsOfDate=dateAsOf,IsHistoric=dateAsOf!=DateTime.Today,IsInsPayWoCombined=false,ListClinicNums=new List<long> { 0 },IsWoAged=true,IsIncludeNeg=true,
				IsForInsAging=true,IsIncludeInsNoBal=true,
			};
			return string.Join("; ",RpInsAging.GetInsAgingTable(rpAgingParamObject).Select().Where(x => x["PatName"].ToString().Contains(lName))
				.Select(x => PIn.Double(x["InsPayEst_Total"].ToString())+" "+PIn.Double(x["PatBal_Total"].ToString())+" "+PIn.Double(x["PatBalEst"].ToString())));
		}

		private static void AddExpected(Patient patient,ProcStat procStat,ClaimProcStatus claimProcStatus) {
			DateTime date=DateTime.Today.AddDays(-10);
			Procedure procedure=ProcedureT.CreateProcedure(patient,"D0120",procStat,"",100,date);
			ClaimProc claimProc=ClaimProcT.CreateClaimProc(patient.PatNum,procedure.ProcNum,0,0,date,cps:claimProcStatus);
			claimProc.ProcDate=date;
			claimProc.InsPayEst=60;
			if(claimProcStatus==ClaimProcStatus.Received) {
				claimProc.InsPayAmt=60;
				claimProc.DateCP=DateTime.Today.AddDays(1);
			}
			ClaimProcs.Update(claimProc);
		}

		[TestMethod]
		public void InsuranceAging_ExpectsWhatTheBalanceExpects() {
			string lNameExpected=Unique("Expected");
			string lNamePaid=Unique("Paid");
			string lNamePlanned=Unique("Planned");
			AddExpected(PatientT.CreatePatient(lName:lNameExpected),ProcStat.C,ClaimProcStatus.NotReceived);
			AddExpected(PatientT.CreatePatient(lName:lNamePaid),ProcStat.C,ClaimProcStatus.Received);//tomorrow
			AddExpected(PatientT.CreatePatient(lName:lNamePlanned),ProcStat.TP,ClaimProcStatus.NotReceived);
			Assert.AreEqual("60 40 40",GetInsAging(lNameExpected,DateTime.Today));
			Assert.AreEqual("0 40 40",GetInsAging(lNamePaid,DateTime.Today),"the balance of today has the payment");
			Assert.AreEqual("60 40 40",GetInsAging(lNamePaid,DateTime.Today.AddDays(-1)),"the balance of yesterday doesn't");
			Assert.AreEqual("",GetInsAging(lNamePlanned,DateTime.Today),"not done");
		}

		[TestMethod]
		public void CustomAging_AsksForWhatIsNotSelected() {
			List<string> listTexts=WindowRig.Run(() => {
				using FormRpCustomAging form=new FormRpCustomAging();
				WindowRig.Call(form,"FormRpCustomAging_Load");
				foreach((string list,string check) in new[] { ("listBoxBillTypes","checkAllBillType"),("listBoxProvs","checkAllProv") }) {
					WindowRig.Get<OpenPmsDental.UI.ListBox>(form,list).ClearSelected();
					WindowRig.Get<OpenPmsDental.UI.CheckBox>(form,check).Checked=false;
					WindowRig.Call(form,"butRefresh_Click");
					WindowRig.Get<OpenPmsDental.UI.CheckBox>(form,check).Checked=true;
				}
			});
			Assert.AreEqual("At least one billing type must be selected | At least one provider must be selected",string.Join(" | ",listTexts.Select(x => x.Trim().Split('.')[0])));
		}
		#endregion

		#region Graphic reports
		private static DataRow[] GetGraphRows(object cache,DashboardFilter dashboardFilter) {
			string command=(string)cache.GetType().GetMethod("GetCommand",BindingFlags.Instance|BindingFlags.NonPublic)!.Invoke(cache,new object[] { dashboardFilter })!;
			return Reports.GetTable(command).Select();
		}

		[TestMethod]
		public void Graph_BrokenAppointmentsByProcedure_CountsOnlyCompletedOnes_AlsoWithAPeriod() {
			long provNum=ProviderT.CreateProvider(Unique("Gr"));
			Patient patient=PatientT.CreatePatient();
			foreach(string code in new[] { "D9986","D9987" }) {
				ProcedureT.CreateProcedure(patient,code,ProcStat.C,"",30,DATE,provNum:provNum);
				ProcedureT.CreateProcedure(patient,code,ProcStat.TP,"",30,DATE,provNum:provNum);
				ProcedureT.CreateProcedure(patient,code,ProcStat.D,"",30,DATE,provNum:provNum);
			}
			ProcedureT.CreateProcedure(patient,"D9986",ProcStat.C,"",30,DATE.AddDays(1),provNum:provNum);
			DashboardFilter dashboardFilter=new DashboardFilter { DateFrom=DATE,DateTo=DATE,UseDateFilter=true,UseProvFilter=true,ProvNum=provNum };
			DataRow[] rowArray=GetGraphRows(new DashboardCacheBrokenProcedure(),dashboardFilter);
			Assert.AreEqual("D9986 1, D9987 1",string.Join(", ",rowArray.Select(x => x["ProcCode"]+" "+x["ProcCount"]).OrderBy(x => x,StringComparer.Ordinal)));
			dashboardFilter.UseDateFilter=false;
			Assert.AreEqual(3,GetGraphRows(new DashboardCacheBrokenProcedure(),dashboardFilter).Sum(x => PIn.Int(x["ProcCount"].ToString())));
		}

		[TestMethod]
		public void Graph_ANewPatient_CountsForTheProviderAndTheClinicOfTheFirstProcedure() {
			long provNumFirst=ProviderT.CreateProvider(Unique("Gr"));
			long provNumLater=ProviderT.CreateProvider(Unique("Gr"));
			Clinic clinicFirst=ClinicT.CreateClinic(Unique("First "));
			Clinic clinicLater=ClinicT.CreateClinic(Unique("Later "));
			Patient patient=PatientT.CreatePatient();
			Patient patientOther=PatientT.CreatePatient();
			//the first procedure is entered after the later one, and for the other patient before it
			ProcedureT.CreateProcedure(patient,"D0120",ProcStat.C,"",50,DATE.AddDays(10),provNum:provNumLater,clinicNum:clinicLater.ClinicNum);
			ProcedureT.CreateProcedure(patient,"D0120",ProcStat.C,"",50,DATE,provNum:provNumFirst,clinicNum:clinicFirst.ClinicNum);
			ProcedureT.CreateProcedure(patientOther,"D0120",ProcStat.C,"",50,DATE,provNum:provNumFirst,clinicNum:clinicFirst.ClinicNum);
			ProcedureT.CreateProcedure(patientOther,"D0120",ProcStat.C,"",50,DATE.AddDays(10),provNum:provNumLater,clinicNum:clinicLater.ClinicNum);
			DataRow[] rowArray=GetGraphRows(new DashboardCacheNewPatient(),new DashboardFilter { UseDateFilter=false,UseProvFilter=false });
			foreach(long patNum in new[] { patient.PatNum,patientOther.PatNum }) {
				DataRow row=rowArray.Single(x => PIn.Long(x["PatNum"].ToString())==patNum);
				Assert.AreEqual(DATE,PIn.Date(row["FirstProc"].ToString()));
				Assert.AreEqual(provNumFirst,PIn.Long(row["ProvNum"].ToString()),"provider");
				Assert.AreEqual(clinicFirst.ClinicNum,PIn.Long(row["ClinicNum"].ToString()),"clinic");
			}
			//for one provider: who saw somebody else first is not new again, so the providers together are the practice
			Assert.AreEqual(2,GetGraphRows(new DashboardCacheNewPatient(),new DashboardFilter { UseDateFilter=false,UseProvFilter=true,ProvNum=provNumFirst }).Length);
			Assert.AreEqual(0,GetGraphRows(new DashboardCacheNewPatient(),new DashboardFilter { UseDateFilter=false,UseProvFilter=true,ProvNum=provNumLater }).Length);
		}

		[TestMethod]
		public void Graph_Income_LeavesOutPrepaymentsOfAHiddenType_AsProductionAndIncome() {
			long provNum=ProviderT.CreateProvider(Unique("Gr"));
			Patient patient=PatientT.CreatePatient();
			Def defHidden=DefT.CreateDefinition(DefCat.PaySplitUnearnedType,Unique("Hidden "),"X");
			Def defShown=DefT.CreateDefinition(DefCat.PaySplitUnearnedType,Unique("Shown "));
			try {
				PaySplitT.CreateOne(patient.PatNum,10,0,provNum,datePay:DATE);
				PaySplitT.CreateOne(patient.PatNum,20,0,provNum,datePay:DATE,unearnedType:defShown.DefNum);
				PaySplitT.CreateOne(patient.PatNum,40,0,provNum,datePay:DATE,unearnedType:defHidden.DefNum);
				DashboardFilter dashboardFilter=new DashboardFilter { DateFrom=DATE,DateTo=DATE,UseDateFilter=true,UseProvFilter=true,ProvNum=provNum };
				Assert.AreEqual(30d,GetGraphRows(new DashboardCachePaySplit(),dashboardFilter).Sum(x => PIn.Double(x["GrossSplit"].ToString())));
			}
			finally {
				DefT.DeleteOne(defHidden.DefNum);
				DefT.DeleteOne(defShown.DefNum);
			}
		}

		private class GraphPoint {
			public long ProvNum;
		}

		private class GraphPoints:DashboardCacheBase<GraphPoint> {
			public int CountReadings;
			public bool IsFailing;

			protected override List<GraphPoint> GetCache(DashboardFilter dashboardFilter) {
				CountReadings++;
				if(IsFailing) {
					throw new InvalidOperationException("No answer.");
				}
				return new List<GraphPoint> { new GraphPoint { ProvNum=dashboardFilter.UseProvFilter ? dashboardFilter.ProvNum : -1 } };
			}
		}

		[TestMethod]
		public void Graph_ForAnotherProvider_IsReadAgain_AndForTheSameOneItIsNot() {
			GraphPoints graphPoints=new GraphPoints();
			DashboardFilter GetFilter(long provNum) {
				return new DashboardFilter { DateFrom=DATE,DateTo=DATE,UseDateFilter=true,UseProvFilter=provNum!=0,ProvNum=provNum };
			}
			graphPoints.Run(GetFilter(0),invalidateFirst:true);
			graphPoints.Run(GetFilter(0),invalidateFirst:false);
			Assert.AreEqual(1,graphPoints.CountReadings);
			Assert.AreEqual(-1L,graphPoints.Cache.Single().ProvNum);
			graphPoints.Run(GetFilter(5),invalidateFirst:false);
			Assert.AreEqual(5L,graphPoints.Cache.Single().ProvNum);
			graphPoints.Run(GetFilter(5),invalidateFirst:false);
			Assert.AreEqual(2,graphPoints.CountReadings);
			graphPoints.IsFailing=true;
			Assert.ThrowsExactly<InvalidOperationException>(() => graphPoints.Run(GetFilter(6),invalidateFirst:false));
			Assert.AreEqual(0,graphPoints.Cache.Count,"nothing of the provider before");
			graphPoints.IsFailing=false;
			graphPoints.Run(GetFilter(6),invalidateFirst:false);
			Assert.AreEqual(6L,graphPoints.Cache.Single().ProvNum);
			graphPoints.Run(GetFilter(0),invalidateFirst:false);
			Assert.AreEqual(-1L,graphPoints.Cache.Single().ProvNum);
		}

		[TestMethod]
		public void Graph_APeriodEndsOnItsLastDay_AndASundayIsInItsWeek() {
			DateTime dateMonth=new DateTime(DateTime.Today.Year,DateTime.Today.Month,1);
			DateTime dateWeek=DateTime.Today.AddDays(-(int)DateTime.Today.DayOfWeek);
			Dictionary<QuickRange,DateTime> dictionaryLastDays=new Dictionary<QuickRange,DateTime> {
				{ QuickRange.previousWeek,dateWeek.AddDays(-1) },
				{ QuickRange.thisWeek,dateWeek.AddDays(6) },
				{ QuickRange.previousMonth,dateMonth.AddDays(-1) },
				{ QuickRange.thisMonth,dateMonth.AddMonths(1).AddDays(-1) },
				{ QuickRange.previousYear,new DateTime(dateMonth.Year-1,12,31) },
				{ QuickRange.thisYear,new DateTime(dateMonth.Year,12,31) },
			};
			foreach(KeyValuePair<QuickRange,DateTime> keyValuePair in dictionaryLastDays) {
				Assert.AreEqual(keyValuePair.Value,ODGraphSettingsBase.GetDatesFromQuickRange(keyValuePair.Key,DATE,DATE).DateTo,keyValuePair.Key.ToString());
			}
			Assert.AreEqual(new DateTime(2003,5,11),GraphQuantityOverTime.GetDateAfterLastWeek(new DateTime(2003,5,10)),"a Saturday");
			Assert.AreEqual(new DateTime(2003,5,18),GraphQuantityOverTime.GetDateAfterLastWeek(new DateTime(2003,5,11)),"a Sunday");
		}

		///<summary>What patients owe at each month's end: a year shows its last one. It was the sum of all twelve. Production adds up, as before.</summary>
		[TestMethod]
		[DataRow(true,"1300,1500")]
		[DataRow(false,"15000,3000")]
		public void Graphs_ABalanceByYear_IsTheYearsLast(bool isReceivables,string expected) {
			WindowRig.Run(() => {
				using OpenPmsDentalGraph.GraphQuantityOverTimeFilter filter=new OpenPmsDentalGraph.GraphQuantityOverTimeFilter(isReceivables ? DashboardCellType.AccountsReceivableGraph : DashboardCellType.ProductionGraph);
				GraphQuantityOverTime graph=filter.Graph;
				Assert.AreEqual(isReceivables,graph.IsBalance);
				List<GraphQuantityOverTime.GraphPointBase> listPoints=Enumerable.Range(1,12).Select(x => new GraphQuantityOverTime.GraphPointBase { SeriesName="All",Val=x==12 ? 1300 : x==11 ? 2700 : 1100,
					DateStamp=new DateTime(2002,x,DateTime.DaysInMonth(2002,x)) }).ToList();
				listPoints.Insert(0,new GraphQuantityOverTime.GraphPointBase { SeriesName="All",Val=1500,DateStamp=new DateTime(2003,2,28) });//in no order
				listPoints.Insert(1,new GraphQuantityOverTime.GraphPointBase { SeriesName="All",Val=1500,DateStamp=new DateTime(2003,1,31) });
				graph.GetRawData=() => listPoints;
				graph.BreakdownPref=BreakdownType.none;
				graph.QuickRangePref=QuickRange.allTime;
				graph.GroupByType=System.Windows.Forms.DataVisualization.Charting.IntervalType.Years;
				graph.IsLoading=false;
				WindowRig.CallThis(graph,"FilterData",graph,EventArgs.Empty);
				System.Windows.Forms.DataVisualization.Charting.Chart chart=WindowRig.Get<System.Windows.Forms.DataVisualization.Charting.Chart>(graph,"chart1");
				Assert.AreEqual(expected,string.Join(",",chart.Series.Single().Points.Select(x => x.YValues[0].ToString(System.Globalization.CultureInfo.InvariantCulture))));
			});
		}
		#endregion

		#region Payment plans, unearned income, labels, relationship
		///<summary>12.50 was 12.5 in the total of a clinic.</summary>
		[TestMethod]
		public void PaymentPlans_TheTotalOfTheFamilyBalance_HasItsCents() {
			bool isClinicsOnWas=PrefC.HasClinicsEnabled;
			Prefs.UpdateBool(PrefName.EasyNoClinics,false);
			try {
				Clinic clinic=ClinicT.CreateClinic(Unique("Clinic "));
				Patient patient=PatientT.CreatePatient();
				DataCore.NonQ("UPDATE patient SET BalTotal=12.5 WHERE PatNum="+POut.Long(patient.PatNum));
				PayPlan payPlan=new PayPlan { PatNum=patient.PatNum,Guarantor=patient.PatNum,PayPlanDate=DATE };
				payPlan.PayPlanNum=PayPlans.Insert(payPlan);
				PayPlanChargeT.CreateOne(payPlan.PayPlanNum,patient.PatNum,patient.PatNum,DATE,50,clinicNum:clinic.ClinicNum);
				DataSet dataSet=RpPayPlan.GetPayPlanTable(DATE,DATE,new List<long>(),new List<long> { clinic.ClinicNum },true,DisplayPayPlanType.Both,false,true,false,false);
				Assert.AreEqual("12.50",dataSet.Tables["Total"]!.Select().Single()["famBal"].ToString());
			}
			finally {
				Prefs.UpdateBool(PrefName.EasyNoClinics,!isClinicsOnWas);
			}
		}

		///<summary>Without clinics the date had a time after it.</summary>
		[TestMethod]
		public void UnearnedIncome_LineItemsWithoutClinics_HaveADateWithoutATime() {
			bool isClinicsOnWas=PrefC.HasClinicsEnabled;
			Prefs.UpdateBool(PrefName.EasyNoClinics,true);
			try {
				Patient patient=PatientT.CreatePatient(lName:Unique("Sampleton"));
				DateTime date=new DateTime(DateTime.Today.Year,DateTime.Today.Month,1).AddMonths(-1);
				Payment payment=PaymentT.MakePaymentNoSplits(patient.PatNum,20,date);
				PaySplitT.CreateSplit(0,patient.PatNum,payment.PayNum,0,date,0,0,20,DefT.CreateDefinition(DefCat.PaySplitUnearnedType,Unique("Prepayment ")).DefNum,datePay:date);
				string file="";
				WindowRig.Run(() => {
					using FormRpUnearnedIncome formRpUnearnedIncome=new FormRpUnearnedIncome();
					WindowRig.Call(formRpUnearnedIncome,"FormRpUnearnedIncome_Load");
					WindowRig.Call(formRpUnearnedIncome,"butLineItemOK_Click");
				},formOpen => {
					if(formOpen is OpenPmsDental.ReportingComplex.FormReportComplex) {
						file=OpenPmsTestsShared.ReportPages.PrintSubmitted(WindowRig.Get<OpenPmsDental.ReportingComplex.ReportComplex>(formOpen,"_myReport")).file;
					}
					return false;
				});
				string line=file.Split("\r\n").Single(x => x.Contains(patient.LName));
				Assert.AreEqual(date.ToString("M/d/yyyy",System.Globalization.CultureInfo.InvariantCulture),line.Split('\t')[0].Trim('"'),line);
			}
			finally {
				Prefs.UpdateBool(PrefName.EasyNoClinics,!isClinicsOnWas);
			}
		}

		///<summary>The query failed.</summary>
		[TestMethod]
		public void LaserLabels_NoProviderChosen_IsSaid() {
			List<string> listTexts=WindowRig.Run(() => {
				using FormRpLaserLabels formRpLaserLabels=new FormRpLaserLabels();
				WindowRig.Call(formRpLaserLabels,"FormLaserLabels_Load");
				WindowRig.Get<OpenPmsDental.UI.CheckBox>(formRpLaserLabels,"checkActiveOnly").Checked=true;
				WindowRig.Get<OpenPmsDental.UI.CheckBox>(formRpLaserLabels,"checkAllProviders").Checked=false;
				WindowRig.Get<OpenPmsDental.UI.ListBox>(formRpLaserLabels,"listProviders").ClearSelected();
				WindowRig.Call(formRpLaserLabels,"butOK_Click");
			});
			StringAssert.Contains(string.Join(" | ",listTexts),"At least one provider must be selected.");
		}

		///<summary>In the query windows, readable: a patient without a plan was "Self".</summary>
		[TestMethod]
		public void QueryWindows_WithoutAPlan_ThereIsNoRelationship() {
			using DataTable table=new DataTable();
			table.Columns.Add("PriRelationship");
			table.Columns.Add("SecRelationship");
			table.Rows.Add(((int)Relat.Child).ToString(),"");
			using DataTable tableReadable=FormQuery.MakeReadable(table,null);
			Assert.AreEqual("Child|",string.Join("|",tableReadable.Rows[0].ItemArray));
			const BindingFlags FLAGS=BindingFlags.Static|BindingFlags.Instance|BindingFlags.NonPublic;
			FieldInfo fieldInfo=typeof(FormUserQuery).GetField("_listQueryColumns",FLAGS)!;
			object? columnsWas=fieldInfo.GetValue(null);
			try {
				System.Collections.IList listColumns=(System.Collections.IList)Activator.CreateInstance(fieldInfo.FieldType)!;
				object column=Activator.CreateInstance(fieldInfo.FieldType.GetGenericArguments()[0])!;
				column.GetType().GetField("Name")!.SetValue(column,"SecRelationship");
				listColumns.Add(column);
				fieldInfo.SetValue(null,listColumns);
				MethodInfo methodInfo=typeof(FormUserQuery).GetMethod("ReplaceColumnString",FLAGS)!;
				object formUserQuery=System.Runtime.CompilerServices.RuntimeHelpers.GetUninitializedObject(typeof(FormUserQuery));
				Assert.AreEqual("",methodInfo.Invoke(formUserQuery,new object[] { 0,"" }));
				Assert.AreEqual("Self",methodInfo.Invoke(formUserQuery,new object[] { 0,"0" }));
			}
			finally {
				fieldInfo.SetValue(null,columnsWas);
			}
		}
		#endregion

		#region Names
		///<summary>A patient with only some of the fields filled: null is empty, no pair of quotes and no space at the end.</summary>
		[TestMethod]
		public void Names_OfAPatientWithOnlyTheTwoNames_HaveNoQuotes() {
			Patient patient=new Patient { LName="Example",FName="Ada" };
			Assert.AreEqual("Example, Ada",patient.GetNameLF());
			Assert.AreEqual("Example, Ada",Patients.GetNameLF(patient));
			Assert.AreEqual("Example, Ada",patient.GetNameLFnoPref());
			Assert.AreEqual("Ada Example",patient.GetNameFL());
			Assert.AreEqual("Ada Example",patient.GetNameFLnoPref());
			Assert.AreEqual("Ada Example",patient.GetNameFirstOrPrefL());
			Assert.AreEqual("Ada Example",patient.GetNameFirstOrPrefML());
			Assert.AreEqual("Ada",patient.GetNameFirst());
			Assert.AreEqual("Ada",patient.GetNameFirstOrPreferredOrLast());
			Assert.AreEqual("Ada",Patients.GetSalutation(null,null,"Ada"));
			Assert.AreEqual("Example, Ada ",PatientLogic.GetNameLF("Example","Ada",null,null));
			Assert.AreEqual("Example",new Patient { LName="Example" }.GetNameLF());
			Assert.AreEqual("Example, 'Addie' Ada B",new Patient { LName="Example",FName="Ada",Preferred="Addie",MiddleI="B" }.GetNameLF());
			Assert.AreEqual("Example, 'Addie' Ada B",Patients.GetNameLF(new Patient { LName="Example",FName="Ada",Preferred="Addie",MiddleI="B" }));
		}

		///<summary>The page had an empty pair of quotes for everyone: the preferred name and the middle initial were not read.</summary>
		[TestMethod]
		public void CustomAging_HasThePreferredNameAndTheMiddleInitial() {
			string lName=Unique("Sampleton");
			Patient patient=PatientT.CreatePatient(lName:lName,fName:"Ada");
			DataCore.NonQ("UPDATE patient SET Preferred='Addie',MiddleI='B' WHERE PatNum="+POut.Long(patient.PatNum));
			ProcedureT.CreateProcedure(patient,"D2740",ProcStat.C,"",100,procDate:DATE);
			AgingPat agingPat=RpCustomAging.GetAgingList(new AgingOptions { DateAsOf=DATE.AddDays(1),AgingInc=AgingOptions.AgingInclude.ProcedureFees,FamGroup=AgingOptions.FamilyGrouping.Individual,
				NegativeBalOptions=AgingOptions.NegativeBalAgingOptions.Include,AgeAccount=AgeOfAccount.Any }).Single(x => x.Pat.PatNum==patient.PatNum);
			Assert.AreEqual(lName+", 'Addie' Ada B",agingPat.Pat.GetNameLF());
		}
		#endregion
	}
}
