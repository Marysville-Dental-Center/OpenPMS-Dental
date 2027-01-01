// The claims area: what insurance paid on a claim, and the check for it.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;
using CodeBase;
using OpenPmsDental;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using UnitTestsCore;
using static ApiTrialTests.Actions.ClaimsWindows;
using static ApiTrialTests.WindowParts;

namespace ApiTrialTests.Actions {
	public static partial class ClaimsPaymentsActions {
		public static readonly TrialAction[] Actions=new[] {
			#region What was paid
			new TrialAction("By Procedure: both procedures are paid",ArrangeSent,PayByProcedure) { Permission=EnumPermType.InsPayCreate },
			new TrialAction("By Procedure: one procedure is paid and the other waits",ArrangeSent,x => {
				On(x,nameof(FormClaimPayTotal),form => TypePaid(form,0,"100"));
				x.Answers["Would you like to mark them all as received?"]=DialogResult.No;
				Edit(x,form => {
					SelectRows(form,x.Keys["filling"]);
					Press(form,"butPayProc_Click");
				});
			}) { Permission=EnumPermType.InsPayCreate },
			new TrialAction("By Procedure: one procedure is paid and all are marked received",ArrangeSent,x => {
				On(x,nameof(FormClaimPayTotal),form => TypePaid(form,0,"100"));
				Edit(x,form => {
					SelectRows(form,x.Keys["filling"]);
					Press(form,"butPayProc_Click");
				});
			}) { Permission=EnumPermType.InsPayCreate },
			new TrialAction("By Procedure with a deductible, a write-off and a remark",ArrangeSent,x => {
				On(x,nameof(FormClaimPayTotal),form => {
					TypeCell(form,0,"Deduct","50");
					TypeCell(form,0,"Allowed","180");
					TypeCell(form,0,"Write-off","20");
					TypeCell(form,0,"Remarks","Deductible");
					TypePaid(form,0,"65");
					TypePaid(form,1,"0");
				});
				Edit(x,form => {
					SelectRows(form);
					Press(form,"butPayProc_Click");
				});
			}) { Permission=EnumPermType.InsPayCreate },
			new TrialAction("By Procedure: the first plan pays and the second claim may go",ArrangeClaimsOfTwoPlans,PayByProcedure) { Permission=EnumPermType.InsPayCreate },
			new TrialAction("By Procedure is closed without Save",ArrangeSent,x => {
				On(x,nameof(FormClaimPayTotal),form => TypePaid(form,0,"100"),"");
				Edit(x,form => {
					SelectRows(form);
					Press(form,"butPayProc_Click");
				},"");
			}) { Permission=EnumPermType.InsPayCreate,ChangesNothing="both windows are closed without Save" },
			new TrialAction("By Procedure pays more than the fee",ArrangeSent,x => {
				On(x,nameof(FormClaimPayTotal),form => TypePaid(form,0,"250"));
				Edit(x,form => {
					SelectRows(form,x.Keys["filling"]);
					Press(form,"butPayProc_Click");
				});
			}) { Permission=EnumPermType.InsPayCreate },
			new TrialAction("Payments are typed into the rows of Edit Claim and saved with Save Payment",ArrangeSent,x => Edit(x,form => {
				TypeInRow(x,form,"filling",("Deduct","50"),("Ins Pay","75"));
				TypeInRow(x,form,"crown",("Ins Pay","500"),("Write-off","100"));
				Press(form,"butSavePayment_Click");
			})) { Permission=EnumPermType.InsPayCreate },
			new TrialAction("Payments are typed into the rows of Edit Claim and saved with the claim",ArrangeSent,x => Edit(x,form => {
				TypeInRow(x,form,"filling",("Ins Pay","100"));
				TypeInRow(x,form,"crown",("Ins Pay","500"));
			})) { Permission=EnumPermType.InsPayCreate },
			new TrialAction("Payments are typed into the rows of Edit Claim, with a note of the claim, and saved with the claim",ArrangeSent,x => Edit(x,form => {
				TypeInRow(x,form,"filling",("Ins Pay","100"));
				TypeInRow(x,form,"crown",("Ins Pay","500"));
				Type(form,"textNote","Paid by phone order");
			})) { Permission=EnumPermType.InsPayCreate },
			new TrialAction("By Procedure: both procedures are paid, then a note of the claim is typed and saved",ArrangeSent,x => {
				On(x,nameof(FormClaimPayTotal),form => {
					TypePaid(form,0,"100");
					TypePaid(form,1,"500");
				});
				Edit(x,form => {
					SelectRows(form);
					Press(form,"butPayProc_Click");
					Type(form,"textNote","Paid by phone order");
				});
			}) { Permission=EnumPermType.InsPayCreate },
			new TrialAction("Payments are typed into the rows of Edit Claim and saved with the claim, whose note is typed too",ArrangeSent,x => {
				Edit(x,form => {
					TypeInRow(x,form,"filling",("Ins Pay","100"));
					TypeInRow(x,form,"crown",("Ins Pay","500"));
					Type(form,"textNote","Example note");
					PressSave(x,form);//once more when it says that nothing was saved
				},"");
				x.Say("The note",Claims.GetClaim(x.Keys["claim"]).ClaimNote);
			}) { Permission=EnumPermType.InsPayCreate },
			new TrialAction("What insurance paid is corrected in the row of Edit Claim",ArrangePaid,x => Edit(x,form => {
				TypeInRow(x,form,"crown",("Ins Pay","450"),("Write-off","50"));
				Press(form,"butSavePayment_Click");
			})) { Permission=EnumPermType.InsPayEdit },
			new TrialAction("A supplemental payment for the crown",ArrangePaid,PaySupplemental) { Permission=EnumPermType.InsPayCreate },
			#region A plan whose group number is not known to the database (NULL): what insurance paid goes into the blue book with it
			new TrialAction("By Procedure: both procedures are paid by a plan whose group number is NULL",x => ArrangeWithoutGroup(x,ArrangeSent),PayByProcedure) { Permission=EnumPermType.InsPayCreate },
			new TrialAction("What insurance paid is corrected in the row of Edit Claim, and the plan's group number is NULL",x => ArrangeWithoutGroup(x,ArrangePaid),x => Edit(x,form => {
				TypeInRow(x,form,"crown",("Ins Pay","450"),("Write-off","50"));
				Press(form,"butSavePayment_Click");
			})) { Permission=EnumPermType.InsPayEdit },
			new TrialAction("Payments are typed into the rows of Edit Claim and saved with the claim, and the plan's group number is NULL",x => ArrangeWithoutGroup(x,ArrangeSent),x => Edit(x,form => {
				TypeInRow(x,form,"filling",("Ins Pay","100"));
				TypeInRow(x,form,"crown",("Ins Pay","500"));
			})) { Permission=EnumPermType.InsPayCreate },
			new TrialAction("A supplemental payment of a plan whose group number is NULL",x => ArrangeWithoutGroup(x,ArrangePaid),PaySupplemental) { Permission=EnumPermType.InsPayCreate },
			new TrialAction("The note of a paid claim is changed, and the plan's group number is NULL",x => ArrangeWithoutGroup(x,ArrangePaid),x => Edit(x,form => Type(form,"textNote","Example note"))) {
				Permission=EnumPermType.ClaimSentEdit },
			#endregion A plan whose group number is not known to the database (NULL): what insurance paid goes into the blue book with it
			#region A claim whose total payment was spread over its procedures: a corrected payment keeps the transfers, a received one removes them
			new TrialAction("The transfers of a total payment stay when a received payment is corrected in the row of Edit Claim",x => ArrangeSpread(x,60,400,240),x => {
				CorrectCrown(x,"350");
				SayShares(x,"Corrected");
			}) { Permission=EnumPermType.InsPayEdit },
			new TrialAction("The transfers of a total payment, a received payment corrected downwards, and the total payments spread once more",x => ArrangeSpread(x,60,400,240),x => {
				CorrectCrown(x,"350");
				SpreadAgain(x);
			}) { Permission=EnumPermType.InsPayEdit },
			new TrialAction("The transfers of a total payment, a received payment corrected upwards, and the total payments spread once more",x => ArrangeSpread(x,60,400,240),x => {
				CorrectCrown(x,"500");
				SpreadAgain(x);
			}) { Permission=EnumPermType.InsPayEdit },
			new TrialAction("The transfers of a total payment are removed when a row that waits is received in Edit Claim",x => ArrangeSpread(x,60,null,240),x => {
				Edit(x,form => {
					TypeInRow(x,form,"crown",("Ins Pay","500"));
					Press(form,"butSavePayment_Click");
				});
				SayShares(x,"Received");
			}) { Permission=EnumPermType.InsPayCreate },
			new TrialAction("The transfers of a total payment, and one save of Edit Claim corrects a payment and receives a row that waits",x => ArrangeSpread(x,60,null,240),x => {
				Edit(x,form => {
					TypeInRow(x,form,"filling",("Ins Pay","75"));
					TypeInRow(x,form,"crown",("Ins Pay","500"));
					Press(form,"butSavePayment_Click");
				});
				SayShares(x,"Corrected and received");
			}) { Permission=EnumPermType.InsPayCreate },
			new TrialAction("The transfers of a total payment, and By Procedure for a row that waits",x => ArrangeSpread(x,60,null,240),x => {
				On(x,nameof(FormClaimPayTotal),form => TypePaid(form,0,"500"));
				Edit(x,form => {
					SelectRow(x,form,"crown");
					Press(form,"butPayProc_Click");
				});
				SayShares(x,"Received");
			}) { Permission=EnumPermType.InsPayCreate },
			new TrialAction("The transfers of a total payment, and a supplemental payment",x => ArrangeSpread(x,60,400,240),x => {
				On(x,nameof(FormClaimPayTotal),form => TypePaid(form,0,"25"));
				Edit(x,form => {
					SelectRow(x,form,"crown");
					Press(form,"butPaySupp_Click");
				});
				SayShares(x,"Supplemental");
			}) { Permission=EnumPermType.InsPayCreate },
			new TrialAction("The transfers of a total payment, and a payment that is changed in Edit Claim Procedure",x => ArrangeSpread(x,60,400,240),x => {
				On(x,nameof(FormClaimProc),form => {
					Type(form,"textInsPayAmt","350");
					Press(form,"textInsPayAmt_Leave");
				});
				Edit(x,form => DoubleClick(form,"gridProc",FindRow(x,form,"crown")));
				SayShares(x,"Changed");
			}) { Permission=EnumPermType.InsPayEdit },
			new TrialAction("The payment of a lingual filling is changed in Edit Claim Procedure",x => {
				ArrangePaid(x);
				DataCore.NonQ("UPDATE procedurelog SET Surf='L' WHERE ProcNum="+POut.Long(x.Keys["filling"]));
			},x => {
				On(x,nameof(FormClaimProc),form => {
					Type(form,"textInsPayAmt","90");
					Press(form,"textInsPayAmt_Leave");
				});
				Edit(x,form => DoubleClick(form,"gridProc",FindRow(x,form,"filling")));
				SayShares(x,"Changed");
			}) { Permission=EnumPermType.InsPayEdit },
			new TrialAction("The payment of a lingual filling that is marked as Class V is changed in Edit Claim Procedure",x => {
				ArrangePaid(x);
				DataCore.NonQ("UPDATE procedurelog SET Surf='L' WHERE ProcNum="+POut.Long(x.Keys["filling"]));
				ProcLingualClassVs.Set(x.Keys["filling"],true);
			},x => {
				On(x,nameof(FormClaimProc),form => {
					Type(form,"textInsPayAmt","90");
					Press(form,"textInsPayAmt_Leave");
				});
				Edit(x,form => DoubleClick(form,"gridProc",FindRow(x,form,"filling")));
				SayShares(x,"Changed");
			}) { Permission=EnumPermType.InsPayEdit },
			new TrialAction("The transfers of a total payment, and Edit Claim Procedure is saved without a change",x => ArrangeSpread(x,60,400,240),x => {
				On(x,nameof(FormClaimProc),form => { });
				Edit(x,form => DoubleClick(form,"gridProc",FindRow(x,form,"crown")));
				SayShares(x,"Not changed");
			}) { Permission=EnumPermType.InsPayEdit },
			#endregion A claim whose total payment was spread over its procedures: a corrected payment keeps the transfers, a received one removes them
			#region What a received payment writes besides: the claim's snapshot, taken when insurance pays, and the allowed fees, into the plan's schedule. A corrected one writes neither
			new TrialAction("Payments and allowed amounts are typed into the rows of Edit Claim, with a snapshot at the payment",x => ArrangeBesides(x,ArrangeSent),x => {
				Edit(x,form => {
					TypeInRow(x,form,"filling",("Allowed","150"),("Ins Pay","100"));
					TypeInRow(x,form,"crown",("Allowed","900"),("Ins Pay","500"));
					Press(form,"butSavePayment_Click");
				});
				SayBesides(x);
			}) { Permission=EnumPermType.InsPayCreate,User=TrialUser.Administrator },
			new TrialAction("Payments and allowed amounts are typed into the rows of Edit Claim, with a snapshot at the payment, by somebody who may not change fees",x => ArrangeBesides(x,ArrangeSent),x => {
				Edit(x,form => {
					TypeInRow(x,form,"filling",("Allowed","150"),("Ins Pay","100"));
					TypeInRow(x,form,"crown",("Allowed","900"),("Ins Pay","500"));
					Press(form,"butSavePayment_Click");
				});
				SayBesides(x);
			}) { Permission=EnumPermType.InsPayCreate },
			new TrialAction("A payment and its allowed amount are corrected in the row of Edit Claim, with a snapshot at the payment",x => ArrangeBesides(x,ArrangePaid),x => {
				Edit(x,form => {
					TypeInRow(x,form,"crown",("Allowed","900"),("Ins Pay","450"));
					Press(form,"butSavePayment_Click");
				});
				SayBesides(x);
			}) { Permission=EnumPermType.InsPayEdit,User=TrialUser.Administrator },
			new TrialAction("One save of Edit Claim corrects a payment and receives a row that waits, both with an allowed amount and with a snapshot at the payment",x => ArrangeBesides(x,y => ArrangeSpread(y,60,null,240)),x => {
				Edit(x,form => {
					TypeInRow(x,form,"filling",("Allowed","150"),("Ins Pay","75"));
					TypeInRow(x,form,"crown",("Allowed","900"),("Ins Pay","500"));
					Press(form,"butSavePayment_Click");
				});
				SayBesides(x);
				SayShares(x,"Corrected and received");
			}) { Permission=EnumPermType.InsPayCreate,User=TrialUser.Administrator },
			new TrialAction("By Procedure with allowed amounts, with a snapshot at the payment",x => ArrangeBesides(x,ArrangeSent),x => {
				On(x,nameof(FormClaimPayTotal),form => {
					TypeCell(form,0,"Allowed","150");
					TypePaid(form,0,"100");
					TypeCell(form,1,"Allowed","900");
					TypePaid(form,1,"500");
				});
				Edit(x,form => {
					SelectRows(form);
					Press(form,"butPayProc_Click");
				});
				SayBesides(x);
			}) { Permission=EnumPermType.InsPayCreate,User=TrialUser.Administrator },
			new TrialAction("A supplemental payment with an allowed amount, with a snapshot at the payment",x => ArrangeBesides(x,ArrangePaid),x => {
				On(x,nameof(FormClaimPayTotal),form => {
					TypeCell(form,0,"Allowed","900");
					TypePaid(form,0,"25");
				});
				Edit(x,form => {
					SelectRows(form,x.Keys["crown"]);
					Press(form,"butPaySupp_Click");
				});
				SayBesides(x);
			}) { Permission=EnumPermType.InsPayCreate,User=TrialUser.Administrator },
			#endregion What a received payment writes besides
			new TrialAction("A payment as a total",ArrangeSent,x => {
				On(x,nameof(FormClaimProc),form => {
					Type(form,"textInsPayAmt","600");
					Press(form,"textInsPayAmt_Leave");
				});
				Edit(x,form => Press(form,"butPayTotal_Click"));
			}) { Permission=EnumPermType.InsPayCreate },
			new TrialAction("A payment as a total that is spread over the procedures",x => {
				ArrangeSent(x);
				SetPrefs((PrefName.ClaimPayByTotalSplitsAuto,"1"));
			},x => {
				On(x,nameof(InputBox),form => Get<List<System.Windows.Controls.UserControl>>(form,"ListControls").OfType<WpfControls.UI.TextVDouble>().First().Text="600","butOK_Click");
				On(x,nameof(FormClaimPayTotal),form => { });
				Edit(x,form => Press(form,"butPayTotal_Click"));
			}) { Permission=EnumPermType.InsPayCreate },
			new TrialAction("Insurance paid too much for the filling",ArrangePaid,x => EditOverpay(x,"Ins Overpaid","butInsuranceOverpaid_Click")) { Permission=EnumPermType.ClaimSentEdit,DaysAgo=5 },
			new TrialAction("Insurance paid too little for the filling",ArrangePaid,x => EditOverpay(x,"Ins Underpaid","butInsuranceUnderpaid_Click")) { Permission=EnumPermType.ClaimSentEdit,DaysAgo=5 },
			new TrialAction("What was paid too much is taken back",x => {
				ArrangePaid(x);
				ClaimProcs.InsertMany(new List<ClaimProc> { ClaimProcs.CreateOverpay(GetRows(x.Keys["claim"])[0],-15,null) });
			},x => {
				On(x,nameof(FormClaimOverpay),form => TypeCell(form,0,"Ins Overpaid",""));
				Edit(x,form => Press(form,"butInsuranceOverpaid_Click"));
			}) { Permission=EnumPermType.ClaimSentEdit,DaysAgo=5 },
			#endregion What was paid

			#region The check
			new TrialAction("This Claim Only enters the check",ArrangePaid,x => Finalize(x,"butThisClaimOnly_Click")) { Permission=EnumPermType.InsPayCreate },
			new TrialAction("Batch enters the check for all that is paid",x => {
				ArrangePaid(x);
				//the paid rows of the start, which would come onto it too, have a check already: the database gives rows without a place in any order
				DataCore.NonQ("UPDATE claimproc SET ClaimPaymentNum="+POut.Long(NewCheck(1000,true))+" WHERE ClaimPaymentNum=0 AND InsPayAmt!=0 AND PatNum!="+POut.Long(x.Keys["patient"]));
			},x => Finalize(x,"butBatch_Click")) { Permission=EnumPermType.InsPayCreate },
			new TrialAction("This Claim Only is given up in the check's window",ArrangePaid,x => {
				On(x,nameof(FormClaimPayEdit),form => x.Keys[GIVEN_UP]=Get<ClaimPayment>(form,"ClaimPaymentCur").ClaimPaymentNum,"");
				Edit(x,form => Press(form,"butThisClaimOnly_Click"),"");
			}) { Permission=EnumPermType.InsPayCreate,
				ChangesNothing="the check is taken back" },
			new TrialAction("This Claim Only for a claim that nobody paid",ArrangeSent,x => Edit(x,form => Press(form,"butThisClaimOnly_Click"),"")) { Permission=EnumPermType.InsPayCreate,
				ChangesNothing="the window says that there is no payment" },
			new TrialAction("A check is entered with an amount and its claim is attached",ArrangePaid,x => EnterCheck(x,"600",x.Keys["claim"])) { Permission=EnumPermType.InsPayCreate },
			new TrialAction("A check's number, bank and note are changed",ArrangeCheck,x => EditCheck(x,form => {
				Type(form,"textCheckNum","2002");
				Type(form,"textBankBranch","99-4321");
				Type(form,"textNote","Example note");
			})) { Permission=EnumPermType.InsPayEdit },
			new TrialAction("A check's day is changed",ArrangeCheck,x => EditCheck(x,form => Type(form,"textDate",DateTime.Today.AddDays(-2).ToShortDateString()))) { Permission=EnumPermType.InsPayEdit },
			new TrialAction("A claim is taken off a check",x => {
				ArrangePaid(x);
				x.Keys["check"]=NewCheck(600,true,x.Keys["claim"]);
			},x => Batch(x,form => {
				Get<GridOD>(form,"gridAttached").SetSelected(0,true);
				Press(form,"butDetach_Click");
			})) { Permission=EnumPermType.InsPayEdit },
			new TrialAction("A check that has a claim is deleted",ArrangeCheck,x => Batch(x,form => Press(form,"butDelete_Click"))) { Permission=EnumPermType.InsPayEdit },
			new TrialAction("A check that is on a deposit slip is not deleted",x => {
				ArrangeCheck(x);
				Deposit deposit=new Deposit { DateDeposit=DateTime.Today,Amount=600,BankAccountInfo="",Memo="" };
				Deposits.Insert(deposit);
				DataCore.NonQ("UPDATE claimpayment SET DepositNum="+POut.Long(deposit.DepositNum)+" WHERE ClaimPaymentNum="+POut.Long(x.Keys["check"]));
			},x => Batch(x,form => Press(form,"butDelete_Click"))) { Permission=EnumPermType.InsPayEdit,ChangesNothing="the check is on a deposit slip" },
			new TrialAction("The claims of a check change places",x => {
				ArrangePaid(x);
				x.Keys["first_claim"]=x.Keys["claim"];
				Patient patient=Patients.GetPat(x.Keys["patient"]);
				NewWork(patient,FILLING,"5",220);
				Estimate(patient.PatNum);
				x.Keys["claim"]=0;
				List<long> listClaimNums=Claims.Refresh(patient.PatNum).Select(y => y.ClaimNum).ToList();
				NewClaims(x);
				x.Keys["claim"]=Claims.Refresh(patient.PatNum).Select(y => y.ClaimNum).Single(y => !listClaimNums.Contains(y));
				SetPaid(x.Keys["claim"],110);
				x.Keys["check"]=NewCheck(710,x.Keys["first_claim"],x.Keys["claim"]);
			},x => Batch(x,form => {
				Get<GridOD>(form,"gridAttached").SetSelected(1,true);
				Press(form,"butUp_Click");
			})) { Permission=EnumPermType.InsPayEdit },
			new TrialAction("The note of an old check is changed",x => { },x => {
				ClaimPayment claimPayment=ClaimPayments.GetOne(x.Keys["claimpayment"]);
				using FormClaimPayEdit formClaimPayEdit=new FormClaimPayEdit(claimPayment);
				Show(x,formClaimPayEdit,form => Type(form,"textNote","Note of the trial"));
			}) { Permission=EnumPermType.InsPayEdit,KindsOf="claimpayment",User=TrialUser.Administrator },
			new TrialAction("Fix of what insurance paid without a check",x => {
				ArrangePaid(x);
				//The window takes the claims by the patient's name. The trial's patients all have the same one, so which check gets which number would be chance: only this claim is left to be fixed.
				DataCore.NonQ("UPDATE claimproc SET IsTransfer=1 WHERE ClaimPaymentNum=0 AND InsPayAmt<>0 AND ClaimNum<>"+POut.Long(x.Keys["claim"]));
			},x => {
				using FormInsPayFix formInsPayFix=new FormInsPayFix();
				Show(x,formInsPayFix,form => { },"butRun_Click");
				SayClaims(x);
				CheckSumsUnasked(x);
			}) { Permission=EnumPermType.Setup,User=TrialUser.Administrator },
			#endregion The check
		}.Select(WithChangeBack).ToArray();

