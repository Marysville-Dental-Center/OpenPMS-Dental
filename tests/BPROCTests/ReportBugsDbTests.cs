// The reports: a search text with an apostrophe, and the amounts and lists of the treatment reports. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Windows.Forms;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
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
			DataTable table=RpProdInc.GetProviderDataForClinics(date,date,listProviders,new List<Clinic>(),true,true,false,PPOWriteoffDateCalc.ProcDate).Tables["Total"];
			Assert.AreEqual(1230d,table.Select().Sum(x => PIn.Double(x["Production"].ToString())));
			Assert.AreEqual(123d,table.Select().Sum(x => PIn.Double(x["Adjustments"].ToString())));
			Assert.AreEqual(456d,table.Select().Sum(x => PIn.Double(x["Ins Income"].ToString())));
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
			}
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
			Userod userodHidden=UserodT.CreateUser(isHidden:true);
			CreatePresented(patient,userodShown.UserNum,100);
			CreatePresented(patient,userodHidden.UserNum,40);
			CreatePresented(patient,0,7);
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
	}
}
