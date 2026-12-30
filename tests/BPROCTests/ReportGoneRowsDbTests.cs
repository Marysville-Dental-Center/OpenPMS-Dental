// Rows that point at something that is gone (an old patient, plan, subscription or adjustment type that was removed from the database): they stay in the reports, with their money and without the
// name. The rows are those of ReportNamesDbTests: each report is read, then the patient (or the plan, or the type) is removed, and it is read again: as many rows, the same sums.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Data;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDentalBusiness;
using UnitTestsCore;
using GridOD=OpenPmsDental.UI.GridOD;

namespace BPROCTests {
	public partial class ReportNamesDbTests {
		private static readonly DateTime TODAY=DateTime.Today;
		///<summary>The clinics that the reports are asked for: none without clinics.</summary>
		private List<long> _listClinicNums=new List<long>();

		private long GetPatNum(string end) {
			return PIn.Long(DataCore.GetScalar("SELECT PatNum FROM patient WHERE LName='"+POut.String(_lName+end)+"'"));
		}

		private static DataTable ToTable<T>(IEnumerable<T> listRows,params (string name,Func<T,object> funcGet)[] arrayColumns) {
			DataTable table=new DataTable();
			foreach((string name,Func<T,object> _) in arrayColumns) {
				table.Columns.Add(name);
			}
			foreach(T row in listRows) {
				table.Rows.Add(arrayColumns.Select(x => x.funcGet(row)).ToArray());
			}
			return table;
		}

		private DataTable GetOutstanding(RpOutstandingIns.DateFilterBy dateFilterBy,RpOutstandingIns.PreauthOptions preauthOption,string carrierName) {
			return ToTable(RpOutstandingIns.GetOutInsClaims(NONE,TODAY,TODAY,preauthOption,_listClinicNums,carrierName,NONE,dateFilterBy),("Patient",x => x.GetPatName()),("Subscriber",x => x.SubName),
				("Carrier",x => x.CarrierName),("PatNum",x => x.PatNum),("ClaimNum",x => x.ClaimNum),("Amount",x => x.ClaimFee));
		}

		private static DataTable GetUnfinalized(string carrierName) {
			return ToTable(RpUnfinalizedInsPay.GetUnfinalizedInsPay(carrierName),("Patient",x => x.PatientName),("PatNum",x => x.PatientCur.PatNum),("Carrier",x => x.CarrierCur.CarrierName),
				("Amount",x => x.Amount));
		}

