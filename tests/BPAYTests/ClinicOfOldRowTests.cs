// Rows of earlier versions and imports can have a clinic number below 0, which is no clinic. Every window that shows a stored row's clinic opens on such a row with nothing selected, keeps the
// number while nobody chooses a clinic, and puts it into no new row (ComboBoxClinicPicker.SelectClinicOfRow and GetClinicNumToStore). Edit Procedure: BPROCTests.OldProcedureRowsDbTests.
// Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;
using DataConnectionBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using UnitTestsCore;

namespace BPAYTests {
	[TestClass]
	public class ClinicOfOldRowTests {
		private const string TEXT="Example";

		///<summary>A window on one row, and how the row is saved and read again.</summary>
		private sealed class RowWindow {
			public Form Form { get; }
			public string Save { get; }
			public Func<string> GetStored { get; }
			public string Picker { get; set; }="comboClinic";
			///<summary>The window's own handler of a choice, for the windows that take the clinic there.</summary>
			public string? Chosen { get; set; }

			public RowWindow(Form form,string save,Func<string> getStored) {
				Form=form;
				Save=save;
				GetStored=getStored;
			}
		}

		///<summary>makeWindow: makes a row of its own for the patient and gives its window; true for a new row.</summary>
		private sealed class WindowCase {
			public string Name { get; }
			public Func<Patient,bool,RowWindow> MakeWindow { get; }
			///<summary>The window also makes new rows, whose clinic comes from the patient or from what called it.</summary>
			public bool IsForNew { get; set; }
			///<summary>False for the one that shows the clinic and saves none.</summary>
			public bool IsClinicSaved { get; set; }=true;

			public WindowCase(string name,Func<Patient,bool,RowWindow> makeWindow) {
				Name=name;
				MakeWindow=makeWindow;
			}
		}

		[TestInitialize]
		public void TestInitialize() {
			BPayDb.Begin();
			//AdjustmentTypeDeny takes a right away.
			BPayDb.LogInWith(Enum.GetValues(typeof(EnumPermType)).Cast<EnumPermType>().Where(x => x!=EnumPermType.None && x!=EnumPermType.AdjustmentTypeDeny && !GroupPermissions.IsReserved(x)).ToArray());
			PrefT.UpdateBool(PrefName.EasyNoClinics,false);
		}

		[TestCleanup]
		public void TestCleanup() {
			PrefT.RevertPrefChanges();
			FormOpenDental.PatNumCur=0;
		}

		#region The rows
		private static string Scalar(string column,string table,string where) {
			return DataCore.GetScalar("SELECT GROUP_CONCAT(DISTINCT "+column+") FROM "+table+" WHERE "+where);
		}

		///<summary>The stored row gets the clinic -1, and its clinic is read again after the save.</summary>
		private static Func<string> OldRow(string table,string keyColumn,long key) {
			string where=keyColumn+"="+POut.Long(key);
			DataCore.NonQ("UPDATE "+table+" SET ClinicNum=-1 WHERE "+where);
			return () => Scalar("ClinicNum",table,where);
		}

		private static long PayType() {
			return Defs.GetDefsForCategory(DefCat.PaymentTypes,true).First().DefNum;
		}

