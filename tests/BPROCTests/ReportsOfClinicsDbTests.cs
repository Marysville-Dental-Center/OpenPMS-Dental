// Reports without a clinic box, and the graphs, show a user who is limited to clinics what belongs to their clinics and what has none (docs/decisions/owner-questions.md, 2026-12-27).
// With the four patients of ReportsOfAllDbTests.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Data;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalGraph;
using OpenPmsDentalGraph.Cache;
using UnitTestsCore;

namespace BPROCTests {
	public partial class ReportsOfAllDbTests {
		///<summary>A day of its own for sums of everything: no other test has rows on it.</summary>
		private static readonly DateTime DATE=new DateTime(2003,3,5);
		private static readonly string[] _arrayNames=ALL.Split(' ');

		private (Userod,string)[] GetUsers() {
			return new[] { (_userodWas,ALL),(_userodLimited,LIMITED),(_userodLimitedNone,LIMITED_NONE) };
		}

		private static void SetText(Form form,string field,string text) {
			WindowRig.Get<Control>(form,field).Text=text;
		}

		private static void SetDates(Form form,string fieldFrom,string fieldTo) {
			SetText(form,fieldFrom,DateTime.Today.ToShortDateString());
			SetText(form,fieldTo,DateTime.Today.ToShortDateString());
		}

		private static void SetToday(Form form,string field) {
			object calendar=WindowRig.Get<object>(form,field);
			calendar.GetType().GetProperty("SelectionStart")!.SetValue(calendar,DateTime.Today);
		}

		///<summary>One carrier with a plan, and every patient its subscriber.</summary>
		private Dictionary<string,InsSub> AddInsurance(string carrierName,string planType) {
			InsPlan insPlan=InsPlanT.CreateInsPlan(CarrierT.CreateCarrier(carrierName).CarrierNum);
			DataCore.NonQ("UPDATE insplan SET PlanType='"+planType+"' WHERE PlanNum="+POut.Long(insPlan.PlanNum));
			Dictionary<string,InsSub> dictInsSubs=new Dictionary<string,InsSub>();
			foreach(string name in _arrayNames) {
				dictInsSubs[name]=InsSubT.CreateInsSub(_dictPatients[name].PatNum,insPlan.PlanNum);
				PatPlanT.CreatePatPlan(1,_dictPatients[name].PatNum,dictInsSubs[name].InsSubNum);
			}
			return dictInsSubs;
		}

		[TestMethod]
		public void ClinicLimit_ByThePatient_Birthdays_InsurancePlans_NewPatients_Prescriptions_DiscountPlans() {
			AddInsurance(_lName,"");
			DiscountPlan discountPlan=DiscountPlanT.CreateDiscountPlan(_lName);
			foreach(string name in _arrayNames) {
				long patNum=_dictPatients[name].PatNum;
				DataCore.NonQ("UPDATE patient SET Birthdate="+POut.Date(DateTime.Today.AddYears(-40))+" WHERE PatNum="+POut.Long(patNum));
				RxPats.Insert(new RxPat { PatNum=patNum,RxDate=DateTime.Today,Drug="Drug A",Sig="",Disp="10",Refills="0",Notes="" });
				DiscountPlanSubT.CreateDiscountPlanSub(patNum,discountPlan.DiscountPlanNum);
			}
			Check(0,() => new FormRpBirthday(),"FormRpBirthday_Load",form => SetDates(form,"validDateFrom","validDateTo"),"butReport_Click");
			Check(0,() => new FormRpInsCo(),"",form => SetText(form,"textBoxCarrier",_lName));
			Check(0,() => new FormRpNewPatients(),"FormNewPatients_Load",form => SetDates(form,"textDateFrom","textDateTo"));
			Check(0,() => new FormRpPrescriptions(),"",form => {
				WindowRig.Get<RadioButton>(form,"radioPatient").Checked=true;
				SetText(form,"textBoxInput",_lName);
			});
			Check(0,() => new FormRpDiscountPlan(),"",form => SetText(form,"textDescription",_lName));
		}