		public static readonly TrialRace[] Races=new[] {
			new TrialRace("Two people pay the same claim",ArrangeSent,PayByProcedure,PayByProcedure,ClaimsActions.SayAfter) { Permission=EnumPermType.InsPayCreate },
			new TrialRace("Two people enter the check of the same claim",ArrangePaid,x => Finalize(x,"butThisClaimOnly_Click"),x => Finalize(x,"butThisClaimOnly_Click"),x => {
				ClaimsActions.SayAfter(x);
				x.Say("Checks",DataCore.GetScalar("SELECT COUNT(DISTINCT ClaimPaymentNum) FROM claimproc WHERE ClaimPaymentNum>0 AND PatNum="+POut.Long(x.Keys["patient"])));
			}) { Permission=EnumPermType.InsPayCreate },
			new TrialRace("Two people enter a supplemental payment",ArrangePaid,PaySupplemental,PaySupplemental,ClaimsActions.SayAfter) { Permission=EnumPermType.InsPayCreate },
		};

		#region What a click does
		public static void TypePaid(Form form,int row,string text) {
			TypeCell(form,row,"Ins Pay",text);
			Press(form,"gridMain_CellTextChanged");
		}

		public static void PayByProcedure(TrialContext trialContext) {
			On(trialContext,nameof(FormClaimPayTotal),form => {
				TypePaid(form,0,"100");
				TypePaid(form,1,"500");
			});
			Edit(trialContext,form => {
				SelectRows(form);
				Press(form,"butPayProc_Click");
			});
		}

