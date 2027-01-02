// The ledger area (docs/specs/api-ledger.md; port note MA-ROUTE-LEDGER): payment plans, their charges, production, templates and signatures.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using CodeBase;
using OpenPmsDental;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.Ledger;
using UnitTestsCore;
using static ApiTrialTests.Actions.LedgerWindows;
using static ApiTrialTests.WindowParts;

namespace ApiTrialTests.Actions {
	public static class LedgerPlansActions {
		private const string PLAN_GONE="its plan is gone, so no window opens it";
		public static readonly TrialAction[] Actions=new[] {
			#region Plans of an older kind
			new TrialAction("An insurance payment plan is made",x => {
				ArrangeFamily(x);
				InsuranceInfo insuranceInfo=InsuranceT.AddInsurance(Patients.GetPat(x.Keys["patient"]),"Example Dental");
				x.Keys["insplan"]=insuranceInfo.PriInsPlan.PlanNum;
				x.Keys["inssub"]=insuranceInfo.PriInsSub.InsSubNum;
			},AddInsurancePlan) { Permission=EnumPermType.PayPlanEdit },
			new TrialAction("A payment plan's note is changed",ArrangePlan,x => EditPlan(x,x.Keys["payplan"],form => Type(form,"textNote","Called on the phone"))) { Permission=EnumPermType.PayPlanEdit },
			new TrialAction("A payment plan gets another schedule",ArrangePlan,x => EditPlan(x,x.Keys["payplan"],form => {
				Type(form,"textPeriodPayment","");
				Type(form,"textPaymentCount","5");
				Press(form,"butCreateSched_Click");
			})) { Permission=EnumPermType.PayPlanEdit },
			new TrialAction("A charge of a payment plan is changed in the plan",ArrangePlan,x => EditPlan(x,x.Keys["payplan"],form => {
				x.Windows[nameof(FormPayPlanChargeEdit)]=charge => {
					Type(charge,"textPrincipal","45");
					Type(charge,"textNote","Changed at the desk");
					Press(charge,"butSave_Click");
				};
				DoubleClickCharge(form,y => y.ChargeType==PayPlanChargeType.Debit);
			})) { Permission=EnumPermType.PayPlanEdit },
			new TrialAction("A charge of a payment plan is deleted in the plan",ArrangePlan,x => EditPlan(x,x.Keys["payplan"],form => {
				x.Windows[nameof(FormPayPlanChargeEdit)]=charge => Press(charge,"butDelete_Click");
				DoubleClickCharge(form,y => y.ChargeType==PayPlanChargeType.Debit && y.ChargeDate>DateTime.Today);
			})) { Permission=EnumPermType.PayPlanEdit },
			new TrialAction("Another procedure is put on a payment plan",x => {
				ArrangePlan(x);
				x.Keys["second"]=NewWork(Patients.GetPat(x.Keys["patient"]),"D2391","5",100,daysAgo:4);
			},x => EditPlan(x,x.Keys["payplan"],form => {
				x.Windows[nameof(FormPayPlanCredits)]=credits => {
					SelectRow(Get<GridOD>(credits,"gridMain"),y => y is PayPlanEdit.PayPlanEntry payPlanEntry && payPlanEntry.Proc?.ProcNum==x.Keys["second"]);
					Type(credits,"textAmt","100");
					Press(credits,"butAddOrUpdate_Click");
					Press(credits,"butSave_Click");
				};
				Press(form,"butPayPlanTx_Click");
			})) { Permission=EnumPermType.PayPlanEdit },
			new TrialAction("A payment plan is reduced, with a line in the account",x => {
				ArrangePlan(x);
				SetPrefs((PrefName.PayPlanAdjType,POut.Long(MISC_NEG)));
			},x => EditPlan(x,x.Keys["payplan"],form => {
				x.Windows[nameof(InputBox)]=TypeReduction;
				Press(form,"butAdj_Click");
			})) { Permission=EnumPermType.PayPlanEdit },
			new TrialAction("A payment plan is closed out",ArrangePlan,x => EditPlan(x,x.Keys["payplan"],form => Press(form,"butCloseOut_Click"),"")) { Permission=EnumPermType.PayPlanEdit },
			new TrialAction("A closed payment plan is opened again",x => {
				ArrangePlan(x);
				DataCore.NonQ("UPDATE payplan SET IsClosed=1 WHERE PayPlanNum="+POut.Long(x.Keys["payplan"]));
			},x => EditPlan(x,x.Keys["payplan"],form => { })) { Permission=EnumPermType.PayPlanEdit },
			new TrialAction("A payment plan is deleted",ArrangePlan,x => EditPlan(x,x.Keys["payplan"],form => Press(form,"butDelete_Click"),"")) { Permission=EnumPermType.PayPlanEdit },
			new TrialAction("A payment plan with a payment is deleted",x => {
				ArrangePlan(x);
				PayOnPlan(x);
			},x => EditPlan(x,x.Keys["payplan"],form => Press(form,"butDelete_Click"),"")) { Permission=EnumPermType.PayPlanEdit },
			new TrialAction("A payment plan is saved that somebody changed meanwhile",ArrangePlan,x => EditPlan(x,x.Keys["payplan"],form => {
				DataCore.NonQ("UPDATE payplan SET Note='From the other desk' WHERE PayPlanNum="+POut.Long(x.Keys["payplan"]));
				Type(form,"textNote","Called on the phone");
			})) { Permission=EnumPermType.PayPlanEdit },
			new TrialAction("A payment is entered for a payment plan",ArrangePlan,x => AddPayment(x,x.Keys["patient"],0,form => {
				Type(form,"textAmount","50");
				Press(form,"butPay_Click");
			})) { Permission=EnumPermType.PaymentCreate },
			new TrialAction("A charge of a payment plan is changed in the account",ArrangePlanInAccount,x => InAccount(x,x.Keys["patient"],control => {
				x.Windows[nameof(FormPayPlanChargeEdit)]=charge => {
					Type(charge,"textNote","Changed in the account");
					Press(charge,"butSave_Click");
				};
				SelectLines(control,"PayPlanChargeNum",x.Keys["charge"]);
				ClickMenu(control,"menuItemEditPayPlanCharge");
			})) { Permission=EnumPermType.PayPlanEdit },
			new TrialAction("A charge of a payment plan is deleted in the account",ArrangePlanInAccount,x => InAccount(x,x.Keys["patient"],control => {
				SelectLines(control,"PayPlanChargeNum",x.Keys["charge"]);
				ClickMenu(control,"menuItemDeletePayPlanCharge");
			})) { Permission=EnumPermType.PayPlanEdit },
			new TrialAction("Payment plans that are paid are closed",x => {
				ArrangePlan(x);
				DataCore.NonQ("UPDATE payplancharge SET ChargeDate=CURDATE()-INTERVAL 5 DAY WHERE PayPlanNum="+POut.Long(x.Keys["payplan"]));
				NewPlanPayment(x,200);
			},x => {
				FrmPayPlansClose frmPayPlansClose=new FrmPayPlansClose();
				x.Windows[nameof(FrmPayPlansClose)]=form => {
					Get<WpfControls.UI.CheckBox>(form,"checkOldPaymentPlans").Checked=true;
					Get<WpfControls.UI.CheckBox>(form,"checkInsPaymentPlans").Checked=true;
					Press(form,"butSave_Click");
				};
				frmPayPlansClose.ShowDialog();
				SayPlan(x,x.Keys["payplan"]);
				ShowAccounts(x,x.Keys["patient"],7001701,7001702);//it closes old ones, too
			}) { User=TrialUser.Administrator,Permission=EnumPermType.Setup },
			#endregion Plans of an older kind

			#region Dynamic plans
			new TrialAction("A dynamic payment plan is made",ArrangeFamily,x => AddDynamicPlan(x,form => {
				AddProduction(x,form,"procedure");
				Type(form,"textPeriodPayment","50");
				Press(form,"butCreateSched_Click");
			})) { Permission=EnumPermType.PayPlanEdit },
			new TrialAction("A dynamic payment plan with a down payment and interest is made",ArrangeFamily,x => AddDynamicPlan(x,form => {
				AddProduction(x,form,"procedure");
				Type(form,"textDownPayment","40");
				Type(form,"textAPR","12");
				Type(form,"textPaymentCount","4");
				Type(form,"textPeriodPayment","");
				Type(form,"textDateFirstPay",DateTime.Today.AddMonths(1).ToShortDateString());
				Get<OpenPmsDental.UI.CheckBox>(form,"checkProductionLock").Checked=true;
			})) { Permission=EnumPermType.PayPlanEdit },
			new TrialAction("A dynamic payment plan dated in the past is made",ArrangeFamily,x => AddDynamicPlan(x,form => {
				Type(form,"textDate",DateTime.Today.AddDays(-20).ToShortDateString());
				AddProduction(x,form,"procedure");
				Type(form,"textPeriodPayment","50");
				Type(form,"textDateFirstPay",DateTime.Today.AddDays(-20).ToShortDateString());
				Press(form,"butCreateSched_Click");
			})) { Permission=EnumPermType.PayPlanEdit },
			new TrialAction("A dynamic payment plan is given up",ArrangeFamily,x => AddDynamicPlan(x,form => AddProduction(x,form,"procedure"),"")) { Permission=EnumPermType.PayPlanEdit,ChangesNothing="the window is closed without Save" },
			new TrialAction("A dynamic payment plan's payment is changed",ArrangeDynamicPlan,x => EditPlan(x,x.Keys["payplan"],form => {
				Press(form,"ButUnlock_Click");
				Type(form,"textPeriodPayment","25");
				Press(form,"butCreateSched_Click");
				Press(form,"ButSaveTerms_Click");
			})) { Permission=EnumPermType.PayPlanEdit },
			new TrialAction("Another procedure is put on a dynamic payment plan",x => {
				ArrangeDynamicPlan(x);
				x.Keys["second"]=NewWork(Patients.GetPat(x.Keys["patient"]),"D2391","5",100,daysAgo:4);
			},x => EditPlan(x,x.Keys["payplan"],form => {
				AddProduction(x,form,"second");//the button Create Schedule is off: the terms are locked
			})) { Permission=EnumPermType.PayPlanEdit },
			new TrialAction("A procedure is taken off a dynamic payment plan",x => {
				ArrangeDynamicPlanOfTwo(x);
				DataCore.NonQ("DELETE FROM payplancharge WHERE PayPlanNum="+POut.Long(x.Keys["payplan"])+" AND FKey="+POut.Long(x.Keys["second"]));//one with a charge stays
			},x => EditPlan(x,x.Keys["payplan"],form => {
				SelectRow(Get<GridOD>(form,"gridLinkedProduction"),y => y is PayPlanProductionEntry payPlanProductionEntry && payPlanProductionEntry.PriKey==x.Keys["second"]);
				Press(form,"ButDeleteProduction_Click");
			})) { Permission=EnumPermType.PayPlanEdit },
			new TrialAction("The amount of a procedure on a dynamic payment plan is overridden",ArrangeDynamicPlan,x => EditPlan(x,x.Keys["payplan"],form => {
				Press(form,"SetOverride",Get<DynamicPaymentPlanModuleData>(form,"_dynamicPaymentPlanData").ListPayPlanProductionEntries[0],180m);
			})) { Permission=EnumPermType.PayPlanEdit },
			new TrialAction("The next charge of a dynamic payment plan is made now",ArrangeDynamicPlan,x => EditPlan(x,x.Keys["payplan"],form => {
				x.Windows[nameof(FormPayPlanChargeEdit)]=charge => {
					Type(charge,"textDate",DateTime.Today.ToShortDateString());
					Press(charge,"butSave_Click");
				};
				Press(form,"butAddCharge_Click");
			},"")) { Permission=EnumPermType.PayPlanEdit },
			new TrialAction("A charge of a dynamic payment plan is changed",ArrangeDynamicPlan,x => EditPlan(x,x.Keys["payplan"],form => {
				x.Windows[nameof(FormPayPlanChargeEdit)]=charge => {
					Type(charge,"textPrincipal","30");
					Press(charge,"butSave_Click");
				};
				DoubleClickDynamicCharge(form);
			},"")) { Permission=EnumPermType.PayPlanEdit },
			new TrialAction("A charge of a dynamic payment plan is deleted",ArrangeDynamicPlan,x => EditPlan(x,x.Keys["payplan"],form => {
				SelectRow(Get<GridOD>(form,"gridCharges"),IsStoredCharge);
				Press(form,"gridCharges_RightClickDelete");
			},"")) { Permission=EnumPermType.PayPlanEdit },
			new TrialAction("The charges of one day of a dynamic payment plan are set to zero",ArrangeDynamicPlanOfTwo,x => EditPlan(x,x.Keys["payplan"],form => {
				x.Windows[nameof(FormPayPlanChargeSelection)]=selection => Press(selection,"butZeroOutCharges_Click");
				DoubleClickDynamicCharge(form,2);
			},"")) { Permission=EnumPermType.PayPlanEdit },
			new TrialAction("One of the charges of a day of a dynamic payment plan is changed",ArrangeDynamicPlanOfTwo,x => EditPlan(x,x.Keys["payplan"],form => {
				x.Windows[nameof(FormPayPlanChargeSelection)]=selection => {
					Get<OpenPmsDental.UI.ListBox>(selection,"listBoxPayPlanCharges").SelectedIndex=0;
					Press(selection,"butOK_Click");
				};
				x.Windows[nameof(FormPayPlanChargeEdit)]=charge => {
					Type(charge,"textNote","Changed at the desk");
					Press(charge,"butSave_Click");
				};
				DoubleClickDynamicCharge(form,2);
			},"")) { Permission=EnumPermType.PayPlanEdit },
			new TrialAction("A dynamic payment plan is locked",ArrangeDynamicPlan,x => EditPlan(x,x.Keys["payplan"],form => Get<OpenPmsDental.UI.CheckBox>(form,"checkProductionLock").Checked=true)) {
				Permission=EnumPermType.PayPlanEdit },
			new TrialAction("A dynamic payment plan is unlocked",x => {
				ArrangeDynamicPlan(x);
				DataCore.NonQ("UPDATE payplan SET IsLocked=1 WHERE PayPlanNum="+POut.Long(x.Keys["payplan"]));
			},x => EditPlan(x,x.Keys["payplan"],form => Get<OpenPmsDental.UI.CheckBox>(form,"checkProductionLock").Checked=false)) { User=TrialUser.Administrator,Permission=EnumPermType.PayPlanEdit },
			new TrialAction("A dynamic payment plan is closed out",ArrangeDynamicPlan,x => EditPlan(x,x.Keys["payplan"],form => Press(form,"butCloseOut_Click"),"")) {
				Permission=EnumPermType.PayPlanEdit },
			new TrialAction("A dynamic payment plan is deleted",ArrangeDynamicPlan,x => EditPlan(x,x.Keys["payplan"],form => Press(form,"butDelete_Click"),"")) { Permission=EnumPermType.PayPlanEdit },
			new TrialAction("A payment is entered for a dynamic payment plan",ArrangeDynamicPlan,x => AddPayment(x,x.Keys["patient"],0,form => {
				Type(form,"textAmount","50");
				Press(form,"butPay_Click");
			})) { Permission=EnumPermType.PaymentCreate },
			new TrialAction("Work on a payment plan that was charged too much is offset",x => {
				ArrangeDynamicPlan(x);
				DataCore.NonQ("UPDATE procedurelog SET ProcFee=80 WHERE ProcNum="+POut.Long(x.Keys["procedure"]));
			},x => {
				FormOpenDental.PatNumCur=x.Keys["patient"];
				using FormRpDPPOvercharged formRpDPPOvercharged=new FormRpDPPOvercharged();
				Show(x,formRpDPPOvercharged,form => {
					Get<ODDateRangePicker>(form,"dateRangePicker").SetDateTimeFrom(DateTime.Today.AddMonths(-3));
					Press(form,"FillGrid");
					Get<GridOD>(form,"gridMain").SetAll(true);
					Press(form,"butFix_Click");
				},"");
				SayPlan(x,x.Keys["payplan"]);
				ShowAccounts(x,x.Keys["patient"]);
			}) { User=TrialUser.Administrator,Permission=EnumPermType.Reports },
			new TrialAction("A payment plan is signed",ArrangePlan,x => Sign(x,isCleared:false)) { Permission=EnumPermType.PayPlanEdit },
			new TrialAction("The signature of a payment plan is cleared",x => {
				ArrangePlan(x);
				DataCore.NonQ("UPDATE payplan SET Signature='0example' WHERE PayPlanNum="+POut.Long(x.Keys["payplan"]));
			},x => Sign(x,isCleared:true)) { Permission=EnumPermType.PayPlanEdit },
			new TrialAction("The note of a signed payment plan is changed",ArrangeSignedPlan,x => {
				EditPlan(x,x.Keys["payplan"],form => Type(form,"textNote","Note after the signature"));
				SaySignature(x);//stays valid: the note is not signed
			}) { Permission=EnumPermType.PayPlanEdit },
			new TrialAction("A signed payment plan gets another schedule",ArrangeSignedPlan,x => {
				EditPlan(x,x.Keys["payplan"],form => {
					Type(form,"textPeriodPayment","");
					Type(form,"textPaymentCount","5");
					Press(form,"butCreateSched_Click");
				});
				SaySignature(x);//no longer valid: the terms are signed
			}) { Permission=EnumPermType.PayPlanEdit },
			#endregion Dynamic plans

			#region Old rows
			Without(new TrialAction("The note of an old payment plan is changed",x => { },x => EditPlan(x,x.Keys["payplan"],form => Type(form,"textNote","Note of the trial"))) {
				KindsOf="payplan",User=TrialUser.Administrator },(7003301,PATIENT_GONE),(7001706,PATIENT_GONE),(7003302,"its patient's account does not open: the code of a procedure is gone")),
			Without(new TrialAction("The plan of an old charge is saved again",x => { },x => EditPlan(x,PayPlanCharges.GetOne(x.Keys["payplancharge"]).PayPlanNum,form => Type(form,"textNote","Note of the trial"))) {
				KindsOf="payplancharge",User=TrialUser.Administrator },(7003301,PATIENT_GONE),(7001706,PLAN_GONE)),
			Without(new TrialAction("The plan of an old piece of production is saved again",x => { },x => EditPlan(x,PIn.Long(DataCore.GetScalar(
				"SELECT PayPlanNum FROM payplanlink WHERE PayPlanLinkNum="+POut.Long(x.Keys["payplanlink"]))),form => Type(form,"textNote","Note of the trial"))) {
				KindsOf="payplanlink",User=TrialUser.Administrator },(7001703,PLAN_GONE)),
			#endregion Old rows

			#region Templates and installment plans
			new TrialAction("A payment plan template is added",x => { },x => EditTemplate(x,null,form => {
				Type(form,"textTemplateName","Ten payments");
				Type(form,"textPeriodPayment","");
				Type(form,"textPaymentCount","10");
			})) { User=TrialUser.Administrator,Permission=EnumPermType.Setup },
			new TrialAction("A payment plan template is changed and hidden",ArrangeTemplate,x => EditTemplate(x,PayPlanTemplates.GetAll().Single(y => y.PayPlanTemplateNum==x.Keys["template"]),form => {
				Type(form,"textDownPayment","25");
				Get<OpenPmsDental.UI.CheckBox>(form,"checkHidden").Checked=true;
			})) { User=TrialUser.Administrator,Permission=EnumPermType.Setup },
			new TrialAction("An installment plan is added",ArrangeFamily,x => {
				InstallmentPlan installmentPlan=new InstallmentPlan { PatNum=Patients.GetPat(x.Keys["patient"]).Guarantor,DateAgreement=DateTime.Today,DateFirstPayment=DateTime.Today };//as the Account module's button
				EditInstallmentPlan(x,installmentPlan,true,form => {
					Type(form,"textMonthlyPayment","60");
					Type(form,"textNote","Example note");
				});
			}) { Permission=EnumPermType.PayPlanEdit },
			new TrialAction("An installment plan is changed",ArrangeInstallmentPlan,x => EditInstallmentPlan(x,InstallmentPlans.GetOneForFam(x.Keys["patient"]),false,
				form => Type(form,"textMonthlyPayment","75"))) { Permission=EnumPermType.PayPlanEdit },
			new TrialAction("An installment plan is deleted",ArrangeInstallmentPlan,x => EditInstallmentPlan(x,InstallmentPlans.GetOneForFam(x.Keys["patient"]),false,
				form => Press(form,"butDelete_Click"),"")) { Permission=EnumPermType.PayPlanEdit },
			#endregion Templates and installment plans
		};