		[TestMethod]
		public void ClinicLimit_ByTheRow_Capitation_FinanceCharges_PpoWriteoffs() {
			string carrierPpo=Unique("Ppo ");
			Dictionary<string,InsSub> dictInsSubs=AddInsurance(_lName,"c");
			Dictionary<string,InsSub> dictInsSubsPpo=AddInsurance(carrierPpo,"p");
			long adjType=DefT.CreateDefinition(DefCat.AdjTypes,Unique("Finance "),"+").DefNum;
			foreach(string name in _arrayNames) {
				long patNum=_dictPatients[name].PatNum;
				ClaimProc claimProc=ClaimProcT.CreateClaimProc(patNum,_dictProcedures[name].ProcNum,dictInsSubs[name].PlanNum,dictInsSubs[name].InsSubNum,DateTime.Today,
					cps:ClaimProcStatus.CapComplete);
				Set("claimproc","ClaimProcNum",claimProc.ClaimProcNum,name);
				claimProc=ClaimProcT.CreateClaimProc(patNum,_dictProcedures[name].ProcNum,dictInsSubsPpo[name].PlanNum,dictInsSubsPpo[name].InsSubNum,DateTime.Today,
					cps:ClaimProcStatus.Received);
				Set("claimproc","ClaimProcNum",claimProc.ClaimProcNum,name);
				DataCore.NonQ("UPDATE claimproc SET FeeBilled=100,WriteOff=10,ClaimNum="+POut.Long(patNum)+",DateCP="+POut.Date(DateTime.Today)
					+" WHERE ClaimProcNum="+POut.Long(claimProc.ClaimProcNum));
				DataCore.NonQ("INSERT INTO claimsnapshot (ProcNum,ClaimType,Writeoff,InsPayEst,Fee,DateTEntry,ClaimProcNum,SnapshotTrigger) VALUES("
					+POut.Long(claimProc.ProcNum)+",'P',10,0,100,"+POut.DateT(DateTime.Today.AddHours(9))+","+POut.Long(claimProc.ClaimProcNum)+",0)");
				Set("adjustment","AdjNum",AdjustmentT.MakeAdjustment(patNum,5,DateTime.Today,DateTime.Today,adjType:adjType).AdjNum,name);
			}
			Check(0,() => new FormRpCapitation(),"FormRpCapitation_Load",form => {
				SetDates(form,"textDateStart","textDateEnd");
				SetText(form,"textCarrier",_lName);
			});
			long adjTypeWas=PrefC.GetLong(PrefName.FinanceChargeAdjustmentType);
			try {
				Prefs.UpdateLong(PrefName.FinanceChargeAdjustmentType,adjType);
				Check(0,() => new FormRpFinanceCharge(),"FormRpFinanceCharge_Load",form => {
					SetDates(form,"textDateFrom","textDateTo");
					WindowRig.Get<OpenPmsDental.UI.CheckBox>(form,"checkAllBilling").Checked=true;
				});
			}
			finally {
				Prefs.UpdateLong(PrefName.FinanceChargeAdjustmentType,adjTypeWas);
			}
			foreach(string radio in new[] { "radioWriteoffInsPayDate","radioWriteoffProcDate","radioWriteoffClaimDate" }) {
				void Choose(Form form) {
					SetToday(form,"date1");
					SetToday(form,"date2");
					SetText(form,"textCarrier",carrierPpo);
					WindowRig.Get<RadioButton>(form,radio).Checked=true;
				}
				Check(0,() => new FormRpPPOwriteoffs(),"FormRpPPOwriteoffs_Load",form => {
					Choose(form);
					WindowRig.Get<RadioButton>(form,"radioIndividual").Checked=true;
				});
				foreach((Userod userod,string names) in GetUsers()) {
					string row=GetRows(userod,() => new FormRpPPOwriteoffs(),"FormRpPPOwriteoffs_Load",form => {
						Choose(form);
						WindowRig.Get<RadioButton>(form,"radioGroup").Checked=true;
					}).Single(x => x.StartsWith(carrierPpo));
					Assert.AreEqual(100d*names.Split(' ').Length,PIn.Double(row.Split('|')[1]),radio+": "+row);
				}
			}
		}

		[TestMethod]
		public void ClinicLimit_ReferralAnalysis_CountsTheProceduresOfTheClinics() {
			Referral referral=ReferralT.CreateReferralWithoutRefAttach(0,lName:_lName,fName:"Ref");
			foreach(string name in _arrayNames) {
				RefAttaches.Insert(new RefAttach { PatNum=_dictPatients[name].PatNum,ReferralNum=referral.ReferralNum,RefType=ReferralType.RefFrom,RefDate=DateTime.Today });
			}
			foreach((Userod userod,string names) in GetUsers()) {
				string row=GetRows(userod,() => new FormRpReferralAnalysis(),"FormReferralAnalysis_Load").Single(x => x.Contains(_lName));
				Assert.AreEqual(names.Split(' ').Length.ToString(),row.Split('|')[2],row);
			}
		}