		///<summary>Every report with an amount on a row of a patient, each way in which it can be run.</summary>
		private List<(string report,Func<DataTable> funcTable)> GetReportsOfPatients() {
			bool isClinicsOn=_listClinicNums.Count>0;
			List<(string,Func<DataTable>)> listReports=new List<(string,Func<DataTable>)> {
				("Adjustments, all types",() => RpAdjSheet.GetAdjTable(TODAY,TODAY,NONE,_listClinicNums,new List<string>(),false,isClinicsOn)),
				("Adjustments, one type",() => RpAdjSheet.GetAdjTable(TODAY,TODAY,NONE,_listClinicNums,new List<string> { _adjType.ToString() },false,isClinicsOn)),
				("Broken Appointments, by adjustment",() => RpBrokenAppointments.GetBrokenApptTable(TODAY,TODAY,NONE,_listClinicNums,new List<long> { _adjType },BrokenApptProcedure.None,false,false,false,true,
					isClinicsOn)),
				("Finance Charges",() => RpFinanceCharge.GetFinanceChargeTable(TODAY,TODAY,_adjType,NONE,NONE,_listClinicNums)),
				("Hidden Payment Splits",() => RpHiddenPaySplits.GetReportData(NONE,new List<long> { _unearnedTypeHidden },_listClinicNums,isClinicsOn,TODAY,TODAY)),
				("Procedures",() => RpProcSheet.GetProceduresTable(TODAY,TODAY,NONE,_listClinicNums,"",false,true,isClinicsOn)),
				("Unfinalized Insurance Payments",() => GetUnfinalized("")),
				("Unfinalized Insurance Payments, of a carrier",() => GetUnfinalized(_carrierName))
			};
			foreach(BrokenApptProcedure brokenApptOption in new[] { BrokenApptProcedure.Missed,BrokenApptProcedure.Both }) {
				listReports.Add(("Broken Appointments, by procedure, "+brokenApptOption,
					() => RpBrokenAppointments.GetBrokenApptTable(TODAY,TODAY,NONE,_listClinicNums,NONE,brokenApptOption,false,true,false,false,isClinicsOn)));
			}
			foreach(RpOutstandingIns.DateFilterBy dateFilterBy in Enum.GetValues<RpOutstandingIns.DateFilterBy>()) {
				foreach(RpOutstandingIns.PreauthOptions preauthOption in new[] { RpOutstandingIns.PreauthOptions.IncludingPreauths,RpOutstandingIns.PreauthOptions.ExcludingPreauths }) {
					foreach(string carrierName in new[] { "",_carrierName }) {
						listReports.Add(("Outstanding Insurance Claims, "+dateFilterBy+", "+preauthOption+", "+(carrierName==""?"every":"one")+" carrier",() => GetOutstanding(dateFilterBy,preauthOption,carrierName)));
					}
				}
			}
			foreach(PPOWriteoffDateCalc dateCalc in new[] { PPOWriteoffDateCalc.InsPayDate,PPOWriteoffDateCalc.ProcDate,PPOWriteoffDateCalc.ClaimPayDate }) {
				listReports.Add(("PPO Write-offs, "+dateCalc,() => RpPPOwriteoff.GetWriteoffTable(TODAY,TODAY,true,_carrierName,dateCalc,_listClinicNums)));
			}
			foreach(DisplayPayPlanType displayPayPlanType in new[] { DisplayPayPlanType.Patient,DisplayPayPlanType.Both }) {
				listReports.Add(("Payment Plans, "+displayPayPlanType,() => RpPayPlan.GetPayPlanTable(TODAY,TODAY,NONE,_listClinicNums,true,displayPayPlanType,false,false,true,true).Tables["Clinic"]!));
			}
			foreach(EnumShowProcsBeforeIns showProcsBeforeIns in Enum.GetValues<EnumShowProcsBeforeIns>()) {
				listReports.Add(("Not Billed to Insurance, "+showProcsBeforeIns,() => RpProcNotBilledIns.GetProcsNotBilled(_listClinicNums,true,TODAY,TODAY,showProcsBeforeIns,true)));
			}
			foreach(bool isOther in new[] { false,true }) {
				listReports.AddRange(new List<(string,Func<DataTable>)> {
					("Capitation Utilization, medical "+isOther,() => RpCapitation.GetCapitationTable(TODAY,TODAY,_carrierName,isOther,_listClinicNums)),
					("Claims Not Sent, types in full "+isOther,() => RpClaimNotSent.GetClaimsNotSent(TODAY,TODAY,_listClinicNums,isOther,ClaimNotSentStatuses.All)),
					("Insurance Overpaid, by procedure "+isOther,() => RpInsOverpaid.GetInsuranceOverpaid(TODAY,TODAY,_listClinicNums,isOther)),
					("Patient Portion Uncollected, with prior "+isOther,() => RpPatPortionUncollected.GetPatUncollected(TODAY,TODAY,_listClinicNums,isOther)),
					("Pending Supplementals, underpaid only "+isOther,() => RpInsPendingSupplementals.GetTable(_listClinicNums,isOther ? RpInsPendingSupplementals.PendingSupplementalFilter.Underpaid
						: RpInsPendingSupplementals.PendingSupplementalFilter.All,TODAY,TODAY)),
					("Procedures Overpaid, insurance only "+isOther,() => RpProcOverpaid.GetOverPaidProcs(0,NONE,_listClinicNums,TODAY,TODAY,isOther)),
					("Unearned Income, lines, with provider "+isOther,() => RpUnearnedIncome.GetLineItemUnearnedData(_listClinicNums,TODAY,TODAY,isOther))
				});
			}
			return listReports;
		}

		///<summary>How many rows, and the sum of each column with numbers: amounts, and the numbers of patients, claims and procedures. Not the SSN, which goes with the patient as the
		///name does, and not a patient's number before a blank name ("12-").</summary>
		private static string GetSums(DataTable table) {
			List<string> listTexts=new List<string> { table.Rows.Count+" rows" };
			foreach(DataColumn column in table.Columns.Cast<DataColumn>().Where(x => x.ColumnName!="SSN")) {
				List<decimal> listAmounts=new List<decimal>();
				foreach(DataRow row in table.Rows) {
					if(decimal.TryParse(Convert.ToString(row[column],CultureInfo.InvariantCulture),NumberStyles.Number&~NumberStyles.AllowTrailingSign,CultureInfo.InvariantCulture,out decimal amount)) {
						listAmounts.Add(amount);
					}
				}
				if(listAmounts.Count>0) {
					listTexts.Add(column.Ordinal+"="+listAmounts.Sum().ToString("0.####",CultureInfo.InvariantCulture));
				}
			}
			return string.Join(" ",listTexts);
		}

