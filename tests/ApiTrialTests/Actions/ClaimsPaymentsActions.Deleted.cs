// A save of money gets no answer, though it was done; the record is deleted, here or at another computer, and the same is entered again: then it has to be there, and the window must not take the answer to the first
// save for it.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;
using CodeBase;
using OpenPmsDental;
using OpenPmsDentalBusiness;
using static ApiTrialTests.Actions.ClaimsWindows;
using static ApiTrialTests.WindowParts;

namespace ApiTrialTests.Actions {
	public static partial class ClaimsPaymentsActions {
		private static IEnumerable<TrialAction> GetDeleted() {
			foreach(bool isElsewhere in new[] { false,true }) {
				string end=" gets no answer, is deleted "+(isElsewhere ? "at another computer" : "here")+", and is entered again";
				string amountCheck=isElsewhere ? "76.50" : "76";//each case its own, as nothing is taken away between two
				//How often it is there: after the first, after the deletion, at the end
				TrialAction Make(string name,Action<TrialContext> arrange,Action<TrialContext,Action<Action,Func<bool>>> enter,Func<TrialContext,string> count,Action<TrialContext> deleteHere,Func<TrialContext,string[]> deleteElsewhere,string operationId) {
					return new TrialAction("Deleted: "+name+end,arrange,x => {
						enter(x,(save,isOpen) => SaveCut(x,operationId,SaveBreaker.AFTER_THE_ANSWER,2,save,() => false));
						string first=count(x);
						if(isElsewhere) {
							RoutedConnection.Arrange(() => {
								foreach(string command in deleteElsewhere(x)) {
									DataCore.NonQ(command);
								}
							});
						}
						else {
							deleteHere(x);
						}
						string deleted=count(x);
						enter(x,(save,isOpen) => {
							save();
							if(isOpen() && count(x)==deleted) {//Said to be saved before and deleted since: the same button once more enters it
								save();
							}
						});
						x.Say("There, deleted, there again",first+", "+deleted+", "+count(x));
					}) { Permission=EnumPermType.InsPayCreate,User=TrialUser.Administrator };
				}
				string Count(string sql) => DataCore.GetScalar(sql);
				yield return Make("a check without a claim",x => { },(x,save) => {
					using FormClaimPayEdit formClaimPayEdit=new FormClaimPayEdit(new ClaimPayment { CheckDate=DateTime.Today,IsPartial=true,ClinicNum=Rows.CLINIC }) { IsNew=true };
					Show(x,formClaimPayEdit,form => {
						TypeCheck(form,amountCheck);
						save(() => Press(form,"butSave_Click"),() => form.DialogResult!=DialogResult.OK);
					},"");
				},x => Count("SELECT COUNT(*) FROM claimpayment WHERE CheckAmt="+amountCheck),x => {
					using FormClaimPayBatch formClaimPayBatch=new FormClaimPayBatch(ClaimPayments.GetOne(PIn.Long(Count("SELECT MAX(ClaimPaymentNum) FROM claimpayment WHERE CheckAmt="+amountCheck))),isRefreshNeeded:true);
					Show(x,formClaimPayBatch,form => Press(form,"butDelete_Click"),"");
				},x => new[] { "DELETE FROM claimpayment WHERE CheckAmt="+amountCheck },"createClaimPayment");
				yield return Make("This Claim Only",ArrangePaid,(x,save) => {
					On(x,nameof(FormClaimPayEdit),form => Type(form,"textCheckNum","1001"));
					On(x,nameof(FormClaimPayBatch),form => { });
					Edit(x,form => save(() => Press(form,"butThisClaimOnly_Click"),() => true),"");
				},x => GetRows(x.Keys["claim"]).Count(y => y.ClaimPaymentNum!=0 && ClaimPayments.GetOne(y.ClaimPaymentNum)!=null)+" rows on a check",x => {
					using FormClaimPayBatch formClaimPayBatch=new FormClaimPayBatch(ClaimPayments.GetOne(GetRows(x.Keys["claim"]).Max(y => y.ClaimPaymentNum)),isRefreshNeeded:true);
					Show(x,formClaimPayBatch,form => Press(form,"butDelete_Click"),"");
				},x => new[] { "DELETE FROM claimpayment WHERE ClaimPaymentNum IN(SELECT ClaimPaymentNum FROM claimproc WHERE ClaimNum="+POut.Long(x.Keys["claim"])+" AND ClaimPaymentNum!=0)",
					"UPDATE claimproc SET ClaimPaymentNum=0,SecDateTEdit=NOW()+INTERVAL 1 SECOND WHERE ClaimNum="+POut.Long(x.Keys["claim"]) },"createClaimPaymentBatch");
				string where(TrialContext x) => " FROM claimproc WHERE Status="+POut.Enum(ClaimProcStatus.Adjustment)+" AND PatNum="+POut.Long(x.Keys["patient"]);
				void Adjust(TrialContext x,ClaimProc claimProc,bool isNew,Action<Form> action,string close) {
					using FormInsAdj formInsAdj=new FormInsAdj(claimProc) { IsNew=isNew };
					Show(x,formInsAdj,action,close);
				}
				yield return Make("an insurance adjustment",x => ArrangeWork(x),(x,save) => Adjust(x,ClaimProcs.CreateInsPlanAdjustment(x.Keys["patient"],x.Keys["plan"],x.Keys["inssub"]),true,form => {
					Type(form,"textInsUsed","300");
					Type(form,"textDedUsed","50");
					save(() => Press(form,"butSave_Click"),() => form.DialogResult!=DialogResult.OK);
				},""),x => Count("SELECT COUNT(*)"+where(x)),x => Adjust(x,ClaimProcs.GetOneClaimProc(PIn.Long(Count("SELECT MAX(ClaimProcNum)"+where(x)))),false,form => { },"butDelete_Click"),x => new[] { "DELETE"+where(x) },
					"createInsuranceAdjustment");
				yield return Make("a patient's payment",LedgerWindows.ArrangeFamily,(x,save) => LedgerWindows.AddPayment(x,x.Keys["patient"],0,form => {
					Type(form,"textAmount","76");
					Type(form,"textCheckNum","1001");
					save(() => Press(form,"butSave_Click"),() => form.DialogResult!=DialogResult.OK);
				},""),x => Count("SELECT COUNT(*) FROM payment WHERE PatNum="+POut.Long(x.Keys["patient"])),x => LedgerWindows.EditPayment(x,PIn.Long(Count("SELECT MAX(PayNum) FROM payment WHERE PatNum="+POut.Long(x.Keys["patient"]))),form =>
					Press(form,"butDeletePayment_Click"),""),x => new[] { "DELETE FROM paysplit WHERE PatNum="+POut.Long(x.Keys["patient"]),"DELETE FROM payment WHERE PatNum="+POut.Long(x.Keys["patient"]) },"savePayment");
				yield return Make("a patient's adjustment",LedgerWindows.ArrangeFamily,(x,save) => LedgerActions.AddAdjustment(x,0,form => {
					Type(form,"textAmount","76");
					LedgerWindows.Pick(form,"listTypePos","Misc Pos Adjustment");
					save(() => Press(form,"butSave_Click"),() => form.DialogResult!=DialogResult.OK);
				},""),x => Count("SELECT COUNT(*) FROM adjustment WHERE PatNum="+POut.Long(x.Keys["patient"])),x => {
					x.Keys["adjustment"]=PIn.Long(Count("SELECT MAX(AdjNum) FROM adjustment WHERE PatNum="+POut.Long(x.Keys["patient"])));
					LedgerActions.EditAdjustment(x,form => { },"butDelete_Click");
				},x => new[] { "DELETE FROM adjustment WHERE PatNum="+POut.Long(x.Keys["patient"]) },"createAdjustment");
			}
		}
	}
}