		private static List<WindowCase> GetCases() {
			return new List<WindowCase> {
				new WindowCase("Edit Adjustment",(patient,isNew) => {
					Def def=Defs.GetPositiveAdjTypes()[0];
					if(isNew) {
						Adjustment adjustmentNew=AdjustmentT.MakeAdjustment(patient.PatNum,10,provNum:patient.PriProv,adjType:def.DefNum,clinicNum:-1,doInsert:false);
						return new RowWindow(new FormAdjust(patient,adjustmentNew) { IsNew=true },"butSave_Click",() => Scalar("ClinicNum","adjustment","PatNum="+POut.Long(patient.PatNum)));
					}
					Adjustment adjustment=AdjustmentT.MakeAdjustment(patient.PatNum,10,provNum:patient.PriProv,adjType:def.DefNum);
					Func<string> getStored=OldRow("adjustment","AdjNum",adjustment.AdjNum);
					return new RowWindow(new FormAdjust(patient,Adjustments.GetOne(adjustment.AdjNum)),"butSave_Click",getStored);
				}) { IsForNew=true },
				new WindowCase("Edit Appointment",(patient,isNew) => {
					Operatory operatory=OperatoryT.CreateOperatory("Ex1",TEXT);
					Appointment appointment=AppointmentT.CreateAppointment(patient.PatNum,DateTime.Today.AddDays(1).AddHours(9),operatory.OperatoryNum,patient.PriProv);
					Procedure procedure=BPayDb.CreateProcedure(patient,ProcStat.TP,20);
					DataCore.NonQ("UPDATE procedurelog SET AptNum="+POut.Long(appointment.AptNum)+" WHERE ProcNum="+POut.Long(procedure.ProcNum));
					return new RowWindow(new FormApptEdit(appointment.AptNum),"butSave_Click",OldRow("appointment","AptNum",appointment.AptNum));
				}),
				new WindowCase("Edit Claim",(patient,isNew) => {
					Claim claim=NewClaim(patient);
					Func<string> getStored=OldRow("claim","ClaimNum",claim.ClaimNum);
					FormOpenDental.PatNumCur=patient.PatNum;
					return new RowWindow(new FormClaimEdit(Claims.GetClaim(claim.ClaimNum),patient,Patients.GetFamily(patient.PatNum)),"UpdateClaim",getStored);
				}),
				new WindowCase("Edit Insurance Payment",(patient,isNew) => {
					long payTypeIns=Defs.GetDefsForCategory(DefCat.InsurancePaymentType,true).First().DefNum;
					ClaimPayment claimPayment=ClaimPaymentT.CreateClaimPayment(DateTime.Today,30,"1001","","",TEXT,DateTime.Today,payTypeIns,0,0);
					Func<string> getStored=OldRow("claimpayment","ClaimPaymentNum",claimPayment.ClaimPaymentNum);
					return new RowWindow(new FormClaimPayEdit(ClaimPayments.GetOne(claimPayment.ClaimPaymentNum)),"butSave_Click",getStored);
				}),
				new WindowCase("Edit Clock Event",(patient,isNew) => {
					Employee employee=EmployeeT.CreateEmployee("Clock"+patient.PatNum);
					Employees.RefreshCache();
					DateTime dateTime=DateTime.Today.AddDays(-1).AddHours(8);
					long clockEventNum=ClockEvents.Insert(new ClockEvent { EmployeeNum=employee.EmployeeNum,ClockStatus=TimeClockStatus.Home,TimeEntered1=dateTime,TimeDisplayed1=dateTime,
						TimeEntered2=dateTime.AddHours(4),TimeDisplayed2=dateTime.AddHours(4),Note="" });
					//Insert takes the time of now for these two.
					DataCore.NonQ("UPDATE clockevent SET TimeEntered1="+POut.DateT(dateTime)+",TimeDisplayed1="+POut.DateT(dateTime)+" WHERE ClockEventNum="+POut.Long(clockEventNum));
					Func<string> getStored=OldRow("clockevent","ClockEventNum",clockEventNum);
					return new RowWindow(new FormClockEventEdit(ClockEvents.GetOne(clockEventNum)),"butSave_Click",getStored);
				}),
				new WindowCase("Edit Dunning Message",(patient,isNew) => {
					Dunning dunning=new Dunning { DunMessage=TEXT,MessageBold="",EmailSubject="",EmailBody="",ClinicNum=-1 };
					Dunnings.Insert(dunning);
					return new RowWindow(new FormDunningEdit(dunning),"butSave_Click",OldRow("dunning","DunningNum",dunning.DunningNum)) { Picker="comboClinics" };
				}),
				new WindowCase("Edit Operatory",(patient,isNew) => {
					Operatory operatory=OperatoryT.CreateOperatory("Ex2",TEXT);
					operatory.ClinicNum=-1;
					FormOperatoryEdit formOperatoryEdit=new FormOperatoryEdit(operatory) { IsNew=isNew,ListOperatories=new List<Operatory>() };
					operatory.ItemOrder=0;
					return new RowWindow(formOperatoryEdit,"butSave_Click",() => operatory.ClinicNum.ToString());//the list of operatories saves it
				}) { IsForNew=true },
				new WindowCase("Edit Patient Information",(patient,isNew) => {
					DataCore.NonQ("UPDATE patient SET ChartNumber='' WHERE PatNum="+POut.Long(patient.PatNum));//PatientT gives all of them the same one
					Func<string> getStored=OldRow("patient","PatNum",patient.PatNum);
					return new RowWindow(new FormPatientEdit { Patient=Patients.GetPat(patient.PatNum),Family=Patients.GetFamily(patient.PatNum) },"butSave_Click",getStored);
				}),
				new WindowCase("Payment Plan",(patient,isNew) => {
					PayPlan payPlan=PayPlanT.CreatePayPlanNoCharges(patient.PatNum,300,DateTime.Today,patient.PatNum);
					if(isNew) {//its charges are made after it opens, with the clinic it shows
						FormPayPlan formPayPlanNew=new FormPayPlan(payPlan) { IsNew=true };
						return new RowWindow(formPayPlanNew,"SaveData",() => LedgerWindowRig.Get<ComboBoxClinicPicker>(formPayPlanNew,"comboClinic").ClinicNumSelected.ToString());
					}
					PayPlanChargeT.CreateOne(payPlan.PayPlanNum,patient.PatNum,patient.PatNum,DateTime.Today,300,provNum:patient.PriProv);
					return new RowWindow(new FormPayPlan(payPlan),"SaveData",OldRow("payplancharge","PayPlanNum",payPlan.PayPlanNum));
				}) { IsForNew=true },
				new WindowCase("Payment Plan Charge",(patient,isNew) => {
					PayPlan payPlan=PayPlanT.CreatePayPlanNoCharges(patient.PatNum,300,DateTime.Today,patient.PatNum);
					PayPlanCharge payPlanCharge=PayPlanChargeT.CreateOne(payPlan.PayPlanNum,patient.PatNum,patient.PatNum,DateTime.Today,300,provNum:patient.PriProv,clinicNum:-1);
					return new RowWindow(new FormPayPlanChargeEdit(payPlanCharge,payPlan),"butSave_Click",() => payPlanCharge.ClinicNum.ToString()) { Picker="comboBoxClinic" };
				}) { IsClinicSaved=false },
				new WindowCase("Payment Plan Template",(patient,isNew) => {
					PayPlanTemplate payPlanTemplate=new PayPlanTemplate { PayPlanTemplateName=TEXT,NumberOfPayments=4,ChargeFrequency=PayPlanFrequency.Monthly };
					PayPlanTemplates.Insert(payPlanTemplate);
					payPlanTemplate.ClinicNum=-1;
					Func<string> getStored=OldRow("payplantemplate","PayPlanTemplateNum",payPlanTemplate.PayPlanTemplateNum);
					return new RowWindow(new FormPayPlanTemplateEdit(payPlanTemplate),"butSave_Click",getStored) { Picker="comboBoxClinic" };
				}),
				new WindowCase("Edit Payment Split",(patient,isNew) => {
					Payment payment=PaymentT.MakePayment(patient.PatNum,20,provNum:patient.PriProv,payType:PayType());
					PaySplit paySplit=PaySplits.GetForPayment(payment.PayNum).Single();
					paySplit.ClinicNum=-1;
					FormPaySplitEdit formPaySplitEdit=new FormPaySplitEdit(Patients.GetFamily(patient.PatNum)) { ListPaySplits=new List<PaySplit> { paySplit },PaySplitCur=paySplit,IsNew=isNew };
					return new RowWindow(formPaySplitEdit,"butSave_Click",() => paySplit.ClinicNum.ToString()) { Chosen="comboClinic_SelectionChangeCommitted" };//the payment saves it
				}) { IsForNew=true },
				new WindowCase("Edit Payment Terminal",(patient,isNew) => {
					PayTerminal payTerminal=new PayTerminal { Name=TEXT,TerminalID="T"+patient.PatNum };
					PayTerminals.Insert(payTerminal);
					payTerminal.ClinicNum=-1;
					return new RowWindow(new FormPayTerminalEdit(payTerminal),"butSave_Click",OldRow("payterminal","PayTerminalNum",payTerminal.PayTerminalNum));
				}),
				new WindowCase("Edit Payment",(patient,isNew) => {
					Payment payment=PaymentT.MakePayment(patient.PatNum,20,provNum:patient.PriProv,payType:PayType());
					Func<string> getStored=OldRow("payment","PayNum",payment.PayNum);
					return new RowWindow(new FormPayment(patient,Patients.GetFamily(patient.PatNum),Payments.GetPayment(payment.PayNum),false) { IsNew=isNew },"butSave_Click",getStored) {
						Chosen="comboClinic_SelectionChangeCommitted" };
				}) { IsForNew=true },
				new WindowCase("Broken appointment's procedure",(patient,isNew) => {
					Procedure procedure=BPayDb.CreateProcedure(patient,ProcStat.C,20);
					Func<string> getStored=OldRow("procedurelog","ProcNum",procedure.ProcNum);
					return new RowWindow(new FormProcBroken(Procedures.GetOneProc(procedure.ProcNum,true),false) { IsNew=isNew },"butSave_Click",getStored);
				}) { IsForNew=true },
				new WindowCase("Edit Rx",(patient,isNew) => {
					RxPat rxPat=new RxPat { PatNum=patient.PatNum,ProvNum=patient.PriProv,RxDate=DateTime.Today,Drug=TEXT,Sig="",Disp="",Refills="",Notes="",DosageCode="",PatientInstruction="" };
					if(isNew) {
						return new RowWindow(new FormRxEdit(patient,rxPat) { IsNew=true },"SaveRx",() => Scalar("ClinicNum","rxpat","PatNum="+POut.Long(patient.PatNum)));
					}
					long rxNum=RxPats.Insert(rxPat);
					Func<string> getStored=OldRow("rxpat","RxNum",rxNum);
					return new RowWindow(new FormRxEdit(patient,RxPats.GetRx(rxNum)),"SaveRx",getStored);
				}) { IsForNew=true },
			};
		}