		[TestMethod]
		public void ClinicLimit_ReceivablesBreakdown_EveryPart_AndEveryCreditOfAPaymentPlan() {
			int versionWas=PrefC.GetInt(PrefName.PayPlansVersion);
			try {
				Prefs.UpdateInt(PrefName.PayPlansVersion,(int)PayPlanVersions.AgeCreditsAndDebits);
				foreach(string name in _arrayNames) {
					long patNum=_dictPatients[name].PatNum;
					Procedure procedure=ProcedureT.CreateProcedure(_dictPatients[name],_procCode,ProcStat.C,"",100,DATE);
					Set("procedurelog","ProcNum",procedure.ProcNum,name);
					Set("adjustment","AdjNum",AdjustmentT.MakeAdjustment(patNum,5,DATE,DATE).AdjNum,name);
					foreach((ClaimProcStatus claimProcStatus,double writeOff) in new[] { (ClaimProcStatus.CapComplete,3d),(ClaimProcStatus.Received,7d) }) {
						ClaimProc claimProc=ClaimProcT.CreateClaimProc(patNum,0,0,0,DATE,cps:claimProcStatus);
						Set("claimproc","ClaimProcNum",claimProc.ClaimProcNum,name);
						DataCore.NonQ("UPDATE claimproc SET InsPayAmt=10,WriteOff="+POut.Double(writeOff)+",DateCP="+POut.Date(DATE)+",ProcDate="+POut.Date(DATE)
							+" WHERE ClaimProcNum="+POut.Long(claimProc.ClaimProcNum));
					}
					Payment payment=PaymentT.MakePaymentNoSplits(patNum,15,DATE);
					Set("paysplit","SplitNum",PaySplitT.CreateSplit(0,patNum,payment.PayNum,0,DATE,0,0,15,0,datePay:DATE).SplitNum,name);
					PayPlan payPlan=PayPlanT.CreatePayPlanNoCharges(patNum,100,DATE);
					foreach((PayPlanChargeType payPlanChargeType,double principal) in new[] { (PayPlanChargeType.Debit,30d),(PayPlanChargeType.Credit,40d) }) {
						PayPlanCharges.Insert(new PayPlanCharge { PayPlanNum=payPlan.PayPlanNum,PatNum=patNum,Guarantor=patNum,ChargeDate=DATE,Principal=principal,
							ChargeType=payPlanChargeType,Note="" });
					}
					Set("payplancharge","PayPlanNum",payPlan.PayPlanNum,name);
					PayPlanLinkT.CreatePayPlanLink(payPlan.PayPlanNum,procedure.ProcNum,PayPlanLinkType.Procedure,25);
				}
				foreach((Userod userod,string names) in GetUsers()) {
					List<string> listSums=new List<string>();
					foreach(string table in new[] { "TableCharge","TablePayPlanCharge","TableCapWriteoff","TableInsWriteoff","TablePay","TableIns","TableAdj","TableProduction",
						"TablePayPlanCredit","TablePayPlanCreditDynamic" })
					{
						foreach(bool isWriteoffPay in new[] { true,false }) {
							DataTable tableOfDay=RpReceivablesBreakdown.GetRecvBreakdownTable(DATE,new List<long>(),isWriteoffPay,true,"2003-03-01","2003-03-06","2003-03-05",table,
								Clinics.GetClinicNumsOfAll(userod));
							string column=tableOfDay.Columns.Contains("Amt") ? "Amt" : tableOfDay.Columns[1].ColumnName;
							double sum=tableOfDay.Rows.Cast<DataRow>().Sum(x => PIn.Double(x[column].ToString()));
							listSums.Add(table+" "+sum/names.Split(' ').Length);
						}
					}
					Assert.AreEqual("TableCharge 35, TablePayPlanCharge 30, TableCapWriteoff 3, TableInsWriteoff 7, TablePay 15, TableIns 20, TableAdj 5, TableProduction 100, "
						+"TablePayPlanCredit 40, TablePayPlanCreditDynamic 25",string.Join(", ",listSums.Distinct()),names);
				}
			}
			finally {
				Prefs.UpdateInt(PrefName.PayPlansVersion,versionWas);
			}
			//the window: the provider of the first patient, whose clinic only one of the limited users has
			foreach((Userod userod,string names) in GetUsers()) {
				List<string> listRows=GetRows(userod,() => new FormRpReceivablesBreakdown(),"FormRpReceivablesBreakdown_Load",form => {
					SetToday(form,"date1");
					OpenPmsDental.UI.ListBox listProv=WindowRig.Get<OpenPmsDental.UI.ListBox>(form,"listProv");
					listProv.ClearSelected();
					listProv.SetSelected(WindowRig.Get<List<Provider>>(form,"_listProvs").FindIndex(x => x.ProvNum==_dictProvNums["Own"])+1);
				});
				Assert.AreEqual(names!=LIMITED_NONE,listRows.Any(x => x.Split('|').Any(y => decimal.TryParse(y,out decimal amount) && amount==100)),names+": "+string.Join("; ",listRows));
			}
		}