		#region Rows
		///<summary>A plan of the older kind, for the patient's procedure of 200.00: four charges of 50.00, the first two months ago.</summary>
		private static void ArrangePlan(TrialContext trialContext) {
			ArrangeFamily(trialContext);
			Patient patient=Patients.GetPat(trialContext.Keys["patient"]);
			PayPlan payPlan=PayPlanT.CreatePayPlanWithCredits(patient.PatNum,50,DateTime.Today.AddMonths(-2),patient.PriProv,
				new List<Procedure> { OpenPmsDentalBusiness.Procedures.GetOneProc(trialContext.Keys["procedure"],false) },clinicNum:Rows.CLINIC);
			trialContext.Keys["payplan"]=payPlan.PayPlanNum;
			trialContext.Keys["charge"]=PayPlanCharges.GetForPayPlan(payPlan.PayPlanNum).Where(x => x.ChargeType==PayPlanChargeType.Debit).OrderBy(x => x.ChargeDate).First().PayPlanChargeNum;
		}

		///<summary>The account lists the charges of a plan only when it ages them.</summary>
		private static void ArrangePlanInAccount(TrialContext trialContext) {
			ArrangePlan(trialContext);
			SetPrefs((PrefName.PayPlansVersion,POut.Int((int)PayPlanVersions.AgeCreditsAndDebits)));
		}

