// The ledger area (docs/specs/api-ledger.md; port note MA-ROUTE-LEDGER): what is charged by itself: repeating charges, and finance, billing and late charges with their undo.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;
using CodeBase;
using OpenPmsDental;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.Ledger;
using UnitTestsCore;
using static ApiTrialTests.Actions.LedgerWindows;
using static ApiTrialTests.WindowParts;

namespace ApiTrialTests.Actions {
	public static class LedgerChargesActions {
		public static readonly TrialAction[] Actions=new[] {
			#region Repeating charges
			new TrialAction("A repeating charge is added",ArrangeFamily,x => {
				RepeatCharge repeatCharge=new RepeatCharge { PatNum=x.Keys["patient"],DateStart=DateTime.Today };//as Add of the Account module
				x.Windows["FormProcCodes"]=codes => {
					Set(codes,"CodeNumSelected",OpenPmsDentalBusiness.ProcedureCodes.GetCodeNum("D1110"));
					codes.DialogResult=DialogResult.OK;
				};
				EditRepeatCharge(x,repeatCharge,true,form => {
					Type(form,"textChargeAmt","35");
					Type(form,"textNote","Example note");
				});
			}),
			new TrialAction("A repeating charge is changed",ArrangeRepeatCharge,x => EditRepeatCharge(x,form => {
				Type(form,"textChargeAmt","45");
				Type(form,"textDateStop",DateTime.Today.AddMonths(6).ToShortDateString());
				Get<OpenPmsDental.UI.CheckBox>(form,"checkUseUnearned").Checked=true;
				Get<OpenPmsDental.UI.CheckBox>(form,"checkCopyNoteToProc").Checked=true;
			})),
			new TrialAction("A repeating charge is stopped before it starts",ArrangeRepeatCharge,x => EditRepeatCharge(x,form => Type(form,"textDateStop",DateTime.Today.AddYears(-1).ToShortDateString()))),
			new TrialAction("A repeating charge gets the patient's billing day",x => {
				ArrangeRepeatCharge(x);
				SetPrefs((PrefName.BillingUseBillingCycleDay,"1"));
			},x => EditRepeatCharge(x,form => Type(form,"textBillingDay","12"))),
			new TrialAction("A repeating charge is deleted",ArrangeRepeatCharge,x => EditRepeatCharge(x,form => { },"butDelete_Click")),
			new TrialAction("A repeating charge is saved that somebody changed meanwhile",ArrangeRepeatCharge,x => EditRepeatCharge(x,form => {
				DataCore.NonQ("UPDATE repeatcharge SET Note='From the other desk' WHERE RepeatChargeNum="+POut.Long(x.Keys["repeatcharge"]));
				Type(form,"textChargeAmt","45");
			})),
			new TrialAction("A repeating charge is charged now",ArrangeRepeatCharge,x => EditRepeatCharge(x,form => Press(form,"butManual_Click"),"")) { Permission=EnumPermType.ProcComplCreate },
			new TrialAction("A repeating charge is charged now and paid from a prepayment",x => {
				ArrangeRepeatCharge(x);
				DataCore.NonQ("UPDATE repeatcharge SET UsePrepay=1 WHERE RepeatChargeNum="+POut.Long(x.Keys["repeatcharge"]));
				x.Keys["payment"]=NewPayment(x.Keys["patient"],120,daysAgo:3,unearnedType:PREPAYMENT);
			},x => EditRepeatCharge(x,form => Press(form,"butManual_Click"),"")) { Permission=EnumPermType.ProcComplCreate },
			new TrialAction("The amount of a repeating charge is raised for a super family",x => {
				ArrangeRepeatCharge(x);
				DataCore.NonQ("UPDATE patient SET SuperFamily="+POut.Long(x.Keys["patient"])+" WHERE Guarantor="+POut.Long(x.Keys["patient"]));
				RepeatChargeT.CreateRepeatCharge(x.Keys["member"],"D1110",35,DateTime.Today.AddMonths(-1));
			},RaiseRepeatCharges) { User=TrialUser.Administrator,Permission=EnumPermType.RepeatChargeTool },
			new TrialAction("The note of an old repeating charge is changed",x => { },x => EditRepeatCharge(x,form => Type(form,"textNote","Note of the trial"))) {
				KindsOf="repeatcharge",User=TrialUser.Administrator },
			#endregion Repeating charges

			#region Finance and billing charges
			new TrialAction("Finance charges are run",x => {
				ArrangeOverdue(x);
				ArrangeAged();
			},x => RunCharges(x,form => { })) { User=TrialUser.Administrator,Permission=EnumPermType.Setup },
			new TrialAction("Finance charges are run on charges too, with a least amount",x => {
				ArrangeOverdue(x);
				NewAdjustment(x.Keys["patient"],12,daysAgo:100,adjType:PrefC.GetLong(PrefName.FinanceChargeAdjustmentType));
				ArrangeAged();
			},x => RunCharges(x,form => {
				Get<OpenPmsDental.UI.CheckBox>(form,"checkCompound").Checked=true;
				Type(form,"textAPR","6");
				Type(form,"textAtLeast","5");
				Type(form,"textOver","1");
			})) { User=TrialUser.Administrator,Permission=EnumPermType.Setup },
			new TrialAction("Billing charges are run",x => {
				ArrangeOverdue(x);
				ArrangeAged();
			},x => RunCharges(x,form => {
				Get<RadioButton>(form,"radioBillingCharge").Checked=true;
				Type(form,"textBillingCharge","4");
			})) { User=TrialUser.Administrator,Permission=EnumPermType.Setup },
			//The program writes the lines of the Audit Trail for them on several threads, in any order: the two charges here give the same words. One of another patient and amount: the billing charges below.
			new TrialAction("Finance charges are taken back",x => ArrangeCharged(x,PrefName.FinanceChargeAdjustmentType,PrefName.FinanceChargeLastRun,"patient",3),x => UndoCharges(x,false)) {
				User=TrialUser.Administrator,Permission=EnumPermType.Setup },
			new TrialAction("Billing charges are taken back, but not a paid one",x => {
				ArrangeCharged(x,PrefName.BillingChargeAdjustmentType,PrefName.BillingChargeLastRun,"member",5);
				NewPayment(x.Keys["patient"],3,adjNum:x.Keys["adjustment"]);
				ArrangeAged();
			},x => UndoCharges(x,true)) { User=TrialUser.Administrator,Permission=EnumPermType.Setup },
			#endregion Finance and billing charges

			#region Late charges
			new TrialAction("Late charges are run",x => {
				ArrangeOverdue(x);
				ArrangeStatement(x);
				ArrangeAged();
			},x => LedgerServedBefore.Do(() => {
				using FormLateCharges formLateCharges=new FormLateCharges();
				Show(x,formLateCharges,form => {
					Type(form,"textExcludeLessThan","1");
					Type(form,"textChargePercent","5");
					Type(form,"textMinCharge","2");
					Type(form,"textMaxCharge","20");
					Type(form,"textDateRangeStart","60");
					Type(form,"textDateRangeEnd","30");
					Pick(form,"listBillType","Trial");
				},"butRun_Click");
				SayFamily(x);
			})) { User=TrialUser.Administrator,Permission=EnumPermType.Setup },
			new TrialAction("Late charges are taken back",x => {
				ArrangeCharged(x,PrefName.LateChargeAdjustmentType,PrefName.LateChargeLastRunDate,"member",5);
				ArrangeStatement(x);
				DataCore.NonQ("UPDATE statementprod SET LateChargeAdjNum="+POut.Long(x.Keys["adjustment"])+" WHERE StatementNum="+POut.Long(x.Keys["statement"]));
				ArrangeAged();
			},x => LedgerServedBefore.Do(() => {
				using FormLateCharges formLateCharges=new FormLateCharges();
				Show(x,formLateCharges,form => { },"butUndo_Click");
				SayFamily(x);
			})) { User=TrialUser.Administrator,Permission=EnumPermType.Setup },
			#endregion Late charges
		};