		[TestMethod]
		public void ClinicLimit_RawReports_Patients_PatientNotes_PopulationData() {
			long adjType=DefT.CreateDefinition(DefCat.AdjTypes,Unique("Broken "),"+").DefNum;
			foreach(string name in _arrayNames) {
				long patNum=_dictPatients[name].PatNum;
				DataCore.NonQ("UPDATE patient SET AddrNote='"+_lName+"',ApptModNote='"+_lName+"',County='"+_lName+" "+name+"' WHERE PatNum="+POut.Long(patNum));
				Set("adjustment","AdjNum",AdjustmentT.MakeAdjustment(patNum,5,DateTime.Today,DateTime.Today,adjType:adjType).AdjNum,name);
			}
			Check(0,() => new FormRpPatients(),"",form => {
				OpenPmsDental.UI.ListBox listPatientSelect=WindowRig.Get<OpenPmsDental.UI.ListBox>(form,"listPatientSelect");
				foreach(string field in new[] { "LName","FName" }) {
					listPatientSelect.SetSelected(Enumerable.Range(0,listPatientSelect.Items.Count).Single(x => (string)listPatientSelect.Items.GetObjectAt(x)==field));
				}
				WindowRig.Call(form,"CreateSQL");
			});
			Check(0,() => new FormSearchPatNotes(),"",form => SetText(form,"textPharse",_lName));
			Check(0,() => new FormRpPHRawPop(),"FormRpPHRawPop_Load",form => {
				SetToday(form,"date1");
				SetToday(form,"date2");
				WindowRig.Get<OpenPmsDental.UI.ListBox>(form,"listAdjType").SetAll(true);
			});
		}

		[TestMethod]
		public void ClinicLimit_LaserLabels_AndAllProvidersIsEverybody() {
			foreach(string name in _arrayNames) {
				DataCore.NonQ("UPDATE patient SET Birthdate="+POut.Date(DateTime.Today.AddYears(-40))+" WHERE PatNum="+POut.Long(_dictPatients[name].PatNum));
			}
			foreach((Userod userod,string names) in GetUsers()) {
				foreach(string kind in new[] { "patients","families","birthdays" }) {
					string found="";
					Security.CurUser=userod;
					try {
						WindowRig.Run(() => {
							using FormRpLaserLabels formRpLaserLabels=new FormRpLaserLabels();
							WindowRig.Call(formRpLaserLabels,"FormLaserLabels_Load");
							SetText(formRpLaserLabels,"textStartName",_lName);
							SetText(formRpLaserLabels,"textEndName",_lName+"z");
							WindowRig.Get<OpenPmsDental.UI.CheckBox>(formRpLaserLabels,"checkActiveOnly").Checked=true;
							WindowRig.Get<OpenPmsDental.UI.CheckBox>(formRpLaserLabels,"checkBirthdayActive").Checked=true;
							WindowRig.Get<OpenPmsDental.UI.CheckBox>(formRpLaserLabels,"checkGroupByFamily").Checked=kind=="families";
							SetDates(formRpLaserLabels,"textBirthdayFrom","textBirthdayTo");
							object tabLabelSetup=WindowRig.Get<object>(formRpLaserLabels,"tabLabelSetup");
							tabLabelSetup.GetType().GetProperty("SelectedIndex")!.SetValue(tabLabelSetup,kind=="birthdays" ? 3 : 0);
							WindowRig.Call(formRpLaserLabels,"butOK_Click");
							found=GetNames(WindowRig.Get<DataTable>(formRpLaserLabels,"AddrTable").Rows.Cast<DataRow>().Select(x => string.Join("|",x.ItemArray)).ToList());
						});
					}
					finally {
						Security.CurUser=_userodWas;
					}
					Assert.AreEqual(names,found,kind);
				}
			}
		}