		///<summary>A dynamic plan for the same procedure: 50.00 each month since two months.</summary>
		private static void ArrangeDynamicPlan(TrialContext trialContext) {
			ArrangeFamily(trialContext);
			MakeDynamicPlan(trialContext,"procedure");
		}

		private static void ArrangeDynamicPlanOfTwo(TrialContext trialContext) {
			ArrangeFamily(trialContext);
			trialContext.Keys["second"]=NewWork(Patients.GetPat(trialContext.Keys["patient"]),"D2391","5",100,daysAgo:4);
			MakeDynamicPlan(trialContext,"procedure","second");
			long payPlanNum=trialContext.Keys["payplan"];
			//Each day has a charge for each procedure only when both are charged at once: the last day's is made to be so.
			PayPlanCharge payPlanCharge=PayPlanCharges.GetForPayPlan(payPlanNum).OrderBy(x => x.ChargeDate).Last();
			PayPlanCharge payPlanChargeSecond=payPlanCharge.Copy();
			payPlanChargeSecond.FKey=trialContext.Keys["second"];
			payPlanChargeSecond.ProcNum=trialContext.Keys["second"];
			payPlanChargeSecond.Principal=10;
			PayPlanCharges.Insert(payPlanChargeSecond);
		}

		private static void MakeDynamicPlan(TrialContext trialContext,params string[] arrayProcedures) {
			Patient patient=Patients.GetPat(trialContext.Keys["patient"]);
			trialContext.Keys["payplan"]=PayPlanT.CreateDynamicPaymentPlan(patient.PatNum,patient.PatNum,DateTime.Today.AddMonths(-2),0,0,50,
				arrayProcedures.Select(x => OpenPmsDentalBusiness.Procedures.GetOneProc(trialContext.Keys[x],false)).ToList(),new List<Adjustment>(),PayPlanFrequency.Monthly,provNum:patient.PriProv).PayPlanNum;
		}