		private void SetClinics(bool isClinicsOn) {
			Prefs.UpdateBool(PrefName.EasyNoClinics,!isClinicsOn);
			_listClinicNums=new List<long>();
			if(isClinicsOn) {
				_listClinicNums.Add(ClinicT.CreateClinic(Unique("Main ")).ClinicNum);
				foreach(string table in new[] { "procedurelog","claim","claimproc","claimpayment","adjustment","paysplit","payplancharge" }) {
					DataCore.NonQ("UPDATE "+table+" SET ClinicNum="+POut.Long(_listClinicNums[0]));
				}
			}
			//Also payments that no check has yet, and a procedure before the dates of the report.
			DataCore.NonQ("UPDATE claimproc SET ClaimPaymentNum=0,InsPayAmt=IF(InsPayAmt>0,2000,0)");//more than all of the day's fees together
			DataCore.NonQ("UPDATE claim SET DateSentOrig=DateSent");
			foreach(string end in new[] { "A","B" }) {
				Procedure procedure=ProcedureT.CreateProcedure(Patients.GetPat(GetPatNum(end)),_procCode,ProcStat.C,"",45,TODAY.AddDays(-20));
				DataCore.NonQ("UPDATE procedurelog SET ClinicNum="+POut.Long(_listClinicNums.FirstOrDefault())+" WHERE ProcNum="+POut.Long(procedure.ProcNum));
			}
		}

		private List<string> Read(List<(string report,Func<DataTable> funcTable)> listReports,Action<string,DataTable>? actionCheck=null) {
			List<string> listTexts=new List<string>();
			foreach((string report,Func<DataTable> funcTable) in listReports) {
				DataTable table=funcTable();
				listTexts.Add(report+": "+GetSums(table));
				actionCheck?.Invoke(report,table);
			}
			return listTexts;
		}

		[TestMethod]
		[DataRow(false)]
		[DataRow(true)]
		public void EveryReport_KeepsTheRowsOfAPatientWhoIsGone_WithoutAName(bool isClinicsOn) {
			SetClinics(isClinicsOn);//the patients themselves have no clinic: the row's own counts
			string nameGone=_lName+"B";
			foreach(bool isPatNumShown in new[] { false,true }) {
				Prefs.UpdateBool(PrefName.ReportsShowPatNum,isPatNumShown);
				List<string> listFaults=new List<string>();
				List<string> listBefore=Read(GetReportsOfPatients(),(report,table) => {
					if(!table.Rows.Cast<DataRow>().Any(x => x.ItemArray.Any(y => y!.ToString()!.Contains(nameGone)))) {
						listFaults.Add(report+": the patient is not in it");
					}
				});
				Assert.AreEqual("",string.Join("\r\n",listFaults));
				long patNum=GetPatNum("B");
				DataCore.NonQ("UPDATE patient SET PatNum=-PatNum WHERE PatNum="+POut.Long(patNum));
				try {
					List<string> listAfter=Read(GetReportsOfPatients(),(report,table) => {
						if(table.Rows.Cast<DataRow>().Any(x => x.ItemArray.Any(y => y!.ToString()!.Contains(nameGone) || y.ToString()=="," || y.ToString()==", " || y.ToString()==",  "))) {
							listFaults.Add(report+": the name is not blank");
						}
					});
					Assert.AreEqual(string.Join("\r\n",listBefore),string.Join("\r\n",listAfter));
					Assert.AreEqual("",string.Join("\r\n",listFaults));
				}
				finally {
					DataCore.NonQ("UPDATE patient SET PatNum=-PatNum WHERE PatNum="+POut.Long(-patNum));
				}
			}
		}