		///<summary>The names in the grid of a window that shows the patients as text.</summary>
		private string GetNamesOfGrid(Userod userod,Func<Form> funcNew,string load,Action<Form>? actionChoose=null) {
			string names="";
			Security.CurUser=userod;
			try {
				WindowRig.Run(() => {
					using Form form=funcNew();
					WindowRig.Call(form,load);
					actionChoose?.Invoke(form);
					names=GetNames(WindowRig.Get<GridOD>(form,"gridMain").ListGridRows.Cast<GridRow>().Select(x => string.Join("|",x.Cells.Cast<GridCell>().Select(y => y.Text))).ToList());
				});
			}
			finally {
				Security.CurUser=_userodWas;
			}
			return names;
		}

		[TestMethod]
		public void ClinicLimit_ReferredProcedures_PatientLists_AndExportOfPatients() {
			Referral referral=ReferralT.CreateReferralWithoutRefAttach(0,lName:Unique("Specialist "),fName:"Ref");
			foreach(string name in _arrayNames) {
				RefAttaches.Insert(new RefAttach { PatNum=_dictPatients[name].PatNum,ReferralNum=referral.ReferralNum,RefType=ReferralType.RefTo,RefDate=DateTime.Today,
					ProcNum=_dictProcedures[name].ProcNum,Note="" });
				DataCore.NonQ("UPDATE patient SET Birthdate="+POut.Date(DateTime.Today.AddYears(-57))+" WHERE PatNum="+POut.Long(_dictPatients[name].PatNum));
			}
			foreach((Userod userod,string names) in GetUsers()) {
				Assert.AreEqual(names,GetNamesOfGrid(userod,() => new FormReferralProcTrack(),"FormReferralProcTrack_Load",form => {
					CollectionAssert.AreEqual(WindowRig.Get<DataTable>(form,"_tableReferrals").Rows.Cast<DataRow>().Select(x => PIn.Long(x["PatNum"].ToString())).ToList(),
						WindowRig.Get<List<RefAttach>>(form,"_listRefAttaches").Select(x => x.PatNum).ToList(),"a row opens its own referral");
				}),"referred procedures");
				Assert.AreEqual(names,GetNamesOfGrid(userod,() => new FormPatListResultsEHR2014(new List<EhrPatListElement2014> {
					new EhrPatListElement2014 { Restriction=EhrRestrictionType.Birthdate,Operand=EhrOperand.Equals,CompareString="57" } }),"FormPatListResults_Load"),"patient list");
				List<string> listClinics=new List<string>();
				Assert.AreEqual(names,GetNamesOfGrid(userod,() => new FormEhrPatientExport(),"FormEhrPatientExport_Load",form => {
					listClinics.AddRange(WindowRig.Get<System.Windows.Forms.ComboBox>(form,"comboClinic").Items.Cast<object>().Select(x => x.ToString()!));
					SetText(form,"textLName",_lName);
					WindowRig.Call(form,"butSearch_Click");
				}),"export");
				string abbrOwn=Clinics.GetAbbr(_dictClinicNums["Own"]);
				string abbrOther=Clinics.GetAbbr(_dictClinicNums["Oth"]);
				Assert.AreEqual((names!=LIMITED_NONE,names==ALL),(listClinics.Contains(abbrOwn),listClinics.Contains(abbrOther)),"the clinics to choose from");
			}
		}