		private static Claim NewClaim(Patient patient) {
			InsuranceInfo insuranceInfo=InsuranceT.AddInsurance(patient,"Example Carrier");
			InsSub insSub=insuranceInfo.ListInsSubs[0];
			Procedure procedure=BPayDb.CreateProcedure(patient,ProcStat.C,20);
			Claim claim=new Claim { PatNum=patient.PatNum,PlanNum=insSub.PlanNum,InsSubNum=insSub.InsSubNum,PatRelat=Relat.Self,ClaimType="P",ClaimStatus="W",DateService=DateTime.Today,
				ProvTreat=patient.PriProv,ProvBill=patient.PriProv,ClaimFee=20,ClaimForm=PrefC.GetLong(PrefName.DefaultClaimForm) };
			Claims.Insert(claim);
			ClaimProcs.Insert(new ClaimProc { ClaimNum=claim.ClaimNum,ProcNum=procedure.ProcNum,PatNum=patient.PatNum,PlanNum=insSub.PlanNum,InsSubNum=insSub.InsSubNum,ProvNum=patient.PriProv,
				Status=ClaimProcStatus.NotReceived,FeeBilled=20,AllowedOverride=-1,CopayAmt=-1,PaidOtherIns=-1,ProcDate=DateTime.Today,DateCP=DateTime.Today,LineNumber=1,
				CodeSent=ProcedureCodes.GetStringProcCode(procedure.CodeNum) });
			return claim;
		}
		#endregion The rows