		#region Transfers of a total payment
		///<summary>The filling and the crown have these payments (null: the row waits), and the total payment beside them was spread over both as the income transfer does it.</summary>
		public static void ArrangeSpread(TrialContext trialContext,double paidFilling,double? paidCrown,double paidAsTotal) {
			ArrangeSent(trialContext);
			Claim claim=Claims.GetClaim(trialContext.Keys["claim"]);
			foreach(ClaimProc claimProc in GetRows(claim.ClaimNum)) {
				double? paid=claimProc.ProcNum==trialContext.Keys["crown"] ? paidCrown : paidFilling;
				if(paid==null) {
					continue;
				}
				claimProc.Status=ClaimProcStatus.Received;
				claimProc.InsPayAmt=paid.Value;
				claimProc.DateCP=DateTime.Today;
				claimProc.DateEntry=DateTime.Today;
				ClaimProcs.Update(claimProc);
			}
			ClaimProcs.Insert(new ClaimProc { ClaimNum=claim.ClaimNum,PatNum=claim.PatNum,PlanNum=claim.PlanNum,InsSubNum=claim.InsSubNum,ProvNum=claim.ProvTreat,ClinicNum=claim.ClinicNum,
				Status=ClaimProcStatus.Received,InsPayAmt=paidAsTotal,ProcDate=claim.DateService,DateCP=DateTime.Today,DateEntry=DateTime.Today });
			DataCore.NonQ("UPDATE claim SET ClaimStatus='R',DateReceived=CURDATE(),InsPayAmt="+POut.Double(paidFilling+(paidCrown??0)+paidAsTotal)+" WHERE ClaimNum="+POut.Long(claim.ClaimNum));
			ClaimProcs.TransferClaimsAsTotalToProcedures(Patients.GetFamily(claim.PatNum).GetPatNums());
			if(!ClaimProcs.RefreshForClaim(claim.ClaimNum).Exists(x => x.IsTransfer)) {
				throw new InvalidOperationException("The total payment was not spread.");
			}
		}