		#region Rows
		private static void ArrangeRepeatCharge(TrialContext trialContext) {
			ArrangeFamily(trialContext);
			trialContext.Keys["repeatcharge"]=RepeatChargeT.CreateRepeatCharge(trialContext.Keys["patient"],"D1110",35,DateTime.Today.AddMonths(-1)).RepeatChargeNum;
		}

		///<summary>A family that owes 200.00 since 100 days, with a billing type that no other family has: a run is for that type only.</summary>
		private static void ArrangeOverdue(TrialContext trialContext) {
			ArrangeFamily(trialContext);
			Patient patient=Patients.GetPat(trialContext.Keys["patient"]);
			trialContext.Keys["old"]=NewWork(patient,"D2391","12",200,daysAgo:100);
			Def def=Defs.GetDefsForCategory(DefCat.BillingTypes).FirstOrDefault(x => x.ItemName=="Trial")??DefT.CreateDefinition(DefCat.BillingTypes,"Trial");
			Defs.RefreshCache();
			//The families of the actions before are not charged again.
			DataCore.NonQ("UPDATE patient SET BillingType="+POut.Long(PrefC.GetLong(PrefName.PracticeDefaultBillType))+" WHERE BillingType="+POut.Long(def.DefNum));
			DataCore.NonQ("UPDATE patient SET BillingType="+POut.Long(def.DefNum)+" WHERE Guarantor="+POut.Long(patient.PatNum));
		}

		///<summary>The aging of today, for all families: the windows ask for it when they open, and only when it is not done yet.</summary>
		private static void ArrangeAged() {
			Ledgers.ComputeAging(0,DateTime.Today);
			SetPrefs((PrefName.DateLastAging,POut.Date(DateTime.Today,false)));
		}