		[TestMethod]
		public void ClinicLimit_EligibilityFile_ByThePatient_AndEncounterFile_ByTheAppointment() {
			AddInsurance("noah","");
			Def def=DefT.CreateDefinition(DefCat.PaymentTypes,"NOAH");
			string folder=Directory.CreateTempSubdirectory("BPROCTests").FullName;
			try {
				foreach(string name in _arrayNames) {
					Appointment appointment=AppointmentT.CreateAppointment(_dictPatients[name].PatNum,DateTime.Today.AddDays(-1).AddHours(9),0,0,aptStatus:ApptStatus.Complete);
					Set("appointment","AptNum",appointment.AptNum,name);
					Procedure procedure=ProcedureT.CreateProcedure(_dictPatients[name],"D0120",ProcStat.C,"",50,DateTime.Today.AddDays(-1));
					DataCore.NonQ("UPDATE procedurelog SET AptNum="+POut.Long(appointment.AptNum)+" WHERE ProcNum="+POut.Long(procedure.ProcNum));
				}
				foreach((Userod userod,string names) in GetUsers()) {
					foreach((Func<Form> funcNew,string kind) in new (Func<Form>,string)[] { (() => new FormRpArizonaPrimaryCareEligibility(),"Eligibility"),
						(() => new FormRpArizonaPrimaryCareEncounter(),"Encounter") })
					{
						string log="";
						Security.CurUser=userod;
						try {
							WindowRig.Run(() => {
								using Form form=funcNew();
								WindowRig.Get<DateTimePicker>(form,"dateTimeFrom").Value=DateTime.Today.AddDays(-2);
								WindowRig.Get<DateTimePicker>(form,"dateTimeTo").Value=DateTime.Today;
								SetText(form,"text"+kind+"Folder",folder);
								SetText(form,"text"+kind+"File",Guid.NewGuid().ToString("N")+".txt");
								WindowRig.Call(form,"butRun_Click");
								log=WindowRig.Get<Control>(form,"textLog").Text;//every patient of the file lacks something, which the log says
							});
						}
						finally {
							Security.CurUser=_userodWas;
						}
						Assert.AreEqual(names,string.Join(" ",_arrayNames.Where(x => System.Text.RegularExpressions.Regex.IsMatch(log,@"\b"+_dictPatients[x].PatNum+@"\b"))),kind+": "+log);
					}
				}
			}
			finally {
				DataCore.NonQ("DELETE FROM definition WHERE DefNum="+POut.Long(def.DefNum));
				Directory.Delete(folder,recursive:true);
			}
		}

		[TestMethod]
		public void ClinicLimit_DentalSealantMeasure_IsForAllClinicsTogether() {
			foreach((Userod userod,string names) in GetUsers()) {
				Security.CurUser=userod;
				try {
					List<string> listTexts=WindowRig.Run(() => FormReportsMore.OpenReportHelper(new DisplayReport { InternalName="ODDentalSealantMeasure" },DateTime.Today,doValidatePerm:false));
					Assert.AreEqual(names!=ALL,listTexts.Single().Contains("not available to a user who is limited to some clinics"),names);
				}
				finally {
					Security.CurUser=_userodWas;
				}
			}
		}

		#region Graphs
		private static DashboardFilter GetFilter(List<long> listClinicNums) {
			return new DashboardFilter { DateFrom=DATE,DateTo=DATE,UseDateFilter=true,UseProvFilter=false,ListClinicNums=listClinicNums };
		}

		[TestMethod]
		public void ClinicLimit_EveryGraph() {
			long adjType=DefT.CreateDefinition(DefCat.AdjTypes,Unique("Broken "),"+").DefNum;
			foreach(string name in _arrayNames) {
				long patNum=_dictPatients[name].PatNum;
				foreach(string code in new[] { _procCode,"D9986" }) {
					Set("procedurelog","ProcNum",ProcedureT.CreateProcedure(_dictPatients[name],code,ProcStat.C,"",100,DATE).ProcNum,name);
				}
				Set("adjustment","AdjNum",AdjustmentT.MakeAdjustment(patNum,5,DATE,DATE,adjType:adjType).AdjNum,name);
				Set("appointment","AptNum",AppointmentT.CreateAppointment(patNum,DATE.AddHours(9),0,0,aptStatus:ApptStatus.Broken).AptNum,name);
				Payment payment=PaymentT.MakePaymentNoSplits(patNum,15,DATE);
				Set("paysplit","SplitNum",PaySplitT.CreateSplit(0,patNum,payment.PayNum,0,DATE,0,0,15,0,datePay:DATE).SplitNum,name);
				ClaimProc claimProc=ClaimProcT.CreateClaimProc(patNum,0,0,0,DATE,cps:ClaimProcStatus.Received);
				Set("claimproc","ClaimProcNum",claimProc.ClaimProcNum,name);
				DataCore.NonQ("UPDATE claimproc SET InsPayAmt=10,WriteOff=7,ClaimPaymentNum=1,DateCP="+POut.Date(DATE)+",ProcDate="+POut.Date(DATE)
					+" WHERE ClaimProcNum="+POut.Long(claimProc.ClaimProcNum));
			}
			object[] arrayCaches=new object[] { new DashboardCacheNewPatient(),new DashboardCacheCompletedProc(),new DashboardCacheWriteoff(),new DashboardCacheAdjustment(),
				new DashboardCachePaySplit(),new DashboardCacheClaimPayment(),new DashboardCacheBrokenAppt(),new DashboardCacheBrokenProcedure(),new DashboardCacheBrokenAdj() };
			foreach((Userod userod,string names) in GetUsers()) {
				foreach(object cache in arrayCaches) {
					string command=(string)cache.GetType().GetMethod("GetCommand",BindingFlags.Instance|BindingFlags.NonPublic)!
						.Invoke(cache,new object[] { GetFilter(Clinics.GetClinicNumsOfAll(userod)) })!;
					List<long> listClinicNums=Reports.GetTable(command).Rows.Cast<DataRow>().Select(x => PIn.Long(x["ClinicNum"].ToString())).Distinct().ToList();
					Assert.AreEqual(names,string.Join(" ",_arrayNames.Where(x => listClinicNums.Contains(_dictClinicNums[x]))),cache.GetType().Name);
					if(names!=ALL) {
						Assert.AreEqual(0,listClinicNums.Except(names.Split(' ').Select(x => _dictClinicNums[x])).Count(),cache.GetType().Name);
					}
				}
			}
		}