		private static void CorrectCrown(TrialContext trialContext,string paid) {
			SayShares(trialContext,"Before");
			Edit(trialContext,form => {
				TypeInRow(trialContext,form,"crown",("Ins Pay",paid));
				Press(form,"butSavePayment_Click");
			});
		}

		///<summary>As Income Transfer Manager does when it opens.</summary>
		private static void SpreadAgain(TrialContext trialContext) {
			SayShares(trialContext,"Corrected");
			ClaimTransferResult claimTransferResult=PaymentEdit.TransferClaimsPayAsTotal(trialContext.Keys["patient"],Patients.GetFamily(trialContext.Keys["patient"]).GetPatNums(),
				"Automatic transfer of claims pay as total from income transfer.");
			trialContext.Say("Rows made",claimTransferResult?.ListClaimProcsInserted.Count);
			SayShares(trialContext,"Spread once more");
		}

		///<summary>The claim's rows, and what is left of each procedure's fee.</summary>
		public static void SayShares(TrialContext trialContext,string when) {
			List<ClaimProc> listClaimProcs=GetRows(trialContext.Keys["claim"]);
			foreach(ClaimProc claimProc in listClaimProcs.OrderBy(x => x.ProcNum).ThenBy(x => x.IsTransfer).ThenBy(x => x.InsPayAmt)) {
				trialContext.Say(when,(claimProc.ProcNum==trialContext.Keys["filling"] ? "filling" : claimProc.ProcNum==trialContext.Keys["crown"] ? "crown" : "total")+(claimProc.IsTransfer ? ", transfer" : "")+", "
					+claimProc.Status+" "+claimProc.InsPayAmt.ToString("F2",CultureInfo.InvariantCulture));
			}
			foreach(string procedure in new[] { "filling","crown" }) {
				double left=Procedures.GetOneProc(trialContext.Keys[procedure],false).ProcFee-listClaimProcs.Where(x => x.ProcNum==trialContext.Keys[procedure]).Sum(x => x.InsPayAmt+x.WriteOff);
				trialContext.Say(when,"left of the "+procedure+" "+left.ToString("F2",CultureInfo.InvariantCulture));
			}
		}