		///<summary>Opens the window of a row with the clinic -1, chooses a clinic when one is given, and saves. Returns what is wrong, or "".</summary>
		private static string OpenAndSave(WindowCase windowCase,bool isNew,long clinicNumChosen,long expectedShown,string expectedStored) {
			string name=windowCase.Name+(isNew ? ", new" : "")+(clinicNumChosen==0 ? "" : ", chosen")+": ";
			List<string> listMessages=new List<string>();
			long shown=0;
			string stored="";
			try {
				Patient patient=BPayDb.CreatePatient("Clinic"+Guid.NewGuid().ToString("N").Substring(0,6));
				if(isNew) {
					patient.ClinicNum=-1;
					DataCore.NonQ("UPDATE patient SET ClinicNum=-1 WHERE PatNum="+POut.Long(patient.PatNum));
				}
				listMessages=LedgerWindowRig.Run(() => {
					RowWindow rowWindow=windowCase.MakeWindow(patient,isNew);
					LedgerWindowRig.WithOpen(rowWindow.Form,() => {
						ComboBoxClinicPicker comboBoxClinicPicker=LedgerWindowRig.Get<ComboBoxClinicPicker>(rowWindow.Form,rowWindow.Picker);
						shown=comboBoxClinicPicker.ClinicNumSelected;
						if(clinicNumChosen!=0) {
							comboBoxClinicPicker.ClinicNumSelected=clinicNumChosen;
							if(rowWindow.Chosen!=null) {
								LedgerWindowRig.Call(rowWindow.Form,rowWindow.Chosen);
							}
						}
						LedgerWindowRig.Call(rowWindow.Form,rowWindow.Save);
						stored=rowWindow.GetStored();
					});
				},x => x.Contains("&Yes") ? DialogResult.Yes : DialogResult.OK);
			}
			catch(Exception ex) {//so that one run names every window that is wrong
				return name+ex.GetType().Name+" "+ex.Message;
			}
			//A message that asks nothing is a refusal: the number would have stayed because nothing was saved.
			if(shown==expectedShown && stored==expectedStored && listMessages.All(x => x.Contains("&Yes") || x.EndsWith("Cancel",StringComparison.Ordinal))) {
				return "";
			}
			return name+"shows "+shown+", stored "+stored+", expected "+expectedShown+" and "+expectedStored+" ("+string.Join(" | ",listMessages)+")";
		}