		private class ClinicPoint {
			public string Clinics="";
		}

		private class ClinicPoints:DashboardCacheBase<ClinicPoint> {
			public int CountReadings;

			protected override List<ClinicPoint> GetCache(DashboardFilter dashboardFilter) {
				CountReadings++;
				return new List<ClinicPoint> { new ClinicPoint { Clinics=string.Join(",",dashboardFilter.ListClinicNums) } };
			}
		}

		[TestMethod]
		public void Graph_ForOtherClinics_IsReadAgain_AndForTheSameOnesItIsNot() {
			ClinicPoints clinicPoints=new ClinicPoints();
			foreach((long[] arrayClinicNums,string expected) in new[] { (new long[0]," 1"),(new long[0]," 1"),(new long[] { 5,0 },"5,0 2"),(new long[] { 0,5 },"5,0 2"),
				(new long[] { 0 },"0 3"),(new long[0]," 4") })
			{
				clinicPoints.Run(GetFilter(arrayClinicNums.ToList()),invalidateFirst:false);
				Assert.AreEqual(expected,clinicPoints.Cache.Single().Clinics+" "+clinicPoints.CountReadings);
			}
		}

		///<summary>The settings of a graph are stored for every user, and reading them makes a filter: the clinics of who stored them are neither written nor taken over.</summary>
		[TestMethod]
		public void Graph_StoredSettings_HaveNoClinics_AndChangeNobodysClinics() {
			List<long> listClinicNumsWas=DashboardCache.ListClinicNums;
			try {
				DashboardCache.ListClinicNums=new List<long> { 5,0 };
				string json=Newtonsoft.Json.JsonConvert.SerializeObject(new OpenPmsDentalGraph.ODGraphSettingsBase { DateFrom=DATE,DateTo=DATE });
				StringAssert.Contains(json,"\"Filter\"");
				Assert.IsFalse(json.Contains("ListClinicNums"),json);
				OpenPmsDentalGraph.ODGraphSettingsBase.Deserialize("{\"Filter\":{\"ListClinicNums\":[7,8]}}");
				CollectionAssert.AreEqual(new long[] { 5,0 },DashboardCache.ListClinicNums);
				DashboardFilter dashboardFilter=new DashboardFilter();
				dashboardFilter.ListClinicNums.Add(9);
				CollectionAssert.AreEqual(new long[] { 5,0 },DashboardCache.ListClinicNums);
			}
			finally {
				DashboardCache.ListClinicNums=listClinicNumsWas;
			}
		}