		///<summary>The procedure's own row on the claim, not a transfer to it.</summary>
		private static int FindRow(TrialContext trialContext,Form formClaimEdit,string procedure) {
			return Get<GridOD>(formClaimEdit,"gridProc").ListGridRows.FindIndex(x => x.Tag is ClaimProc claimProc && claimProc.ProcNum==trialContext.Keys[procedure] && !claimProc.IsTransfer);
		}

		private static void SelectRow(TrialContext trialContext,Form formClaimEdit,string procedure) {
			GridOD gridOD=Get<GridOD>(formClaimEdit,"gridProc");
			gridOD.SetAll(false);
			gridOD.SetSelected(FindRow(trialContext,formClaimEdit,procedure),true);
		}
		#endregion Transfers of a total payment

		private static void ArrangeWithoutGroup(TrialContext trialContext,Action<TrialContext> arrange) {
			arrange(trialContext);
			DataCore.NonQ("UPDATE insplan INNER JOIN claim ON claim.PlanNum=insplan.PlanNum SET insplan.GroupNum=NULL,insplan.PlanType='',insplan.IsBlueBookEnabled=1 WHERE claim.ClaimNum="+POut.Long(trialContext.Keys["claim"]));
		}

		///<summary>The plan has a schedule of allowed fees (800 for the crown, none for the filling) and doesn't take them from the blue book, and a claim's snapshot is taken when insurance pays, not when it is made.</summary>
		public static void ArrangeBesides(TrialContext trialContext,Action<TrialContext> arrange) {
			SetPrefs((PrefName.AllowedFeeSchedsAutomate,"0"),(PrefName.ClaimSnapshotEnabled,"1"),(PrefName.ClaimSnapshotTriggerType,"InsPayment"));
			arrange(trialContext);
			trialContext.Keys["allowed"]=InsuranceSetupRows.NewFeeSched(FeeScheduleType.OutNetwork,"Example Allowed",800,60);
			DataCore.NonQ("UPDATE insplan INNER JOIN claim ON claim.PlanNum=insplan.PlanNum SET insplan.AllowedFeeSched="+POut.Long(trialContext.Keys["allowed"])+" WHERE claim.ClaimNum="+POut.Long(trialContext.Keys["claim"]));
		}