		///<summary>A payment of 50.00 on the plan's first charge.</summary>
		private static void PayOnPlan(TrialContext trialContext) {
			NewPlanPayment(trialContext,50,trialContext.Keys["charge"]);
		}

		private static void NewPlanPayment(TrialContext trialContext,double amount,long payPlanChargeNum=0) {
			long payNum=NewPayment(trialContext.Keys["patient"],amount,trialContext.Keys["procedure"]);
			DataCore.NonQ("UPDATE paysplit SET PayPlanNum="+POut.Long(trialContext.Keys["payplan"])+",PayPlanChargeNum="+POut.Long(payPlanChargeNum)+" WHERE PayNum="+POut.Long(payNum));
		}

		private static void ArrangeTemplate(TrialContext trialContext) {
			PayPlanTemplate payPlanTemplate=new PayPlanTemplate { PayPlanTemplateName="Example template",ClinicNum=Rows.CLINIC,PayAmt=50,ChargeFrequency=PayPlanFrequency.Monthly,
				DynamicPayPlanTPOption=DynamicPayPlanTPOptions.AwaitComplete };
			trialContext.Keys["template"]=PayPlanTemplates.Insert(payPlanTemplate);
		}

		private static void ArrangeInstallmentPlan(TrialContext trialContext) {
			ArrangeFamily(trialContext);
			InstallmentPlans.Insert(new InstallmentPlan { PatNum=trialContext.Keys["patient"],DateAgreement=DateTime.Today.AddDays(-30),DateFirstPayment=DateTime.Today,MonthlyPayment=60,Note="Example note" });
		}
		#endregion Rows