		[TestMethod]
		[DataRow(false)]
		[DataRow(true)]
		public void WhatHasNoPlanAnyMore_Stays_ButInTheReportsByPlan(bool isClinicsOn) {
			SetClinics(isClinicsOn);
			List<(string report,Func<DataTable> funcTable)> listReports=GetReportsOfPatients()
				.FindAll(x => new[] { "Outstanding","Unfinalized","Claims Not Sent","Capitation","PPO" }.Any(y => x.report.StartsWith(y,StringComparison.Ordinal)));
			List<string> listBefore=Read(listReports);
			DataCore.NonQ("DELETE FROM inssub");
			CollectionAssert.AreEqual(listBefore,Read(listReports),"Without the subscriptions");
			Assert.IsTrue(GetOutstanding(RpOutstandingIns.DateFilterBy.DateSent,RpOutstandingIns.PreauthOptions.ExcludingPreauths,"").Rows.Cast<DataRow>().All(x => x["Subscriber"].ToString()==""));
			DataCore.NonQ("DELETE FROM insplan");
			bool IsOut(string report) => report.StartsWith("Capitation",StringComparison.Ordinal) || report.StartsWith("PPO",StringComparison.Ordinal)//they are made by plan
				|| report.Contains("one carrier") || report.Contains("of a carrier");//a carrier is asked for, and these have none
			List<string> listAfter=Read(listReports);
			for(int i=0;i<listBefore.Count;i++) {
				StringAssert.StartsWith(listAfter[i],IsOut(listReports[i].report) ? listReports[i].report+": 0 rows" : listBefore[i]);
			}
		}

		[TestMethod]
		public void RowsThatAreEqualByWhatTheReportSortsBy_StandInTheOrderOfTheNames() {
			Carrier carrier=CarrierT.CreateCarrier(Unique("Order Mutual "));
			InsPlan insPlan=InsPlanT.CreateInsPlan(carrier.CarrierNum);
			string end=Unique("x");
			//in the order in which nobody wants them
			foreach((string lName,string fName) in new[] { ("Oates"+end,"Ann"),("Oates"+end,"Zoe"),("O'Brien"+end,"Zoe"),("O'Brien"+end,"Bob"),("O'Brien"+end,"Ann") }) {
				Patient patient=PatientT.CreatePatient(lName:lName,fName:fName,birthDate:new DateTime(1990,3,4));
				long insSubNum=InsSubT.CreateInsSub(patient.PatNum,insPlan.PlanNum).InsSubNum;
				PatPlanT.CreatePatPlan(1,patient.PatNum,insSubNum);
				Procedure procedure=ProcedureT.CreateProcedure(patient,_procCode,ProcStat.C,"",100,TODAY);
				ClaimProcT.CreateClaimProc(patient.PatNum,procedure.ProcNum,insPlan.PlanNum,insSubNum,TODAY,cps:ClaimProcStatus.NotReceived);
				DataCore.NonQ("UPDATE claimproc SET InsPayEst=20 WHERE ProcNum="+POut.Long(procedure.ProcNum));
			}
			string Show(DataTable table,string column) => string.Join(";",table.Rows.Cast<DataRow>().Select(x => x[column].ToString()!).Where(x => x.Contains(end)).Select(x => x.Replace(end,"").Trim()));
			DataTable tableBirthdays=RpBirthday.GetBirthdayTable(new DateTime(2031,3,4),new DateTime(2031,3,4));
			tableBirthdays.Columns.Add("Name");
			tableBirthdays.Rows.Cast<DataRow>().ToList().ForEach(x => x["Name"]=x["LName"]+", "+x["FName"]);
			const string expected="O'Brien, Ann;O'Brien, Bob;O'Brien, Zoe;Oates, Ann;Oates, Zoe";
			Assert.AreEqual(expected,Show(tableBirthdays,"Name"),"Birthdays");
			Assert.AreEqual(expected,Show(RpInsCo.GetInsCoTable(carrier.CarrierName),"SubscriberName"),"Insurance Plans");
			foreach(bool isDetailed in new[] { false,true }) {
				RpAgingParamObject rpAgingParamObject=new RpAgingParamObject { IsForInsAging=true,IsIncludeInsNoBal=true,IsIncludeNeg=true,IsInsPayWoCombined=false,IsDetailedBreakdown=isDetailed,GroupByCarrier=isDetailed };
				Assert.AreEqual(expected,Show(RpInsAging.GetInsAgingTable(rpAgingParamObject),"PatName"),"Insurance Aging, by carrier: "+isDetailed);
			}
		}