		public static void SayBesides(TrialContext trialContext) {
			trialContext.Say("Snapshots",DataCore.GetScalar("SELECT COUNT(*) FROM claimsnapshot INNER JOIN claimproc ON claimproc.ClaimProcNum=claimsnapshot.ClaimProcNum WHERE claimproc.ClaimNum="+POut.Long(trialContext.Keys["claim"])));
			trialContext.Say("Allowed fees",DataCore.GetScalar("SELECT GROUP_CONCAT(Amount ORDER BY Amount SEPARATOR ', ') FROM fee WHERE FeeSched="+POut.Long(trialContext.Keys["allowed"])));
			SetPrefs((PrefName.ClaimSnapshotTriggerType,"ClaimCreate"));//as the practice has it, for the actions after it
		}

		private static void PaySupplemental(TrialContext trialContext) {
			On(trialContext,nameof(FormClaimPayTotal),form => TypePaid(form,0,"25"));
			Edit(trialContext,form => {
				SelectRows(form,trialContext.Keys["crown"]);
				Press(form,"butPaySupp_Click");
			});
		}

		private static void EditOverpay(TrialContext trialContext,string column,string button) {
			On(trialContext,nameof(FormClaimOverpay),form => TypeCell(form,0,column,"15"));
			Edit(trialContext,form => Press(form,button));
		}