		///<summary>Two charges of the last run, three days ago: 3.00 of the patient, and another one.</summary>
		private static void ArrangeCharged(TrialContext trialContext,PrefName prefNameType,PrefName prefNameLastRun,string keyOther,double amtOther) {
			ArrangeOverdue(trialContext);
			trialContext.Keys["adjustment"]=NewAdjustment(trialContext.Keys["patient"],3,daysAgo:3,adjType:PrefC.GetLong(prefNameType));
			trialContext.Keys["adjustmentOther"]=NewAdjustment(trialContext.Keys[keyOther],amtOther,daysAgo:3,adjType:PrefC.GetLong(prefNameType));
			SetPrefs((prefNameLastRun,POut.Date(DateTime.Today.AddDays(-3),false)));
			ArrangeAged();
		}

		///<summary>A statement with the old procedure, mailed 40 days ago.</summary>
		private static void ArrangeStatement(TrialContext trialContext) {
			long statementNum=Statements.Insert(new Statement { PatNum=trialContext.Keys["patient"],Mode_=StatementMode.Mail,IsSent=true,DateSent=DateTime.Today.AddDays(-40),Note="",NoteBold="" });
			trialContext.Keys["statement"]=statementNum;
			DataCore.NonQ("INSERT INTO statementprod (StatementNum,FKey,ProdType,LateChargeAdjNum,DocNum) VALUES ("+POut.Long(statementNum)+","+POut.Long(trialContext.Keys["old"])+","
				+POut.Int((int)ProductionType.Procedure)+",0,0)");
		}
		#endregion Rows

		#region Clicks
		private static void EditRepeatCharge(TrialContext trialContext,Action<Form> action,string close="butSave_Click") {
			RepeatCharge repeatCharge=OpenPmsDentalBusiness.Crud.RepeatChargeCrud.SelectOne(trialContext.Keys["repeatcharge"]);
			EditRepeatCharge(trialContext,repeatCharge,false,action,close);
		}

		private static void EditRepeatCharge(TrialContext trialContext,RepeatCharge repeatCharge,bool isNew,Action<Form> action,string close="butSave_Click") {
			using FormRepeatChargeEdit formRepeatChargeEdit=new FormRepeatChargeEdit(repeatCharge) { IsNew=isNew };
			Show(trialContext,formRepeatChargeEdit,action,close);
			CheckSums(trialContext,repeatCharge.PatNum);
		}

		///<summary>Run of Repeat Charges Update, without the list of names that it writes to the desktop.</summary>
		private static void RaiseRepeatCharges(TrialContext trialContext) {
			long patNumHead=trialContext.Keys["patient"];
			List<RepeatCharge> listRepeatCharges=RepeatCharges.GetRepeatChargesMulti(patNumHead,"D1110",35,DateTime.MinValue).FindAll(x => x.IsEnabled);
			if(LedgerCalls.IsOn()) {
				trialContext.Say("Changed",RepeatChargeSaves.ChangeAmounts(trialContext,"D1110",35,38,patNumHead,DateTime.MinValue,true).Count);
				return;
			}
			using FormRepeatChargeEditMulti formRepeatChargeEditMulti=new FormRepeatChargeEditMulti();
			Type(formRepeatChargeEditMulti,"textProcCode","D1110");
			Type(formRepeatChargeEditMulti,"textChargeAmount","35.00");
			Type(formRepeatChargeEditMulti,"textChargeAmountNew","38.00");
			foreach(RepeatCharge repeatCharge in listRepeatCharges) {
				Press(formRepeatChargeEditMulti,"CreateLogs",repeatCharge);
				repeatCharge.ChargeAmt=38;
				RepeatCharges.Update(repeatCharge);
			}
			trialContext.Say("Changed",listRepeatCharges.Count);
		}

		private static void RunCharges(TrialContext trialContext,Action<Form> action) {
			LedgerServedBefore.Do(() => {
				using FormFinanceCharges formFinanceCharges=new FormFinanceCharges();
				Show(trialContext,formFinanceCharges,form => {
					OpenPmsDental.UI.ListBox listBox=Get<OpenPmsDental.UI.ListBox>(form,"listBillType");
					listBox.ClearSelected();
					Pick(form,"listBillType","Trial");
					action(form);
				},"butRun_Click");
				SayFamily(trialContext);
			});
		}

		private static void UndoCharges(TrialContext trialContext,bool isBillingCharge) {
			LedgerServedBefore.Do(() => {
				using FormFinanceCharges formFinanceCharges=new FormFinanceCharges();
				Show(trialContext,formFinanceCharges,form => Get<RadioButton>(form,isBillingCharge ? "radioBillingCharge" : "radioFinanceCharge").Checked=true,"butUndo_Click");
				SayFamily(trialContext);
			});
		}

		private static void SayFamily(TrialContext trialContext) {
			List<Adjustment> listAdjustments=Patients.GetFamily(trialContext.Keys["patient"]).GetPatNums().SelectMany(x => Adjustments.Refresh(x)).ToList();
			trialContext.Say("Adjustments of the family",listAdjustments.Count+" of "+listAdjustments.Sum(x => x.AdjAmt).ToStringNetFx("F2"));
			CheckSums(trialContext,trialContext.Keys["patient"]);
		}
		#endregion Clicks
	}
}