		#region Clicks
		///<summary>Add Payment Plan of the Account module, for insurance (ControlAccount.PayPlanHelper).</summary>
		private static void AddInsurancePlan(TrialContext trialContext) {
			Patient patient=Patients.GetPat(trialContext.Keys["patient"]);
			PayPlan payPlan=new PayPlan { IsNew=true,PatNum=patient.PatNum,PayPlanDate=DateTime.Today };
			if(!LedgerCalls.IsOn()) {
				payPlan.PayPlanNum=PayPlans.Insert(payPlan);
			}
			using FormPayPlan formPayPlan=new FormPayPlan(payPlan) { TotalAmt=patient.EstBalance,IsNew=true,IsInsPayPlan=true };
			Show(trialContext,formPayPlan,form => {
				PayPlan payPlanShown=Get<PayPlan>(form,"_payPlan");//as the list of the family's insurance plans leaves it
				payPlanShown.PlanNum=trialContext.Keys["insplan"];
				payPlanShown.InsSubNum=trialContext.Keys["inssub"];
				Family family=Patients.GetFamily(patient.PatNum);
				List<InsSub> listInsSubs=InsSubs.RefreshForFam(family);
				Get<Control>(form,"textInsPlan").Text=InsPlans.GetDescript(payPlanShown.PlanNum,family,InsPlans.RefreshForSubList(listInsSubs),payPlanShown.InsSubNum,listInsSubs);//nobody can type it
				Type(form,"textAmount","120");
				Type(form,"textPeriodPayment","");
				Type(form,"textPaymentCount","3");
				Type(form,"textCompletedAmt","120");
				Press(form,"butCreateSched_Click");
			});
			SayPlan(trialContext,LedgerCalls.IsOn() ? formPayPlan.PayPlanNumSaved : payPlan.PayPlanNum);
			CheckSums(trialContext,patient.PatNum);
		}