		private static void TypeCheck(Form form,string amount) {
			Type(form,"textAmount",amount);
			Type(form,"textCheckNum","1001");
			Type(form,"textBankBranch","99-1234");
			Type(form,"textCarrierName",CARRIER);
		}

		private static void Finalize(TrialContext trialContext,string button) {
			On(trialContext,nameof(FormClaimPayEdit),form => Type(form,"textCheckNum","1001"));
			On(trialContext,nameof(FormClaimPayBatch),form => { });
			Edit(trialContext,form => Press(form,button),"");
		}

		///<summary>As Batch in Insurance Payments: the check, then the claims that it pays.</summary>
		public static void EnterCheck(TrialContext trialContext,string amount,params long[] arrayClaimNums) {
			ClaimPayment claimPayment=new ClaimPayment { CheckDate=DateTime.Today,IsPartial=true,ClinicNum=Rows.CLINIC };
			using(FormClaimPayEdit formClaimPayEdit=new FormClaimPayEdit(claimPayment) { IsNew=true }) {
				Show(trialContext,formClaimPayEdit,form => TypeCheck(form,amount));
			}
			if(claimPayment.ClaimPaymentNum==0) {
				return;
			}
			trialContext.Keys["check"]=claimPayment.ClaimPaymentNum;
			Batch(trialContext,form => AttachClaims(trialContext,form,arrayClaimNums));
		}