		///<summary>By clinic, then by provider, whatever was entered first; the names of the clinics and the numbers of the providers go the other way round.</summary>
		[TestMethod]
		public void Payments_ThePartsOfOnePayment_StandByClinicThenProvider() {
			Prefs.UpdateBool(PrefName.EasyNoClinics,false);
			string end=Unique("y");
			long clinicNum1=ClinicT.CreateClinic("Z"+end).ClinicNum;
			long clinicNum2=ClinicT.CreateClinic("A"+end).ClinicNum;
			long provNum1=ProviderT.CreateProvider("Q1"+end);
			long provNum2=ProviderT.CreateProvider("Q2"+end);
			Assert.IsTrue(clinicNum1<clinicNum2 && provNum1<provNum2);
			Patient patient=PatientT.CreatePatient(lName:"Parts"+end,fName:"Ann");
			InsPlan insPlan=InsPlanT.CreateInsPlan(CarrierT.CreateCarrier(Unique("Parts Mutual ")).CarrierNum);
			long insSubNum=InsSubT.CreateInsSub(patient.PatNum,insPlan.PlanNum).InsSubNum;
			Payment payment=new Payment { PatNum=patient.PatNum,PayDate=TODAY,PayAmt=60,PayType=Defs.GetDefsForCategory(DefCat.PaymentTypes,true)[0].DefNum };
			payment.PayNum=OpenPmsDentalBusiness.Crud.PaymentCrud.Insert(payment);
			ClaimPayment claimPayment=new ClaimPayment { CheckDate=TODAY,CheckAmt=60,CheckNum="7",CarrierName="Parts",PayType=Defs.GetDefsForCategory(DefCat.InsurancePaymentType,true)[0].DefNum };
			claimPayment.ClaimPaymentNum=OpenPmsDentalBusiness.Crud.ClaimPaymentCrud.Insert(claimPayment);
			foreach((long clinicNum,long provNum,double amount) in new[] { (clinicNum2,provNum1,30.0),(clinicNum1,provNum2,20.0),(clinicNum1,provNum1,10.0) }) {
				OpenPmsDentalBusiness.Crud.PaySplitCrud.Insert(new PaySplit { PayNum=payment.PayNum,PatNum=patient.PatNum,DatePay=TODAY,SplitAmt=amount,ClinicNum=clinicNum,ProvNum=provNum });
				Procedure procedure=ProcedureT.CreateProcedure(patient,_procCode,ProcStat.C,"",100,TODAY);
				ClaimProcT.CreateClaimProc(patient.PatNum,procedure.ProcNum,insPlan.PlanNum,insSubNum,TODAY,cps:ClaimProcStatus.Received);
				DataCore.NonQ("UPDATE claimproc SET DateCP="+POut.Date(TODAY)+",InsPayAmt="+POut.Double(amount)+",ClaimPaymentNum="+POut.Long(claimPayment.ClaimPaymentNum)+",ClinicNum="+POut.Long(clinicNum)
					+",ProvNum="+POut.Long(provNum)+" WHERE ProcNum="+POut.Long(procedure.ProcNum));
			}
			string Show(DataTable table) => string.Join(";",table.Rows.Cast<DataRow>().Where(x => x["lfname"].ToString()!.Contains(end)).Select(x => Convert.ToDouble(x["amt"],CultureInfo.InvariantCulture)
				.ToString("0",CultureInfo.InvariantCulture)));
			foreach(bool isByPatient in new[] { false,true }) {
				Assert.AreEqual("10;20;30",Show(RpPaySheet.GetPatTable(TODAY,TODAY,NONE,NONE,NONE,true,true,true,isByPatient,true,true,true)),"patients, by patient: "+isByPatient);
				Assert.AreEqual("10;20;30",Show(RpPaySheet.GetInsTable(TODAY,TODAY,NONE,NONE,NONE,NONE,true,true,true,true,isByPatient,true)),"insurance, by patient: "+isByPatient);
				Assert.AreEqual("30;30",Show(RpPaySheet.GetPatTable(TODAY,TODAY,NONE,NONE,NONE,true,true,true,isByPatient,true,false,true)),"patients, providers together");
				Assert.AreEqual("30;30",Show(RpPaySheet.GetInsTable(TODAY,TODAY,NONE,NONE,NONE,NONE,true,true,true,true,isByPatient,false)),"insurance, providers together");
			}
		}