		private static void AddDynamicPlan(TrialContext trialContext,Action<Form> action,string close="butSave_Click") {
			Patient patient=Patients.GetPat(trialContext.Keys["patient"]);
			PayPlan payPlan=new PayPlan { IsNew=true,PatNum=patient.PatNum,Guarantor=patient.Guarantor,PayPlanDate=DateTime.Today,IsDynamic=true,ChargeFrequency=PayPlanFrequency.Monthly };
			if(!LedgerCalls.IsOn()) {
				payPlan.PayPlanNum=PayPlans.Insert(payPlan);
			}
			LedgerServedBefore.Do(() => {
				using FormPayPlanDynamic formPayPlanDynamic=new FormPayPlanDynamic(payPlan);
				Show(trialContext,formPayPlanDynamic,action,close);
				SayPlan(trialContext,LedgerCalls.IsOn() ? formPayPlanDynamic.PayPlanNumSaved : payPlan.PayPlanNum);
			});
			CheckSums(trialContext,patient.PatNum);
		}

		///<summary>A plan double-clicked in the account. A closed one is opened again first, as its button says.</summary>
		private static void EditPlan(TrialContext trialContext,long payPlanNum,Action<Form> action,string close="butSave_Click") {
			PayPlan payPlan=PayPlans.GetOne(payPlanNum);
			LedgerServedBefore.Do(() => {
				using Form formPlan=payPlan.IsDynamic ? (Form)new FormPayPlanDynamic(payPlan) : new FormPayPlan(payPlan) { IsNew=false,IsInsPayPlan=payPlan.PlanNum!=0 };
				Show(trialContext,formPlan,form => {
					if(payPlan.IsClosed) {
						Press(form,"butSave_Click");
					}
					action(form);
				},close);
			});
			SayPlan(trialContext,payPlanNum);
			ShowAccounts(trialContext,payPlan.PatNum,payPlan.Guarantor);
		}