		///<summary>Each of them broke on such a row, or stored -1 in a new one.</summary>
		[TestMethod]
		public void ClinicBelowZero_EveryWindowOpens_KeepsIt_AndPutsItIntoNoNewRow() {
			Clinic clinic=ClinicT.CreateClinic("Example Clinic");
			Clinics.RefreshCache();
			List<string> listWrong=new List<string>();
			foreach(WindowCase windowCase in GetCases()) {
				listWrong.Add(OpenAndSave(windowCase,isNew:false,0,-1,"-1"));
				if(windowCase.IsClinicSaved) {
					listWrong.Add(OpenAndSave(windowCase,isNew:false,clinic.ClinicNum,-1,clinic.ClinicNum.ToString()));
				}
				if(windowCase.IsForNew) {
					listWrong.Add(OpenAndSave(windowCase,isNew:true,0,0,"0"));
				}
			}
			listWrong.RemoveAll(x => x=="");
			Assert.AreEqual(0,listWrong.Count,"\n"+string.Join("\n",listWrong));
		}

		///<summary>Nothing selected in a window that never had a row's clinic: a new row gets 0, none. A number the setter refuses stays a programming mistake.</summary>
		[TestMethod]
		public void Picker_NothingSelected_StoresTheRowsOwnNumber() {
			LedgerWindowRig.Run(() => {
				using ComboBoxClinicPicker comboBoxClinicPicker=new ComboBoxClinicPicker { IncludeUnassigned=true };
				comboBoxClinicPicker.IsNothingSelected=true;
				Assert.AreEqual(0,comboBoxClinicPicker.GetClinicNumToStore(0));
				Assert.AreEqual(-3,comboBoxClinicPicker.GetClinicNumToStore(-3));
				comboBoxClinicPicker.SelectClinicOfRow(-3,isNew:true);
				Assert.AreEqual(0,comboBoxClinicPicker.GetClinicNumToStore(-3));
				comboBoxClinicPicker.SelectClinicOfRow(-3);
				Assert.IsTrue(comboBoxClinicPicker.IsNothingSelected);
				Assert.ThrowsExactly<ApplicationException>(() => comboBoxClinicPicker.ClinicNumSelected=-1);
			});
		}
	}
}