		///<summary>It has no amount, but its note is still missing. Without its patient nobody can write it.</summary>
		[TestMethod]
		public void IncompleteProcedureNotes_AProcedureWhoseCodeIsGone_IsListedWithItsDate() {
			SetClinics(false);
			Patient patient=PatientT.CreatePatient(lName:Unique("Note"),fName:"Ann");
			string procCode="N"+Guid.NewGuid().ToString("N").Substring(0,8);
			ProcedureT.CreateProcedure(patient,procCode,ProcStat.C,"",100,TODAY);
			foreach(RpProcNote.ProcNoteGroupBy groupBy in new[] { RpProcNote.ProcNoteGroupBy.Procedure,RpProcNote.ProcNoteGroupBy.Patient }) {
				foreach(bool isAllNoNotes in new[] { false,true }) {
					foreach(bool isExcludedToo in new[] { false,true }) {
						string Get() => string.Join(";",RpProcNote.GetData(NONE,NONE,TODAY,TODAY,true,true,ToothNumberingNomenclature.Universal,groupBy,isExcludedToo,isAllNoNotes).Rows.Cast<DataRow>()
							.Where(x => PIn.Long(x["PatNum"].ToString())==patient.PatNum).Select(x => PIn.Date(x["ProcDate"].ToString()).ToString("yyyy-MM-dd",CultureInfo.InvariantCulture)+"|"+x["ProcCode"]+"|"+x["Descript"]+"|"+x["HasNoNote"]));
						string day=TODAY.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture);
						long codeNum=PIn.Long(DataCore.GetScalar("SELECT CodeNum FROM procedurelog WHERE PatNum="+POut.Long(patient.PatNum)));
						StringAssert.StartsWith(Get(),day+"|"+procCode+"|");
						DataCore.NonQ("UPDATE procedurelog SET CodeNum=999999999 WHERE PatNum="+POut.Long(patient.PatNum));
						Assert.AreEqual(day+"|||X",Get(),groupBy+", all without a note: "+isAllNoNotes+", excluded codes too: "+isExcludedToo);
						DataCore.NonQ("UPDATE procedurelog SET CodeNum="+POut.Long(codeNum)+" WHERE PatNum="+POut.Long(patient.PatNum));
					}
				}
			}
			DataCore.NonQ("UPDATE procedurelog SET CodeNum=999999999 WHERE PatNum="+POut.Long(patient.PatNum));
			int count=RpProcNote.GetData(NONE,NONE,TODAY,TODAY,true,true,ToothNumberingNomenclature.Universal,RpProcNote.ProcNoteGroupBy.Procedure).Rows.Count;
			DataCore.NonQ("DELETE FROM patient WHERE PatNum="+POut.Long(patient.PatNum));
			Assert.AreEqual(count-1,RpProcNote.GetData(NONE,NONE,TODAY,TODAY,true,true,ToothNumberingNomenclature.Universal,RpProcNote.ProcNoteGroupBy.Procedure).Rows.Count);
		}

		[TestMethod]
		public void Adjustments_ATypeThatIsGone_Stays() {
			SetClinics(false);
			List<(string report,Func<DataTable> funcTable)> listReports=GetReportsOfPatients().FindAll(x => x.report=="Adjustments, all types");
			List<string> listBefore=Read(listReports);
			DataCore.NonQ("DELETE FROM definition WHERE DefNum="+POut.Long(_adjType));
			CollectionAssert.AreEqual(listBefore,Read(listReports,(report,table) => {
				Assert.AreEqual(2,table.Rows.Count);
				Assert.IsTrue(table.Rows.Cast<DataRow>().All(x => x["ItemName"].ToString()==""));
			}));
		}

		[TestMethod]
		[DataRow(false)]
		[DataRow(true)]
		public void ProceduresWhoseCodeIsGone_Stay_AndAreARowOfTheirOwnByCode(bool isClinicsOn) {
			SetClinics(isClinicsOn);
			List<(string report,Func<DataTable> funcTable)> listReports=GetReportsOfPatients()
				.FindAll(x => new[] { "Procedures","Patient Portion","Claims Not Sent","Capitation","Outstanding" }.Any(y => x.report.StartsWith(y,StringComparison.Ordinal)));
			listReports.Add(("Production by Procedure",() => RpProcSheet.GetGroupedTable(TODAY,TODAY,NONE,_listClinicNums,"",true)));
			List<string> listBefore=Read(listReports);
			DataCore.NonQ("DELETE FROM procedurecode WHERE ProcCode='"+POut.String(_procCode)+"'");
			CollectionAssert.AreEqual(listBefore,Read(listReports));
			DataRow row=RpProcSheet.GetGroupedTable(TODAY,TODAY,NONE,_listClinicNums,"",true).Rows[0];
			Assert.AreEqual("Unassigned||",row["ItemName"]+"|"+row["ProcCode"]+"|"+row["Descript"]);
			Assert.IsTrue(PIn.Double(row["$TotFee"].ToString())>0);
		}