		private static void SayPlan(TrialContext trialContext,long payPlanNum) {
			PayPlan? payPlan=payPlanNum==0 ? null : PayPlans.GetOne(payPlanNum);
			if(payPlan==null) {
				trialContext.Say("The payment plan afterwards","none");
				return;
			}
			List<PayPlanCharge> listCharges=PayPlanCharges.GetForPayPlan(payPlanNum);
			trialContext.Say("The payment plan afterwards",(payPlan.IsClosed ? "closed, " : "open, ")+listCharges.Count(x => x.ChargeType==PayPlanChargeType.Debit)+" charges of "
				+listCharges.Where(x => x.ChargeType==PayPlanChargeType.Debit).Sum(x => x.Principal).ToStringNetFx("F2")+", credits of "
				+listCharges.Where(x => x.ChargeType==PayPlanChargeType.Credit).Sum(x => x.Principal).ToStringNetFx("F2"));
		}

		private static void SelectRow(GridOD gridOD,Func<object?,bool> func) {
			int index=FindRow(gridOD,func);
			if(gridOD.SelectionMode==GridSelectionMode.OneCell) {
				gridOD.SetSelected(new Point(0,index));
				return;
			}
			gridOD.SetAll(false);
			gridOD.SetSelected(index,true);
		}

		private static int FindRow(GridOD gridOD,Func<object?,bool> func) {
			int index=gridOD.ListGridRows.ToList().FindIndex(x => func(x.Tag));
			if(index<0) {
				throw new InvalidOperationException("The window does not list the row.");
			}
			return index;
		}

		private static void DoubleClickCharge(Form form,Func<PayPlanCharge,bool> func) {
			int index=FindRow(Get<GridOD>(form,"gridCharges"),x => x is PayPlanCharge payPlanCharge && func(payPlanCharge));
			Press(form,"gridCharges_CellDoubleClick",form,new ODGridClickEventArgs(0,index,MouseButtons.Left));
		}

		private static bool IsStoredCharge(object? tag) {
			return tag is DynamicPayPlanRowData dynamicPayPlanRowData && dynamicPayPlanRowData.IsChargeRow() && dynamicPayPlanRowData.ListPayPlanChargeNums.Any(x => x>0);
		}

		///<summary>count: how many charges the day has.</summary>
		private static void DoubleClickDynamicCharge(Form form,int count=1) {
			int index=FindRow(Get<GridOD>(form,"gridCharges"),x => IsStoredCharge(x) && ((DynamicPayPlanRowData)x!).ListPayPlanChargeNums.Count==count);
			Press(form,"gridCharges_CellDoubleClick",form,new ODGridClickEventArgs(0,index,MouseButtons.Left));
		}

		///<summary>Add on the plan's production.</summary>
		private static void AddProduction(TrialContext trialContext,Form form,string key) {
			trialContext.Windows[nameof(FormProdSelect)]=x => {
				SelectRow(Get<GridOD>(x,"gridProduction"),tag => tag is AccountEntry accountEntry && accountEntry.ProcNum==trialContext.Keys[key]);
				Press(x,"butOK_Click");
			};
			Press(form,"butAddProd_Click");
		}