		[TestMethod]
		public void AccountsReceivableGraph_IsForThePermissionForAllProvidersAndForAllClinics() {
			List<long> listClinicNumsWas=DashboardCache.ListClinicNums;
			bool useProvFilterWas=DashboardCache.UseProvFilter;
			try {
				foreach((List<long> listClinicNums,bool useProvFilter,bool isShown) in new[] { (new List<long>(),false,true),(new List<long> { 0 },false,false),(new List<long>(),true,false) }) {
					DashboardCache.ListClinicNums=listClinicNums;
					DashboardCache.UseProvFilter=useProvFilter;
					Assert.AreEqual(isShown,DashboardCache.IsAccountsReceivableShown);
					if(!isShown) {
						List<DashboardAR> listDashboardARs=(List<DashboardAR>)typeof(DashboardCacheAR).GetMethod("GetCache",BindingFlags.Instance|BindingFlags.NonPublic)!
							.Invoke(new DashboardCacheAR(),new object[] { new DashboardFilter { DateFrom=DATE,DateTo=DATE } })!;
						Assert.AreEqual(0,listDashboardARs.Count);
					}
					WindowRig.Run(() => {
						using GraphQuantityOverTimeFilter graphAR=new GraphQuantityOverTimeFilter(DashboardCellType.AccountsReceivableGraph);
						Assert.AreEqual(!isShown,graphAR.Controls.ContainsKey("labelNotShown"));
						Assert.AreEqual(isShown,WindowRig.Get<System.Windows.Forms.SplitContainer>(graphAR,"splitContainer").Visible,"The reason stands alone, without the empty box.");
						using GraphQuantityOverTimeFilter graphIncome=new GraphQuantityOverTimeFilter(DashboardCellType.IncomeGraph);
						Assert.IsFalse(graphIncome.Controls.ContainsKey("labelNotShown"));
					});
				}
			}
			finally {
				DashboardCache.ListClinicNums=listClinicNumsWas;
				DashboardCache.UseProvFilter=useProvFilterWas;
			}
		}

		[TestMethod]
		public void GraphicReports_TakeTheClinicsOfTheUser() {
			List<long> listClinicNumsWas=DashboardCache.ListClinicNums;
			try {
				foreach((Userod userod,string names) in GetUsers()) {
					Security.CurUser=userod;
					WindowRig.Run(() => {
						using FormDashboardEditTab formDashboardEditTab=new FormDashboardEditTab(0,false);
					});
					CollectionAssert.AreEquivalent(names==ALL ? new List<long>() : names.Split(' ').Select(x => _dictClinicNums[x]).ToList(),DashboardCache.ListClinicNums);
				}
			}
			finally {
				Security.CurUser=_userodWas;
				DashboardCache.ListClinicNums=listClinicNumsWas;
			}
		}

		///<summary>A user without tabs of their own: each default tab is built once, and is the same as when they are added one after the other, which built the first three times and read everything again.</summary>
		[TestMethod]
		public void GraphicReports_TheDefaultTabsAreBuiltOnce() {
			List<long> listClinicNumsWas=DashboardCache.ListClinicNums;
			try {
				WindowRig.Run(() => {
					using FormDashboardEditTab formDashboardEditTab=new FormDashboardEditTab(0,false) { IsEditMode=false };
					DashboardTabCtrl dashboardTabCtrl=WindowRig.Get<DashboardTabCtrl>(formDashboardEditTab,"dashboardTabControl");
					System.Windows.Forms.TabControl tabControl=WindowRig.Get<System.Windows.Forms.TabControl>(dashboardTabCtrl,"tabControl");
					int countAdded=0;
					tabControl.ControlAdded+=(sender,e) => countAdded++;
					string AddTabs(Action action) {
						while(tabControl.TabCount>0) {
							tabControl.TabPages.RemoveAt(0);
						}
						countAdded=0;
						action();
						dashboardTabCtrl.GetDashboardLayout(out List<DashboardLayout> listDashboardLayouts);
						return string.Join("\r\n",listDashboardLayouts.Select(x => x.DashboardTabName+" "+x.DashboardTabOrder+" "+x.DashboardRows+" "+x.DashboardColumns+": "
							+string.Join("; ",x.Cells.OrderBy(y => y.CellRow).ThenBy(y => y.CellColumn).Select(y => y.CellRow+" "+y.CellColumn+" "+y.CellType+" "+y.CellSettings))));
					}
					string tabs=AddTabs(() => dashboardTabCtrl.AddDefaultTabs(GroupingOptionsCtrl.Grouping.clinic,GroupingOptionsCtrl.Grouping.provider));
					Assert.AreEqual(3,countAdded);
					Assert.IsFalse(dashboardTabCtrl.HasUnsavedChanges);
					Assert.AreEqual(AddTabs(() => {
						dashboardTabCtrl.AddDefaultsTabPractice(false);
						dashboardTabCtrl.AddDefaultsTabByGrouping(false,GroupingOptionsCtrl.Grouping.clinic);
						dashboardTabCtrl.AddDefaultsTabByGrouping(false,GroupingOptionsCtrl.Grouping.provider);
					}),tabs);
				});
			}
			finally {
				DashboardCache.ListClinicNums=listClinicNumsWas;
			}
		}
		#endregion
	}
}