		///<summary>An account is the family's: the clinic is that of the guarantor.</summary>
		[TestMethod]
		public void UnearnedAccounts_WhosePatientOrGuarantorIsGone_Stay() {
			SetClinics(false);
			List<(string report,Func<DataTable> funcTable)> listReports=new List<(string,Func<DataTable>)> { ("Unearned Income, accounts",() => RpUnearnedIncome.GetUnearnedAccountData(NONE)) };
			List<string> listBefore=Read(listReports);
			DataCore.NonQ("UPDATE patient SET Guarantor=987654321 WHERE PatNum="+POut.Long(GetPatNum("A")));
			CollectionAssert.AreEqual(listBefore,Read(listReports),"Without the guarantor of one");
			DataCore.NonQ("DELETE FROM patient WHERE PatNum="+POut.Long(GetPatNum("B")));
			CollectionAssert.AreEqual(listBefore,Read(listReports,(report,table) => Assert.IsTrue(table.Rows.Cast<DataRow>().All(x => x[0].ToString()==""))),"And without the other patient");
			Assert.AreEqual(0,RpUnearnedIncome.GetUnearnedAccountData(new List<long> { 1 }).Rows.Count,"Of one clinic");
		}

		///<summary>One such plan kept the whole list from opening.</summary>
		[TestMethod]
		public void PlansOvercharged_AProcedureWhoseCodeIsGone_IsInTheList() {
			SetClinics(false);
			long patNum=GetPatNum("A");
			long payPlanNum=PIn.Long(DataCore.GetScalar("SELECT MIN(PayPlanNum) FROM payplan WHERE PatNum="+POut.Long(patNum)));
			DataCore.NonQ("UPDATE payplan SET DatePayPlanStart="+POut.Date(TODAY)+" WHERE PayPlanNum="+POut.Long(payPlanNum));
			DataCore.NonQ("UPDATE payplancharge SET Principal=500 WHERE PayPlanNum="+POut.Long(payPlanNum));
			DataTable GetTable() => RpDPPOvercharged.GetDPPOvercharged(TODAY,TODAY,_listClinicNums,NONE,patNum);
			Assert.AreEqual(1,GetTable().Rows.Count);
			DataCore.NonQ("DELETE FROM procedurecode WHERE ProcCode='"+POut.String(_procCode)+"'");
			ProcedureCodes.RefreshCache();
			Assert.AreEqual(1,GetTable().Rows.Count);
		}

		///<summary>New Claims goes through every row of the list, also those that aren't chosen.</summary>
		[TestMethod]
		public void ProceduresNotBilled_NewClaims_LeavesOutWhosePatientIsGone() {
			SetClinics(false);
			long clearinghouseWas=PrefC.GetLong(PrefName.ClearinghouseDefaultDent);
			Prefs.UpdateLong(PrefName.ClearinghouseDefaultDent,1);
			try {
				DataCore.NonQ("DELETE FROM patient WHERE PatNum="+POut.Long(GetPatNum("B")));
				string countClaims=DataCore.GetScalar("SELECT COUNT(*) FROM claim");
				List<string> Press(bool isGone) => WindowRig.Run(() => {
					using Control controlMain=new Control();
					using Form form=new FormRpProcNotBilledIns(controlMain);
					WindowRig.Call(form,"FormProcNotAttach_Load");
					GridOD gridOD=WindowRig.Get<GridOD>(form,"gridMain");
					List<int> listOfGone=Enumerable.Range(0,gridOD.ListGridRows.Count).Where(x => gridOD.ListGridRows[x].Cells[0].Text=="").ToList();
					Assert.IsTrue(listOfGone.Count>0 && listOfGone.Count<gridOD.ListGridRows.Count,"Both patients are in the list");
					Enumerable.Range(0,gridOD.ListGridRows.Count).Where(x => listOfGone.Contains(x)==isGone).ToList().ForEach(x => gridOD.SetSelected(x,true));
					WindowRig.Call(form,"butNewClaims_Click");
				});
				string gone="No claim is made for a procedure whose patient no longer exists.";
				StringAssert.Contains(Press(isGone:true).Single(),gone);//and no other message
				Assert.AreEqual(countClaims,DataCore.GetScalar("SELECT COUNT(*) FROM claim"));
				Assert.IsFalse(string.Join(" | ",Press(isGone:false)).Contains(gone),"The others are not held up.");
			}
			finally {
				Prefs.UpdateLong(PrefName.ClearinghouseDefaultDent,clearinghouseWas);
			}
		}