		///<summary>The question for the amount, with the box for a line in the account.</summary>
		private static void TypeReduction(Form form) {
			InputBox inputBox=(InputBox)GetWindow(form);
			inputBox.ListControls.OfType<WpfControls.UI.TextVDouble>().Single().Text="30";
			inputBox.ListControls.OfType<WpfControls.UI.CheckBox>().Single().Checked=true;
			Press(form,"butOK_Click");
		}

		///<summary>What the plan's sheet does with its signature box when it is saved (FormSheetFillEdit.SaveSignaturePayPlan).</summary>
		private static void Sign(TrialContext trialContext,bool isCleared) {
			PayPlan payPlan=PayPlans.GetOne(trialContext.Keys["payplan"]);
			if(LedgerCalls.IsOn()) {
				string keyData=PayPlanSaves.ReadKeyData(payPlan.PayPlanNum);
				using SignatureBoxWrapper signatureBoxWrapper=MakeSignatureBox(payPlan,isCleared);
				PayPlanSaves.Sign(payPlan,new TreatPlanSignBox { IsBoxChanged=true,FuncGetSignature=signatureBoxWrapper.GetSignature,FuncGetIsTopaz=signatureBoxWrapper.GetSigIsTopaz,
					FuncGetStrokes=() => (signatureBoxWrapper.GetStrokes(out SizeF sizeBox),sizeBox) },keyData);
			}
			else {
				SignDirect(payPlan,isCleared);
			}
			SaySignature(trialContext);
		}

		///<summary>As the program signs with the database, on both sides: the start of an action on a plan that is signed.</summary>
		private static void SignDirect(PayPlan payPlan,bool isCleared) {
			using SignatureBoxWrapper signatureBoxWrapper=MakeSignatureBox(payPlan,isCleared);
			SignatureBoxSaves.SetPayPlanSignature(payPlan,signatureBoxWrapper,PayPlans.GetKeyDataForSignature(payPlan));
			PayPlans.Update(payPlan);
		}

		private static void ArrangeSignedPlan(TrialContext trialContext) {
			ArrangePlan(trialContext);
			SignDirect(PayPlans.GetOne(trialContext.Keys["payplan"]),isCleared:false);
		}

		private static SignatureBoxWrapper MakeSignatureBox(PayPlan payPlan,bool isCleared) {
			SignatureBoxWrapper signatureBoxWrapper=new SignatureBoxWrapper { Size=GetSizeOfSignature(payPlan) };
			_=signatureBoxWrapper.Handle;
			if(isCleared) {
				signatureBoxWrapper.ClearSignature();
			}
			else {
				Get<SignatureBox>(signatureBoxWrapper,"signatureBox").SetPointList(new List<PointF> { new PointF(5,5),new PointF(9,9),new PointF(14,7),new PointF(0,0) });
			}
			return signatureBoxWrapper;
		}

		///<summary>The signature box of the plan's sheet: the practice of the start has a sheet of its own for payment plans.</summary>
		private static Size GetSizeOfSignature(PayPlan payPlan) {
			SheetFieldDef sheetFieldDef=SheetDefs.GetForPayPlan(payPlan.SheetDefNum).SheetFieldDefs.First(x => x.FieldType==SheetFieldType.SigBox);
			return new Size(sheetFieldDef.Width,sheetFieldDef.Height);
		}

		///<summary>What the plan's window shows of the stored signature when it is opened again.</summary>
		private static void SaySignature(TrialContext trialContext) {
			PayPlan payPlan=PayPlans.GetOne(trialContext.Keys["payplan"]);
			using SignatureBoxWrapper signatureBoxWrapper=new SignatureBoxWrapper { Size=GetSizeOfSignature(payPlan) };
			_=signatureBoxWrapper.Handle;
			signatureBoxWrapper.FillSignature(payPlan.SigIsTopaz,PayPlans.GetKeyDataForSignature(payPlan),payPlan.Signature);
			trialContext.Say("The signature afterwards",payPlan.Signature=="" ? "none" : signatureBoxWrapper.IsValid ? "valid" : "invalid");
		}


		private static void EditTemplate(TrialContext trialContext,PayPlanTemplate? payPlanTemplate,Action<Form> action) {
			using FormPayPlanTemplateEdit formPayPlanTemplateEdit=new FormPayPlanTemplateEdit(payPlanTemplate!);
			Show(trialContext,formPayPlanTemplateEdit,action);
		}

		private static void EditInstallmentPlan(TrialContext trialContext,InstallmentPlan installmentPlan,bool isNew,Action<Form> action,string close="butSave_Click") {
			using FormInstallmentPlanEdit formInstallmentPlanEdit=new FormInstallmentPlanEdit { InstallmentPlanCur=installmentPlan,IsNew=isNew };
			Show(trialContext,formInstallmentPlanEdit,action,close);
		}
		#endregion Clicks
	}
}