		///<summary>Typed where the claim's procedures stand in Edit Claim (FormClaimEdit.PayInPlace.cs). procedure: its name in Keys. arrayCells: the headings of the columns, and what is typed.</summary>
		private static void TypeInRow(TrialContext trialContext,Form formClaimEdit,string procedure,params (string column,string text)[] arrayCells) {
			TypeAt(trialContext,formClaimEdit,FindRow(trialContext,formClaimEdit,procedure),arrayCells);
		}

		private static void TypeAt(TrialContext trialContext,Form formClaimEdit,int row,params (string column,string text)[] arrayCells) {
			GridOD gridOD=Get<GridOD>(formClaimEdit,"gridProc");
			foreach((string column,string text) in arrayCells) {
				int col=gridOD.Columns.GetIndex(column);
				string refusal=(string)formClaimEdit.GetType().GetMethod("PayInPlace_GetRefusal",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic)!.Invoke(formClaimEdit,new object[] { col,row })!;
				if(refusal!="") {//the grid opens no editor there
					trialContext.Say("Not typed",refusal);
					continue;
				}
				Press(formClaimEdit,"gridProc_PayCellEnter",formClaimEdit,new ODGridClickEventArgs(col,row,MouseButtons.Left));
				gridOD.ListGridRows[row].Cells[col].Text=text;
				//As with each letter that a person types: else the next row that is begun writes this one's cells again from what the window has kept of it
				typeof(GridOD).GetField("_selectedCell",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic)!.SetValue(gridOD,new System.Drawing.Point(col,row));
				Press(formClaimEdit,"gridProc_PayCellTextChanged");
			}
		}

		public static void AttachClaims(TrialContext trialContext,Form formClaimPayBatch,params long[] arrayClaimNums) {
			GridOD gridOD=Get<GridOD>(formClaimPayBatch,"gridOut");
			for(int i=0;i<gridOD.ListGridRows.Count;i++) {
				gridOD.SetSelected(i,arrayClaimNums.Contains(((ClaimPaySplit)gridOD.ListGridRows[i].Tag).ClaimNum));
			}
			Press(formClaimPayBatch,"butAttach_Click");
			trialContext.Say("The check's amount and its claims",Get<TextBox>(formClaimPayBatch,"textAmount").Text+", "+Get<TextBox>(formClaimPayBatch,"textTotal").Text);
		}

		///<summary>The check's own window, with its claims.</summary>
		public static void Batch(TrialContext trialContext,Action<Form> action) {
			using FormClaimPayBatch formClaimPayBatch=new FormClaimPayBatch(ClaimPayments.GetOne(trialContext.Keys["check"]),isRefreshNeeded:true);
			Show(trialContext,formClaimPayBatch,action,"");
			SayClaims(trialContext);
			CheckSums(trialContext);
		}

		public static void EditCheck(TrialContext trialContext,Action<Form> action) {
			On(trialContext,nameof(FormClaimPayEdit),action);
			Batch(trialContext,form => Press(form,"butClaimPayEdit_Click"));
		}
		#endregion What a click does
	}
}