		///<summary>With no limit to clinics or providers, as the windows ask for "All".</summary>
		[TestMethod]
		public void ProceduresWhoseProviderAndClinicAreGone_AreUnassigned() {
			SetClinics(true);
			double GetFees() => RpProcSheet.GetGroupedTable(TODAY,TODAY,NONE,NONE,"",true).Rows.Cast<DataRow>().Sum(x => PIn.Double(x["$TotFee"].ToString()));
			double feesBefore=GetFees();
			DataCore.NonQ("UPDATE procedurelog SET ProvNum=987654321,ClinicNum=987654321");
			Assert.AreEqual(feesBefore,GetFees(),0.001);
			DataTable table=RpProcSheet.GetProceduresTable(TODAY,TODAY,NONE,NONE,"",false,true,true);
			Assert.AreEqual(feesBefore,table.Rows.Cast<DataRow>().Sum(x => PIn.Double(x["$fee"].ToString())),0.001);
			Assert.IsTrue(table.Rows.Cast<DataRow>().All(x => x["Abbr"].ToString()=="Unassigned" && x["Clinic"].ToString()=="Unassigned"));
		}

		///<summary>"All" was a list of the clinics that are there.</summary>
		[TestMethod]
		public void Aging_APatientWhoseClinicIsGone_IsInIt_WithAllClinics() {
			SetClinics(true);
			DataCore.NonQ("UPDATE patient SET ClinicNum="+POut.Long(_listClinicNums[0]));
			List<(string report,Func<DataTable> funcTable)> GetReports(List<long> listClinicNums) => new List<(string,Func<DataTable>)> {
				("Aging of A/R",() => RpAging.GetAgingTable(new RpAgingParamObject { IsIncludeNeg=true,IsInsPayWoCombined=false,ListClinicNums=listClinicNums })),
				("Insurance Aging",() => RpInsAging.GetInsAgingTable(new RpAgingParamObject { IsForInsAging=true,IsIncludeNeg=true,IsInsPayWoCombined=false,ListClinicNums=listClinicNums }))
			};
			List<string> listBefore=Read(GetReports(_listClinicNums),(report,table) => Assert.IsTrue(table.Rows.Count>0,report));
			DataCore.NonQ("UPDATE patient SET ClinicNum=987654321");
			CollectionAssert.AreEqual(listBefore,Read(GetReports(NONE)));
			Read(GetReports(_listClinicNums),(report,table) => Assert.AreEqual(0,table.Rows.Count,report+", of one clinic"));
		}

		///<summary>Opening the claim from the list ended in an error.</summary>
		[TestMethod]
		public void TheLists_AClaimWhosePatientIsGone_SayWhatToDo() {
			long patNum=GetPatNum("B");
			DataCore.NonQ("DELETE FROM patient WHERE PatNum="+POut.Long(patNum));
			foreach((Func<Form> funcNew,string load,string refresh) in new (Func<Form>,string,string)[] {
				(() => new FormRpOutstandingIns(),"FormRpOutIns_Load","dateRangePicker_CalendarSelectionChanged"),(() => new FormRpClaimNotSent(),"FormClaimNotSent_Load","butRefresh_Click") })
			{
				string name="";
				List<string> listMessages=WindowRig.Run(() => {
					using Form form=funcNew();
					name=form.GetType().Name;
					WindowRig.Call(form,load);
					if(form is FormRpOutstandingIns) {
						form.GetType().GetMethod("SetDates",BindingFlags.Instance|BindingFlags.NonPublic)!.Invoke(form,new object[] { DateTime.MinValue,TODAY });
						WindowRig.Call(form,refresh);
					}
					GridOD gridOD=WindowRig.Get<GridOD>(form,"gridMain");
					int index=gridOD.ListGridRows.FindIndex(x => PIn.Long(x.Tag.GetType().GetField("PatNum")!.GetValue(x.Tag)!.ToString()!)==patNum);
					Assert.IsTrue(index>-1,name+": the claim is in the list");
					WindowRig.CallWith(form,"gridMain_CellDoubleClick",new OpenPmsDental.UI.ODGridClickEventArgs(0,index,MouseButtons.Left));
				});
				Assert.IsTrue(listMessages.Any(x => x.Contains("The patient of this claim no longer exists.")),name+": "+string.Join(" | ",listMessages));
			}
		}
	}
}
