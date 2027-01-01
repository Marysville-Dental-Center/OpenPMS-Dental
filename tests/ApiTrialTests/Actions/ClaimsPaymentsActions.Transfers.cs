// A claim whose total payment was spread over its procedures, paid in every way, also when the save changes a transfer or a transfer has no date; and payments whose connection is cut while they are saved.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Windows.Forms;
using CodeBase;
using OpenPmsDental;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using static ApiTrialTests.Actions.ClaimsWindows;
using static ApiTrialTests.WindowParts;
using ApiArea=OpenPmsDentalBusiness.Api.ApiArea;
using ApiAuthMethod=OpenPmsDentalBusiness.Api.ApiAuthMethod;
using ApiConnection=OpenPmsDentalBusiness.Api.ApiConnection;
using ApiRouting=OpenPmsDentalBusiness.Api.ApiRouting;

namespace ApiTrialTests.Actions {
	public static partial class ClaimsPaymentsActions {
		private const string RECEIVE="receiveClaimPayment";

		public static readonly TrialAction[] ActionsOfTransfers=GetWithTransfers().Concat(GetOfEarlierDay()).Concat(GetCut()).Concat(GetCutTotalsAndChecks()).Concat(GetKilled()).Concat(GetTwice()).Concat(GetOldWindow()).Concat(GetOwnSteps()).Concat(GetUnderKeys()).Concat(GetAway()).Concat(GetTimedOut()).Concat(GetDeleted()).Select(WithChangeBack).ToArray();

		#region Transfers that the save changes, or without a date
		private static IEnumerable<TrialAction> GetWithTransfers() {
			foreach(bool isUndated in new[] { false,true }) {
				string start="Transfers"+(isUndated ? " without a date" : "")+": ";
				foreach(bool isChanged in new[] { false,true }) {
					string end=isChanged ? ", and a transfer's amount is changed" : "";
					yield return new TrialAction(start+"a row that waits is received in Edit Claim"+end,x => ArrangeTransfers(x,null,isUndated),x => InRows(x,isChanged,("crown","500"))) {
						Permission=EnumPermType.InsPayCreate,User=TrialUser.Administrator };
					yield return new TrialAction(start+"a payment is corrected in Edit Claim"+end,x => ArrangeTransfers(x,400,isUndated),x => InRows(x,isChanged,("crown","350"))) {
						Permission=EnumPermType.InsPayEdit,User=TrialUser.Administrator };
					yield return new TrialAction(start+"one save corrects a payment and receives another"+end,x => ArrangeTransfers(x,null,isUndated),x => InRows(x,isChanged,("filling","75"),("crown","500"))) {
						Permission=EnumPermType.InsPayCreate,User=TrialUser.Administrator };
				}
				yield return new TrialAction(start+"By Procedure for the row that waits",x => ArrangeTransfers(x,null,isUndated),x => {
					On(x,nameof(FormClaimPayTotal),form => TypePaid(form,0,"500"));
					Edit(x,form => {
						SelectRow(x,form,"crown");
						Press(form,"butPayProc_Click");
					});
					SayAll(x);
				}) { Permission=EnumPermType.InsPayCreate,User=TrialUser.Administrator };
				yield return new TrialAction(start+"a payment as a total",x => {
					ArrangeTransfers(x,null,isUndated);
					SetWaiting(x);
					SetPrefs((PrefName.ClaimPayByTotalSplitsAuto,"0"));
				},x => {
					On(x,nameof(FormClaimProc),form => {
						Type(form,"textInsPayAmt","25");
						Press(form,"textInsPayAmt_Leave");
					});
					Edit(x,form => Press(form,"butPayTotal_Click"));
					SayAll(x);
				}) { Permission=EnumPermType.InsPayCreate,User=TrialUser.Administrator };
				yield return new TrialAction(start+"a payment as a total, its amount left as it is filled in",x => {
					ArrangeTransfers(x,null,isUndated);
					SetWaiting(x);
					SetPrefs((PrefName.ClaimPayByTotalSplitsAuto,"0"));
				},x => {
					On(x,nameof(FormClaimProc),form => { });
					Edit(x,form => Press(form,"butPayTotal_Click"));
					SayAll(x);
				}) { Permission=EnumPermType.InsPayCreate,User=TrialUser.Administrator };
				foreach(bool isChanged in new[] { false,true }) {
					yield return new TrialAction(start+"a payment as a total, split over the procedures"+(isChanged ? ", and one amount is changed" : ""),x => {
						ArrangeTransfers(x,null,isUndated);
						SetWaiting(x);
						//A claim with a received row takes no total that is split
						DataCore.NonQ("UPDATE claimproc SET Status="+POut.Enum(ClaimProcStatus.NotReceived)+",InsPayAmt=0,DateCP='0001-01-01' WHERE IsTransfer=0 AND ProcNum!=0 AND ClaimNum="+POut.Long(x.Keys["claim"]));
						DataCore.NonQ("UPDATE claimproc SET Status="+POut.Enum(ClaimProcStatus.Supplemental)+" WHERE Status="+POut.Enum(ClaimProcStatus.Received)+" AND ClaimNum="+POut.Long(x.Keys["claim"]));
						SetPrefs((PrefName.ClaimPayByTotalSplitsAuto,"1"));
					},x => {
						On(x,nameof(InputBox),form => Get<List<System.Windows.Controls.UserControl>>(form,"ListControls").OfType<WpfControls.UI.TextVDouble>().First().Text="600","butOK_Click");
						On(x,nameof(FormClaimPayTotal),form => {
							if(isChanged) {
								TypePaid(form,0,"50");
							}
						});
						Edit(x,form => Press(form,"butPayTotal_Click"));
						SetPrefs((PrefName.ClaimPayByTotalSplitsAuto,"0"));
						SayAll(x);
					}) { Permission=EnumPermType.InsPayCreate,User=TrialUser.Administrator };
				}
				yield return new TrialAction(start+"a supplemental payment",x => ArrangeTransfers(x,400,isUndated),x => {
					On(x,nameof(FormClaimPayTotal),form => TypePaid(form,0,"25"));
					Edit(x,form => {
						SelectRow(x,form,"crown");
						Press(form,"butPaySupp_Click");
					});
					SayAll(x);
				}) { Permission=EnumPermType.InsPayCreate,User=TrialUser.Administrator };
			}
		}

		///<summary>What was paid five days ago by somebody else keeps its day and its user, and the new row beside it has those of now.</summary>
		private static IEnumerable<TrialAction> GetOfEarlierDay() {
			TrialAction Make(string name,double? paidCrown,Action<TrialContext> act) {
				return new TrialAction("Paid on an earlier day: "+name,x => {
					ArrangeSpread(x,60,paidCrown,240);
					DataCore.NonQ("UPDATE claimproc SET DateSuppReceived=CURDATE()-INTERVAL 5 DAY,SecUserNumEntry="+POut.Long(Userods.GetUserByName(TrialUser.Administrator,false)!.UserNum)
						+",SecDateEntry=CURDATE()-INTERVAL 5 DAY WHERE Status IN(1,4) AND ClaimNum="+POut.Long(x.Keys["claim"]));
					if(paidCrown==null) {
						SetWaiting(x);
					}
					SetPrefs((PrefName.ClaimPayByTotalSplitsAuto,"0"));
				},x => {
					act(x);
					SayShares(x,"After it");
				}) { Permission=EnumPermType.InsPayCreate };
			}
			yield return Make("a payment as a total",null,x => {
				On(x,nameof(FormClaimProc),form => {
					Type(form,"textInsPayAmt","25");
					Press(form,"textInsPayAmt_Leave");
				});
				Edit(x,form => Press(form,"butPayTotal_Click"));
			});
			yield return Make("a supplemental payment",400,x => Edit(x,form => PaySupplementalOf25(x,form)));
			yield return Make("By Procedure for the row that waits",null,x => {
				On(x,nameof(FormClaimPayTotal),form => TypePaid(form,0,"500"));
				Edit(x,form => {
					SelectRow(x,form,"crown");
					Press(form,"butPayProc_Click");
				});
			});
		}

		///<summary>60.00 for the filling, for the crown paidCrown (null: it waits), and 240.00 as a total that was spread; with a snapshot at the payment and a schedule of allowed fees.</summary>
		public static void ArrangeTransfers(TrialContext trialContext,double? paidCrown,bool isUndated) {
			ArrangeBesides(trialContext,x => ArrangeSpread(x,60,paidCrown,240));
			if(isUndated) {
				RemoveDates(trialContext);
			}
		}

		///<summary>A claim that is received takes no payment as a total.</summary>
		private static void SetWaiting(TrialContext trialContext) {
			DataCore.NonQ("UPDATE claim SET ClaimStatus='S',DateReceived='0001-01-01' WHERE ClaimNum="+POut.Long(trialContext.Keys["claim"]));
		}

		public static void RemoveDates(TrialContext trialContext) {
			DataCore.NonQ("UPDATE claimproc SET DateCP='0001-01-01' WHERE IsTransfer=1 AND ClaimNum="+POut.Long(trialContext.Keys["claim"]));
		}

		private static void InRows(TrialContext trialContext,bool isTransferChanged,params (string procedure,string paid)[] arrayPaid) {
			Edit(trialContext,form => {
				foreach((string procedure,string paid) in arrayPaid) {
					TypeInRow(trialContext,form,procedure,("Ins Pay",paid));
				}
				if(isTransferChanged) {
					TypeInTransfer(trialContext,form,"33");
				}
				Press(form,"butSavePayment_Click");
			});
			SayAll(trialContext);
		}

		///<summary>The row of the transfer to the filling.</summary>
		private static void TypeInTransfer(TrialContext trialContext,Form formClaimEdit,string paid) {
			TypeAt(trialContext,formClaimEdit,Get<GridOD>(formClaimEdit,"gridProc").ListGridRows.FindIndex(x => x.Tag is ClaimProc claimProc && claimProc.IsTransfer && claimProc.ProcNum==trialContext.Keys["filling"]),("Ins Pay",paid));
		}

		private static void SayAll(TrialContext trialContext) {
			SayBesides(trialContext);
			SayShares(trialContext,"After it");
		}
		#endregion Transfers that the save changes, or without a date

		#region The connection is cut
		///<summary>Each moment, in milliseconds after the save went out, once with the program's own second try and once without; the last moment: the save is done and only its answer is lost.</summary>
		public static IEnumerable<(int Ms,int Times,string When)> GetCuts() {
			return new[] { 1,2 }.SelectMany(times => new[] { 15,60,150,300,600,SaveBreaker.AFTER_THE_ANSWER }.Select(ms => (ms,times,(ms==SaveBreaker.AFTER_THE_ANSWER ? "the answer is lost"
				: "the connection is cut after "+ms+" ms")+(times==1 ? ", and the program tries again" : " twice, and it is saved again"))));
		}

		private static IEnumerable<TrialAction> GetCut() {
			foreach((int ms,int times,string when) in GetCuts()) {
				{
					yield return new TrialAction("Cut, Edit Claim's rows: "+when,x => ArrangeSpread(x,60,null,240),x => {
						Edit(x,form => {
							TypeInRow(x,form,"filling",("Ins Pay","75"));
							TypeInRow(x,form,"crown",("Ins Pay","500"));
							SaveCut(x,RECEIVE,ms,times,() => Press(form,"butSavePayment_Click"),() => Get<Control>(form,"butSavePayment").Enabled);
						});
						SayShares(x,"After it");
					}) { Permission=EnumPermType.InsPayCreate };
					yield return new TrialAction("Cut, By Procedure: "+when,x => ArrangeSpread(x,60,null,240),x => {
						On(x,nameof(FormClaimPayTotal),form => TypePaid(form,0,"500"));
						Edit(x,form => {
							void Pay() {
								SelectRow(x,form,"crown");
								Press(form,"butPayProc_Click");
							}
							SaveCut(x,RECEIVE,ms,times,Pay,() => IsShownWaiting(x,form));
						});
						SayShares(x,"After it");
					}) { Permission=EnumPermType.InsPayCreate };
					yield return new TrialAction("Cut, a supplemental payment: "+when,x => ArrangeSpread(x,60,400,240),x => {
						On(x,nameof(FormClaimPayTotal),form => TypePaid(form,0,"25"));
						Edit(x,form => {
							void Pay() {
								SelectRow(x,form,"crown");
								Press(form,"butPaySupp_Click");
							}
							SaveCut(x,RECEIVE,ms,times,Pay,() => !IsShownSupplemental(form));
						});
						SayShares(x,"After it");
					}) { Permission=EnumPermType.InsPayCreate };
					if(times==1) {
						continue;
					}
					string whenSaved=when.Replace("and it is saved again","and only Save is pressed");
					yield return new TrialAction("Cut, By Procedure: "+whenSaved,x => ArrangeSpread(x,60,null,240),x => {
						On(x,nameof(FormClaimPayTotal),form => TypePaid(form,0,"500"));
						Edit(x,form => SaveCut(x,RECEIVE,ms,times,() => {
							SelectRow(x,form,"crown");
							Press(form,"butPayProc_Click");
						},() => false));
						SayShares(x,"After it");
					}) { Permission=EnumPermType.InsPayCreate };
					yield return new TrialAction("Cut, a supplemental payment: "+whenSaved,x => ArrangeSpread(x,60,400,240),x => {
						Edit(x,form => SaveCut(x,RECEIVE,ms,times,() => PaySupplementalOf25(x,form),() => false));
						SayShares(x,"After it");
					}) { Permission=EnumPermType.InsPayCreate };
				}
			}
		}

		///<summary>By what the window has, which staff go by.</summary>
		private static bool IsShownWaiting(TrialContext trialContext,Form formClaimEdit) {
			return ((ClaimProc)Get<GridOD>(formClaimEdit,"gridProc").ListGridRows[FindRow(trialContext,formClaimEdit,"crown")].Tag).Status==ClaimProcStatus.NotReceived;
		}

		private static bool IsShownSupplemental(Form formClaimEdit) {
			return Get<GridOD>(formClaimEdit,"gridProc").ListGridRows.Any(x => x.Tag is ClaimProc claimProc && claimProc.Status==ClaimProcStatus.Supplemental && !claimProc.IsTransfer);
		}

		///<summary>save is pressed with the connection cut; once more when isToDo says that the window still has it to save. What stands between the two is everything of the save or nothing, else it is said.</summary>
		public static void SaveCut(TrialContext trialContext,string operationId,int ms,int times,Action save,Func<bool> isToDo) {
			if(!ApiRouting.IsRouted(ApiArea.Claims)) {
				save();
				return;
			}
			string before=GetState(trialContext);
			SaveBreaker.Note("");
			SaveBreaker.Arm(operationId,ms,times);
			try {
				save();
				Thread.Sleep(1500);//what the service still does of it
				string between=GetState(trialContext);
				int countCut=SaveBreaker.CountCut;
				bool isAgain=countCut==times && times>1 && isToDo();
				SaveBreaker.Note("cut "+countCut+" times; "+(between==before ? "nothing is saved" : "something is saved")+(isAgain ? "; saved again" : ""));
				if(countCut!=times) {
					trialContext.Say("NOT CUT",countCut+" of "+times);
				}
				if(isAgain) {
					save();
					Thread.Sleep(300);
				}
				string after=GetState(trialContext);
				SaveBreaker.Note("before: "+before);
				SaveBreaker.Note("between: "+between);
				SaveBreaker.Note("after: "+after);
				if(between!=before && between!=after) {
					trialContext.Say("HALF SAVED",between+" | in the end "+after);
				}
			}
			finally {
				SaveBreaker.End();
			}
		}

		///<summary>All that a payment writes of the claim, without the times.</summary>
		internal static string GetState(TrialContext trialContext) {
			if(!trialContext.Keys.TryGetValue("claim",out long claimNum) || !trialContext.Keys.ContainsKey("patient")) {//a check alone
				return "checks "+CountChecks();
			}
			string claim=POut.Long(claimNum);
			string Get(string command) => DataCore.GetScalar(command);
			return "claim "+Get("SELECT CONCAT_WS(',',ClaimStatus,DateReceived,InsPayAmt,DedApplied,WriteOff) FROM claim WHERE ClaimNum="+claim)
				+"; rows "+Get("SELECT GROUP_CONCAT(CONCAT_WS(',',ProcNum>0,Status,InsPayAmt,DedApplied,WriteOff,IsTransfer) ORDER BY ProcNum,IsTransfer,Status,InsPayAmt SEPARATOR ' ') FROM claimproc WHERE ClaimNum="+claim)
				+"; tracking "+Get("SELECT COUNT(*) FROM claimtracking WHERE ClaimNum="+claim)
				+"; snapshots "+Get("SELECT COUNT(*) FROM claimsnapshot INNER JOIN claimproc ON claimproc.ClaimProcNum=claimsnapshot.ClaimProcNum WHERE claimproc.ClaimNum="+claim)
				+"; checks "+CountChecks()
				+"; audit "+Get("SELECT COUNT(*) FROM securitylog WHERE PatNum="+POut.Long(trialContext.Keys["patient"])+" AND PermType IN ("+(int)EnumPermType.InsPayCreate+","+(int)EnumPermType.InsPayEdit+","+(int)EnumPermType.InsWriteOffEdit+")");
		}

		///<summary>By a total, whose row is new or whose amount the window spreads, and the insurance check itself: of the claim alone, and one that is entered first and gets its claims after.</summary>
		private static IEnumerable<TrialAction> GetCutTotalsAndChecks() {
			foreach((int ms,int times,string when) in GetCuts()) {
				yield return new TrialAction("Cut, a payment as a total: "+when,x => {
					ArrangeSpread(x,60,null,240);
					SetWaiting(x);
					SetPrefs((PrefName.ClaimPayByTotalSplitsAuto,"0"));
				},x => {
					On(x,nameof(FormClaimProc),form => {
						Type(form,"textInsPayAmt","25");
						Press(form,"textInsPayAmt_Leave");
					});
					Edit(x,form => SaveCut(x,RECEIVE,ms,times,() => Press(form,"butPayTotal_Click"),() => !GetRows(x.Keys["claim"]).Exists(y => y.ProcNum==0 && y.InsPayAmt==25)));
					SayShares(x,"After it");
				}) { Permission=EnumPermType.InsPayCreate };
				yield return new TrialAction("Cut, a total that the window spreads: "+when,x => {
					ArrangeSent(x);//a claim with a received row takes no total that is spread
					SetPrefs((PrefName.ClaimPayByTotalSplitsAuto,"1"));
				},x => {
					On(x,nameof(InputBox),form => Get<List<System.Windows.Controls.UserControl>>(form,"ListControls").OfType<WpfControls.UI.TextVDouble>().First().Text="600","butOK_Click");
					On(x,nameof(FormClaimPayTotal),form => { });
					Edit(x,form => SaveCut(x,RECEIVE,ms,times,() => Press(form,"butPayTotal_Click"),() => IsShownWaiting(x,form)));
					SayShares(x,"After it");
					SetPrefs((PrefName.ClaimPayByTotalSplitsAuto,"0"));
				}) { Permission=EnumPermType.InsPayCreate };
				yield return new TrialAction("Cut, the check of the claim: "+when,ArrangePaid,x => {
					On(x,nameof(FormClaimPayEdit),form => Type(form,"textCheckNum","1001"));
					On(x,nameof(FormClaimPayBatch),form => { });
					Edit(x,form => SaveCut(x,"createClaimPaymentBatch",ms,times,() => Press(form,"butThisClaimOnly_Click"),() => GetRows(x.Keys["claim"]).Exists(y => y.ClaimPaymentNum==0)),"");
					x.Say("Checks",CountChecks());
				}) { Permission=EnumPermType.InsPayCreate };
				yield return new TrialAction("Cut, the check of two claims: "+when,ArrangeTwoPaid,x => {
					On(x,nameof(FormClaimPayEdit),form => Type(form,"textCheckNum","1001"));
					On(x,nameof(FormClaimPayBatch),form => { });
					Edit(x,form => SaveCut(x,"createClaimPaymentBatch",ms,times,() => Press(form,"butBatch_Click"),() => GetRows(x.Keys["claim"]).Exists(y => y.ClaimPaymentNum==0)),"");
					x.Say("Checks",CountChecks());
				}) { Permission=EnumPermType.InsPayCreate };
				yield return new TrialAction("Cut, a check that gets its claims after: "+when,ArrangePaid,x => {
					ClaimPayment claimPayment=new ClaimPayment { CheckDate=DateTime.Today,IsPartial=true,ClinicNum=Rows.CLINIC };
					using(FormClaimPayEdit formClaimPayEdit=new FormClaimPayEdit(claimPayment) { IsNew=true }) {
						Show(x,formClaimPayEdit,form => {
							TypeCheck(form,"600");
							SaveCut(x,"createClaimPayment",ms,times,() => Press(form,"butSave_Click"),() => form.DialogResult!=DialogResult.OK);
						},"");
					}
					if(claimPayment.ClaimPaymentNum!=0) {
						x.Keys["check"]=claimPayment.ClaimPaymentNum;
						Batch(x,form => AttachClaims(x,form,x.Keys["claim"]));
					}
					x.Say("Checks",CountChecks());
				}) { Permission=EnumPermType.InsPayCreate };
			}
		}

		private const string TRY_AGAIN="Try it once more now?";

		private static void PaySupplementalOf25(TrialContext trialContext,Form formClaimEdit) {
			On(trialContext,nameof(FormClaimPayTotal),form => TypePaid(form,0,"25"));
			SelectRow(trialContext,formClaimEdit,"crown");
			Press(formClaimEdit,"butPaySupp_Click");
		}

		private static int CountSupplemental(TrialContext trialContext) {
			return GetRows(trialContext.Keys["claim"]).Count(x => x.Status==ClaimProcStatus.Supplemental && !x.IsTransfer && x.InsPayAmt==25);
		}

		///<summary>What really happens twice has to be there twice; what somebody enters again because it seemed lost, once. And a check whose changes are cut.</summary>
		private static IEnumerable<TrialAction> GetTwice() {
			yield return new TrialAction("Twice, two supplemental payments of one amount, both meant, in one window",ArrangePaid,x => {
				Edit(x,form => {
					PaySupplementalOf25(x,form);
					PaySupplementalOf25(x,form);
				});
				x.Say("Payments of 25.00",CountSupplemental(x));
			}) { Permission=EnumPermType.InsPayCreate };
			yield return new TrialAction("Twice, two supplemental payments of one amount, both meant, in two windows",ArrangePaid,x => {
				Edit(x,form => PaySupplementalOf25(x,form));
				Edit(x,form => PaySupplementalOf25(x,form));
				x.Say("Payments of 25.00",CountSupplemental(x));
			}) { Permission=EnumPermType.InsPayCreate };
			yield return new TrialAction("Twice, two payments as a total of one amount, both meant",ArrangeSent,x => {
				On(x,nameof(FormClaimProc),form => {
					Type(form,"textInsPayAmt","25");
					Press(form,"textInsPayAmt_Leave");
				});
				Edit(x,form => Press(form,"butPayTotal_Click"));
				Edit(x,form => Press(form,"butPayTotal_Click"));
			}) { Permission=EnumPermType.InsPayCreate };
			foreach(DialogResult dialogResult in new[] { DialogResult.Yes,DialogResult.No }) {
				yield return new TrialAction("Twice, the answer of a supplemental payment is lost, and a real second one of the same amount is entered after ("+dialogResult+" to another try)",ArrangePaid,x => {
					x.Answers[TRY_AGAIN]=dialogResult;
					Edit(x,form => SaveCut(x,RECEIVE,SaveBreaker.AFTER_THE_ANSWER,2,() => PaySupplementalOf25(x,form),() => CountSupplemental(x)==0));
					Edit(x,form => PaySupplementalOf25(x,form));
					x.Say("Payments of 25.00",CountSupplemental(x));
				}) { Permission=EnumPermType.InsPayCreate };
			}
			foreach(int ms in new[] { 15,60,150,300,600,SaveBreaker.AFTER_THE_ANSWER }) {
				yield return new TrialAction("Twice, a supplemental payment without an answer ("+(ms==SaveBreaker.AFTER_THE_ANSWER ? "lost" : "cut after "+ms+" ms")+"), No to another try, closed, opened again, and entered again when it isn't there",ArrangePaid,x => {
					x.Answers[TRY_AGAIN]=DialogResult.No;
					Edit(x,form => SaveCut(x,RECEIVE,ms,2,() => PaySupplementalOf25(x,form),() => false));
					Edit(x,form => {
						if(CountSupplemental(x)==0) {
							PaySupplementalOf25(x,form);
						}
					});
					x.Say("Payments of 25.00",CountSupplemental(x));
				}) { Permission=EnumPermType.InsPayCreate };
			}
			foreach((int ms,int times,string when) in GetCuts()) {
				yield return new TrialAction("Cut, a check's number and note are changed: "+when,ArrangeCheck,x => {
					On(x,nameof(FormClaimPayEdit),form => {
						Type(form,"textCheckNum","2002");
						Type(form,"textNote","Example note");
						SaveCut(x,"updateClaimPayment",ms,times,() => Press(form,"butSave_Click"),() => form.DialogResult!=DialogResult.OK);
					},"");
					Batch(x,form => Press(form,"butClaimPayEdit_Click"));
					x.Say("Checks",CountChecks());
				}) { Permission=EnumPermType.InsPayEdit };
			}
			yield return CountLater("Cut, what all of it comes to two minutes later");
		}

		///<summary>For the end of a list: the service finishes by itself, in about a minute, what was cut off. It has to be there once then, too.</summary>
		public static TrialAction CountLater(string name) {
			return new TrialAction(name,ArrangePaid,x => {
				if(ApiRouting.IsRouted(ApiArea.Claims)) {
					Thread.Sleep(120000);//an action has three minutes in all
				}
				x.Say("Rows",DataCore.GetScalar("SELECT CONCAT_WS(' ',COUNT(*),ROUND(SUM(InsPayAmt),2),ROUND(SUM(WriteOff),2),SUM(IsTransfer)) FROM claimproc"));
				x.Say("Claims",DataCore.GetScalar("SELECT CONCAT_WS(' ',COUNT(*),ROUND(SUM(InsPayAmt),2),ROUND(SUM(WriteOff),2),SUM(ClaimStatus='R')) FROM claim"));
				x.Say("Checks",CountChecks());
			});
		}

		#region Edit Claim is saved, and it shows the claim as it was before a payment
		///<summary>A payment that Edit Claim doesn't show, as its answer was lost or as it was entered elsewhere meanwhile, has to be there after its Save. isMarked: the claim's status is Received, so that Save asks whether
		///all items are to be marked received, and writes the rows that the window has.</summary>
		private static IEnumerable<TrialAction> GetOldWindow() {
			foreach(bool isMarked in new[] { true,false }) {
				string end=isMarked ? ", then Save marks all received" : ", then Save of a claim that is only sent";
				void Arrange(TrialContext x,double? paidCrown) {
					ArrangeSpread(x,60,paidCrown,240);
					if(!isMarked) {
						SetWaiting(x);
					}
				}
				TrialAction Make(string name,double? paidCrown,Action<TrialContext,Form> pay,bool isSplitByTotal=false) {
					return new TrialAction("Old window: "+name+end,x => {
						if(isSplitByTotal) {//a claim with a received row takes none
							ArrangeSent(x);
						}
						else {
							Arrange(x,paidCrown);
						}
						SetPrefs((PrefName.ClaimPayByTotalSplitsAuto,isSplitByTotal ? "1" : "0"));
					},x => {
						Edit(x,form => {
							pay(x,form);
							Type(form,"textNote","Example note");
							PressSave(x,form);
						},"");
						SetPrefs((PrefName.ClaimPayByTotalSplitsAuto,"0"));
						SayShares(x,"After Save");
					}) { Permission=EnumPermType.InsPayCreate };
				}
				void Lose(TrialContext x,Action pay) => SaveCut(x,RECEIVE,SaveBreaker.AFTER_THE_ANSWER,2,pay,() => false);
				yield return Make("payments in the rows get no answer",null,(x,form) => {
					TypeInRow(x,form,"crown",("Ins Pay","500"));
					Lose(x,() => Press(form,"butSavePayment_Click"));
				});
				yield return Make("By Procedure gets no answer",null,(x,form) => Lose(x,() => PayCrown(x,form)));
				yield return Make("a supplemental payment gets no answer",400,(x,form) => Lose(x,() => PaySupplementalOf25(x,form)));
				if(!isMarked) {//a received claim takes none
					yield return Make("a payment as a total gets no answer",null,(x,form) => {
						On(x,nameof(FormClaimProc),formClaimProc => {
							Type(formClaimProc,"textInsPayAmt","25");
							Press(formClaimProc,"textInsPayAmt_Leave");
						});
						Lose(x,() => Press(form,"butPayTotal_Click"));
					});
					yield return Make("a total that the window spreads gets no answer",null,(x,form) => {
						On(x,nameof(InputBox),inputBox => Get<List<System.Windows.Controls.UserControl>>(inputBox,"ListControls").OfType<WpfControls.UI.TextVDouble>().First().Text="600","butOK_Click");
						On(x,nameof(FormClaimPayTotal),formClaimPayTotal => { });
						Lose(x,() => Press(form,"butPayTotal_Click"));
					},isSplitByTotal:true);
				}
				//In a second window of the same claim, as at another computer; every answer comes
				yield return Make("somebody else pays By Procedure meanwhile",null,(x,form) => Edit(x,formOther => PayCrown(x,formOther)));
				yield return Make("somebody else corrects a payment meanwhile",400,(x,form) => Edit(x,formOther => {
					TypeInRow(x,formOther,"crown",("Ins Pay","350"));
					Press(formOther,"butSavePayment_Click");
				}));
				yield return Make("somebody else enters a supplemental payment meanwhile",400,(x,form) => Edit(x,formOther => PaySupplementalOf25(x,formOther)));
			}
		}

		///<summary>The answer is lost and the network stays away for a while. Somebody tries it again meanwhile, and once more when it is back.</summary>
		private static void StayAway(Action tryAgain) {
			if(!ApiRouting.IsRouted(ApiArea.Claims)) {
				return;
			}
			SaveBreaker.TakeNetworkAway();
			try {
				for(int i=0;i<3;i++) {
					tryAgain();
					Thread.Sleep(50000);
				}
			}
			finally {
				SaveBreaker.End();
			}
			Thread.Sleep(5000);
		}

		private static IEnumerable<TrialAction> GetAway() {
			foreach(DialogResult dialogResult in new[] { DialogResult.Yes,DialogResult.No }) {
				yield return new TrialAction("Away: a supplemental payment gets no answer, the network is away for some minutes, and it is entered again when it isn't there ("+dialogResult+" to another try)",ArrangePaid,x => {
					x.Answers[TRY_AGAIN]=dialogResult;
					Edit(x,form => {
						SaveCut(x,RECEIVE,SaveBreaker.AFTER_THE_ANSWER,2,() => PaySupplementalOf25(x,form),() => false);
						StayAway(() => PaySupplementalOf25(x,form));
						if(!IsShownSupplemental(form)) {
							PaySupplementalOf25(x,form);
						}
					});
					x.Say("Payments of 25.00",CountSupplemental(x));
				}) { Permission=EnumPermType.InsPayCreate };
			}
			foreach(bool isClosed in new[] { false,true }) {
				string amount=isClosed ? "79.50" : "79";//each case its own, as nothing is taken away between two
				yield return new TrialAction("Away: a new check gets no answer, the network is away for some minutes, and it is saved again "+(isClosed ? "in a new window" : "in the same window"),x => { },x => {
					void Add(Action<Form> action) {
						ClaimPayment claimPayment=new ClaimPayment { CheckDate=DateTime.Today,IsPartial=true,ClinicNum=Rows.CLINIC };
						using FormClaimPayEdit formClaimPayEdit=new FormClaimPayEdit(claimPayment) { IsNew=true };
						Show(x,formClaimPayEdit,form => {
							TypeCheck(form,amount);
							action(form);
						},"");
					}
					bool isSaved=false;
					Add(form => {
						SaveCut(x,"createClaimPayment",SaveBreaker.AFTER_THE_ANSWER,2,() => Press(form,"butSave_Click"),() => false);
						StayAway(() => Press(form,"butSave_Click"));
						if(!isClosed && form.DialogResult!=DialogResult.OK) {
							Press(form,"butSave_Click");
						}
						isSaved=form.DialogResult==DialogResult.OK;
					});
					if(isClosed && !isSaved) {
						Add(form => Press(form,"butSave_Click"));
					}
					x.Say("Checks of "+amount,DataCore.GetScalar("SELECT COUNT(*) FROM claimpayment WHERE CheckAmt="+amount));
				}) { Permission=EnumPermType.InsPayCreate };
			}
		}

		///<summary>As Away, but so long that the session at the service times out: the next save opens a new one for the same sign-in, and still has to be known as the one that got no answer. With an idle time of one minute.</summary>
		private static IEnumerable<TrialAction> GetTimedOut() {
			void OpenSession() {
				if(ApiRouting.IsRouted(ApiArea.Claims)) {
					ApiConnection.EndSession();
					ApiConnection.NoteSignIn(Security.CurUser,ApiAuthMethod.Password);
					ApiConnection.GetSession();
				}
			}
			void Pause() {
				if(!ApiRouting.IsRouted(ApiArea.Claims)) {
					return;
				}
				long sessionNum=ApiConnection.GetSession().SessionNum;
				SaveBreaker.TakeNetworkAway();
				Thread.Sleep(75000);
				SaveBreaker.End();
				Security.DateTimeLastActivity=DateTime.Now;//somebody is back at the keyboard
				if(ApiConnection.GetSession().SessionNum==sessionNum) {
					SaveBreaker.Note("The session is still the same: the next save finds out.");
				}
			}
			foreach(bool isClosed in new[] { false,true }) {
				string end=" gets no answer, the session times out, and it is saved again "+(isClosed ? "in a new window" : "in the same window");
				TrialAction Make(string name,Action<TrialContext> arrange,string operationId,Action<TrialContext,Action<Form>> add,Func<TrialContext,string> count) {
					return new TrialAction("Timed out: "+name+end,arrange,x => {
						string minutes=PrefC.GetString(PrefName.SecurityLogOffAfterMinutes);
						SetPrefs((PrefName.SecurityLogOffAfterMinutes,"1"));
						OpenSession();
						try {
							bool isSaved=false;
							add(x,form => {
								SaveCut(x,operationId,SaveBreaker.AFTER_THE_ANSWER,2,() => Press(form,"butSave_Click"),() => false);
								Pause();
								if(!isClosed && form.DialogResult!=DialogResult.OK) {
									Press(form,"butSave_Click");
								}
								isSaved=form.DialogResult==DialogResult.OK;
							});
							if(!isSaved) {
								add(x,form => Press(form,"butSave_Click"));
							}
						}
						finally {
							SetPrefs((PrefName.SecurityLogOffAfterMinutes,minutes));
							OpenSession();
						}
						x.Say("There",count(x));
					}) { Permission=EnumPermType.InsPayCreate,User=TrialUser.Administrator };
				}
				string amount=isClosed ? "79.75" : "79.25";
				yield return Make("a new check",x => { },"createClaimPayment",(x,action) => {
					using FormClaimPayEdit formClaimPayEdit=new FormClaimPayEdit(new ClaimPayment { CheckDate=DateTime.Today,IsPartial=true,ClinicNum=Rows.CLINIC }) { IsNew=true };
					Show(x,formClaimPayEdit,form => {
						TypeCheck(form,amount);
						action(form);
					},"");
				},x => DataCore.GetScalar("SELECT COUNT(*) FROM claimpayment WHERE CheckAmt="+amount));
				yield return Make("a patient's payment",LedgerWindows.ArrangeFamily,"savePayment",(x,action) => LedgerWindows.AddPayment(x,x.Keys["patient"],0,form => {
					Type(form,"textAmount","76");
					Type(form,"textCheckNum","1001");
					action(form);
				},""),x => DataCore.GetScalar("SELECT COUNT(*) FROM payment WHERE PatNum="+POut.Long(x.Keys["patient"])));
			}
		}

		///<summary>What a key that was kept, or a window that compares, could get wrong: a later payment of the same content, a changed one, one that somebody else entered, a deleted one, and Save right after typing.</summary>
		private static IEnumerable<TrialAction> GetUnderKeys() {
			//As at another computer: past this program's session, so that nothing it keeps knows of it
			void AddElsewhere(TrialContext x,ClaimProcStatus claimProcStatus,double paid,string procedure="crown") => RoutedConnection.Arrange(() => {
				ClaimProc claimProc=GetRows(x.Keys["claim"]).First(y => y.ProcNum==x.Keys[procedure]);
				if(claimProcStatus==ClaimProcStatus.Received) {
					DataCore.NonQ("UPDATE claimproc SET Status=1,DateCP=CURDATE(),InsPayAmt="+POut.Double(paid)+",SecDateTEdit=NOW()+INTERVAL 1 SECOND WHERE ClaimProcNum="+POut.Long(claimProc.ClaimProcNum));
					return;
				}
				claimProc.ClaimProcNum=0;
				claimProc.Status=claimProcStatus;
				claimProc.InsPayAmt=paid;
				claimProc.FeeBilled=0;
				claimProc.WriteOff=0;
				ClaimProcs.Insert(claimProc);
			});
			yield return new TrialAction("Keys: somebody else enters a supplemental payment, and this window, which doesn't show it, the same one",ArrangePaid,x => {
				Edit(x,form => {
					AddElsewhere(x,ClaimProcStatus.Supplemental,25);
					PaySupplementalOf25(x,form);
				});
				x.Say("Payments of 25.00",CountSupplemental(x));
			}) { Permission=EnumPermType.InsPayCreate };
			yield return new TrialAction("Keys: a check gets 100.00 without an answer, then 200.00, then 100.00 again",x => x.Keys["check"]=NewCheck(80,true),x => {
				void Change(string amount,bool isLost) {
					using FormClaimPayEdit formClaimPayEdit=new FormClaimPayEdit(ClaimPayments.GetOne(x.Keys["check"]));
					Show(x,formClaimPayEdit,form => {
						Type(form,"textAmount",amount);
						if(isLost) {
							SaveCut(x,"updateClaimPayment",SaveBreaker.AFTER_THE_ANSWER,2,() => Press(form,"butSave_Click"),() => false);
						}
						else {
							Press(form,"butSave_Click");
						}
					},"");
				}
				Change("100",true);
				Change("200",false);
				x.Say("The check after 200.00",ClaimPayments.GetOne(x.Keys["check"]).CheckAmt);
				Change("100",false);
				x.Say("The check after 100.00",ClaimPayments.GetOne(x.Keys["check"]).CheckAmt);
			}) { Permission=EnumPermType.InsPayEdit };
			yield return new TrialAction("Keys: a payment as a total without an answer is deleted, and entered again",x => {
				ArrangeSent(x);
				SetPrefs((PrefName.ClaimPayByTotalSplitsAuto,"0"));
			},x => {
				x.Answers[TRY_AGAIN]=DialogResult.No;
				void OnTotal(string close) => On(x,nameof(FormClaimProc),formClaimProc => {
					if(close=="butSave_Click") {
						Type(formClaimProc,"textInsPayAmt","100");
						Press(formClaimProc,"textInsPayAmt_Leave");
					}
				},close);
				Edit(x,form => {
					OnTotal("butSave_Click");
					SaveCut(x,RECEIVE,SaveBreaker.AFTER_THE_ANSWER,2,() => Press(form,"butPayTotal_Click"),() => false);
				});
				x.Say("Totals of 100.00 after the first",GetRows(x.Keys["claim"]).Count(y => y.ProcNum==0 && y.InsPayAmt==100));
				Edit(x,form => {
					OnTotal("butDelete_Click");
					DoubleClick(form,"gridProc",Get<GridOD>(form,"gridProc").ListGridRows.FindIndex(y => y.Tag is ClaimProc claimProc && claimProc.ProcNum==0));
					ClaimsActions.PickStatus(form,ClaimStatus.Sent);
				});
				x.Say("Totals of 100.00 after Delete",GetRows(x.Keys["claim"]).Count(y => y.ProcNum==0 && y.InsPayAmt==100));
				Edit(x,form => {
					OnTotal("butSave_Click");
					Press(form,"butPayTotal_Click");
					if(!GetRows(x.Keys["claim"]).Exists(y => y.ProcNum==0 && y.InsPayAmt==100)) {//Said to be saved before and deleted since: once more
						Press(form,"butPayTotal_Click");
					}
				});
				x.Say("Totals of 100.00 at the end",GetRows(x.Keys["claim"]).Count(y => y.ProcNum==0 && y.InsPayAmt==100));
			}) { Permission=EnumPermType.InsPayCreate,User=TrialUser.Administrator };
			yield return new TrialAction("Keys: a new check without an answer is deleted, and entered again",x => { },x => {
				long Add(bool isLost) {
					ClaimPayment claimPayment=new ClaimPayment { CheckDate=DateTime.Today,IsPartial=true,ClinicNum=Rows.CLINIC };
					using FormClaimPayEdit formClaimPayEdit=new FormClaimPayEdit(claimPayment) { IsNew=true };
					Show(x,formClaimPayEdit,form => {
						TypeCheck(form,"77");
						if(isLost) {
							SaveCut(x,"createClaimPayment",SaveBreaker.AFTER_THE_ANSWER,2,() => Press(form,"butSave_Click"),() => false);
						}
						else {
							Press(form,"butSave_Click");
							if(form.DialogResult!=DialogResult.OK) {//Said to be saved before and deleted since: once more
								Press(form,"butSave_Click");
							}
						}
					},"");
					return claimPayment.ClaimPaymentNum;
				}
				string Count() => DataCore.GetScalar("SELECT COUNT(*) FROM claimpayment WHERE CheckAmt=77");
				Add(true);
				x.Say("Checks of 77.00 after the first",Count());
				x.Keys["check"]=PIn.Long(DataCore.GetScalar("SELECT MAX(ClaimPaymentNum) FROM claimpayment WHERE CheckAmt=77"));
				using(FormClaimPayBatch formClaimPayBatch=new FormClaimPayBatch(ClaimPayments.GetOne(x.Keys["check"]),isRefreshNeeded:true)) {
					Show(x,formClaimPayBatch,form => Press(form,"butDelete_Click"),"");
				}
				x.Say("Checks of 77.00 after Delete",Count());
				long claimPaymentNum=Add(false);
				x.Say("Checks of 77.00 at the end",Count()+", the window's is there: "+(ClaimPayments.GetOne(claimPaymentNum)!=null));
			}) { Permission=EnumPermType.InsPayCreate,User=TrialUser.Administrator };
			yield return new TrialAction("Keys: one of two payments is typed, and Save marks the other received",ArrangeSent,x => Edit(x,form => TypeInRow(x,form,"filling",("Ins Pay","100")))) { Permission=EnumPermType.InsPayCreate };
			yield return new TrialAction("Keys: both payments are typed, and Save is pressed at once",ArrangeSent,x => Edit(x,form => {
				TypeInRow(x,form,"filling",("Ins Pay","100"));
				TypeInRow(x,form,"crown",("Ins Pay","500"));
			})) { Permission=EnumPermType.InsPayCreate };
			yield return new TrialAction("Keys: a new check without an answer is changed in the same window, and saved",x => { },x => {
				ClaimPayment claimPayment=new ClaimPayment { CheckDate=DateTime.Today,IsPartial=true,ClinicNum=Rows.CLINIC };
				using(FormClaimPayEdit formClaimPayEdit=new FormClaimPayEdit(claimPayment) { IsNew=true }) {
					Show(x,formClaimPayEdit,form => {
						TypeCheck(form,"78");
						SaveCut(x,"createClaimPayment",SaveBreaker.AFTER_THE_ANSWER,2,() => Press(form,"butSave_Click"),() => false);
						if(form.DialogResult!=DialogResult.OK) {
							Type(form,"textAmount","78.5");
							Press(form,"butSave_Click");
						}
					},"");
				}
				x.Say("Checks of 78.00 and 78.50",DataCore.GetScalar("SELECT COUNT(*) FROM claimpayment WHERE CheckAmt IN(78,78.5)"));
			}) { Permission=EnumPermType.InsPayCreate };
			yield return new TrialAction("Keys: the claim's check without an answer, and the same button once more",ArrangePaid,x => {
				On(x,nameof(FormClaimPayEdit),form => Type(form,"textCheckNum","1001"));
				On(x,nameof(FormClaimPayBatch),form => { });
				Edit(x,form => SaveCut(x,"createClaimPaymentBatch",SaveBreaker.AFTER_THE_ANSWER,2,() => Press(form,"butThisClaimOnly_Click"),() => true),"");
				x.Say("Checks",CountChecks());
			}) { Permission=EnumPermType.InsPayCreate };
			yield return new TrialAction("Keys: with consolidated ortho payments, the automatic procedure is paid by somebody else while the banding claim is open",ArrangeOrtho,x => {
				On(x,nameof(FormClaimPayTotal),form => TypePaid(form,0,"500"));
				Edit(x,form => {
					On(x,nameof(FormClaimEdit),formBanding => AddElsewhere(x,ClaimProcStatus.Received,60,"filling"),"");
					SelectRows(form);
					Press(form,"butPayProc_Click");
				});
				x.Say("Rows",string.Join("; ",GetRows(x.Keys["claim"]).Select(y => y.CodeSent+" "+y.Status+" "+Text(y.InsPayAmt))));
				SetPrefs((PrefName.OrthoInsPayConsolidated,"0"),(PrefName.OrthoBandingCodes,""));
			}) { Permission=EnumPermType.InsPayCreate,User=TrialUser.Administrator };
			yield return new TrialAction("Keys: a waiting row is deleted that somebody else has paid meanwhile",ArrangeSent,x => {
				On(x,nameof(FormClaimProc),form => AddElsewhere(x,ClaimProcStatus.Received,60),"butDelete_Click");
				Edit(x,form => DoubleClick(form,"gridProc",FindRow(x,form,"crown")),"");
				x.Say("Rows",string.Join("; ",GetRows(x.Keys["claim"]).Select(y => y.CodeSent+" "+y.Status+" "+Text(y.InsPayAmt))));
			}) { Permission=EnumPermType.InsPayCreate,User=TrialUser.Administrator };
		}

		///<summary>Save, and once more when the window says that the claim was changed: it shows the claim as it is then, keeps what was typed, and takes it the second time. The program on the database asks nothing and has closed.</summary>
		public static void PressSave(TrialContext trialContext,Form formClaimEdit) {
			Press(formClaimEdit,"butSave_Click");
			if(formClaimEdit.DialogResult==DialogResult.OK) {
				return;
			}
			trialContext.Say("Not saved, the note is still","\""+Get<Control>(formClaimEdit,"textNote").Text+"\"");
			Press(formClaimEdit,"butSave_Click");
			trialContext.Say("Pressed again","saved: "+(formClaimEdit.DialogResult==DialogResult.OK));
		}

		///<summary>The opposite: what the window did itself, and got an answer for, is nobody else's change. All of it goes through, and Save too.</summary>
		private static IEnumerable<TrialAction> GetOwnSteps() {
			TrialAction Make(string name,Action<TrialContext> arrange,params Action<TrialContext,Form>[] arraySteps) {
				return new TrialAction("Own steps: "+name+", then Save",arrange,x => {
					Edit(x,form => {
						foreach(Action<TrialContext,Form> step in arraySteps) {
							step(x,form);
						}
						Type(form,"textNote","Example note");
					});
					foreach(ClaimProc claimProc in GetRows(x.Keys["claim"])) {
						x.Say("Row",claimProc.CodeSent+" "+claimProc.Status+" "+Text(claimProc.InsPayAmt));
					}
				}) { Permission=EnumPermType.InsPayCreate,User=TrialUser.Administrator };
			}
			void PayBoth(TrialContext x,Form form) {
				On(x,nameof(FormClaimPayTotal),formClaimPayTotal => {
					TypePaid(formClaimPayTotal,0,"100");
					TypePaid(formClaimPayTotal,1,"500");
				});
				SelectRows(form);
				Press(form,"butPayProc_Click");
			}
			void PayFilling(TrialContext x,Form form) {
				x.Answers["Would you like to mark them all as received?"]=DialogResult.No;
				On(x,nameof(FormClaimPayTotal),formClaimPayTotal => TypePaid(formClaimPayTotal,0,"100"));
				SelectRow(x,form,"filling");
				Press(form,"butPayProc_Click");
			}
			void PayRows(TrialContext x,Form form) {
				TypeInRow(x,form,"crown",("Ins Pay","500"));
				Press(form,"butSavePayment_Click");
			}
			void AddHistory(TrialContext x,Form form) {
				On(x,nameof(FormClaimCustomTrackingUpdate),formTracking => ClaimsOtherActions.ChooseTracking(formTracking,"Asked the payer"));
				Press(form,"butAdd_Click");
			}
			void Recalculate(TrialContext x,Form form) => Press(form,"butRecalc_Click");
			//As the window keeps a picture that was chosen in Attach Images: it goes with Save
			void AttachPicture(TrialContext x,Form form) {
				Claim claim=Get<Claim>(form,"_claim");
				claim.Attachments.Add(new ClaimAttach { ClaimNum=claim.ClaimNum,DisplayedFileName="Example.jpg",ActualFileName="Example.jpg",ImageReferenceId=0 });
				Press(form,"FillAttachments");
			}
			void Split(TrialContext x,Form form) {
				SelectRows(form,x.Keys["crown"]);
				Press(form,"butSplit_Click");
			}
			void ChangeRow(TrialContext x,Form form) {
				On(x,nameof(FormClaimProc),formClaimProc => {
					Type(formClaimProc,"textInsPayAmt","350");
					Press(formClaimProc,"textInsPayAmt_Leave");
				});
				DoubleClick(form,"gridProc",FindRow(x,form,"crown"));
			}
			void Correct(TrialContext x,Form form) {
				TypeInRow(x,form,"crown",("Ins Pay","450"));
				Press(form,"butSavePayment_Click");
			}
			void PayAsTotal(TrialContext x,Form form) {
				On(x,nameof(FormClaimProc),formClaimProc => {
					Type(formClaimProc,"textInsPayAmt","600");
					Press(formClaimProc,"textInsPayAmt_Leave");
				});
				Press(form,"butPayTotal_Click");
			}
			yield return Make("By Procedure",ArrangeSent,PayBoth);
			yield return Make("payments in the rows",ArrangeSent,PayRows);
			yield return Make("a payment as a total",x => {
				ArrangeSent(x);
				SetPrefs((PrefName.ClaimPayByTotalSplitsAuto,"0"));
			},PayAsTotal);
			yield return Make("By Procedure for one row and then for the other",ArrangeSent,PayFilling,(x,form) => PayCrown(x,form));
			yield return Make("By Procedure for one row, and all are marked received by Save",ArrangeSent,PayFilling);
			yield return Make("By Procedure and a new entry of the status history",ClaimsOtherActions.ArrangeUntracked,PayBoth,AddHistory);
			yield return Make("a new entry of the status history and By Procedure",ClaimsOtherActions.ArrangeUntracked,AddHistory,PayBoth);
			yield return Make("By Procedure and a picture attached",ArrangeSent,PayBoth,AttachPicture);
			yield return Make("a picture attached and By Procedure",ArrangeSent,AttachPicture,PayBoth);
			yield return Make("By Procedure and Recalculate Estimates",ArrangeSent,PayBoth,Recalculate);
			yield return Make("Recalculate Estimates and By Procedure",ArrangeSent,Recalculate,PayBoth);
			yield return Make("a split and By Procedure for what stays",ArrangeSent,Split,PayFilling);
			yield return Make("By Procedure for one row and a split of the other",ArrangeSent,PayFilling,Split);
			yield return Make("payments in the rows, and one changed in Edit Claim Procedure",ArrangeSent,PayRows,ChangeRow);
			yield return Make("payments in the rows, one corrected there, and one changed in Edit Claim Procedure",ArrangeSent,PayRows,Correct,ChangeRow);
			yield return Make("By Procedure and two supplemental payments",ArrangeSent,PayBoth,PaySupplementalOf25,PaySupplementalOf25);
			yield return Make("By Procedure, a picture, status history, Recalculate Estimates and a supplemental payment",ClaimsOtherActions.ArrangeUntracked,PayBoth,AttachPicture,AddHistory,Recalculate,PaySupplementalOf25);
			yield return new TrialAction("Own steps: By Procedure, Save, and the claim is opened and saved twice more",ArrangeSent,x => {
				Edit(x,form => PayBoth(x,form));
				Edit(x,form => Type(form,"textNote","Example note"));
				Edit(x,form => Type(form,"textNote","Another note"));
			}) { Permission=EnumPermType.InsPayCreate,User=TrialUser.Administrator };
			yield return new TrialAction("Own steps: a payment without an answer is sent once more by the window, then Save",ArrangeSent,x => {
				x.Answers[TRY_AGAIN]=DialogResult.Yes;
				Edit(x,form => {
					SaveCut(x,RECEIVE,SaveBreaker.AFTER_THE_ANSWER,2,() => PayBoth(x,form),() => false);
					Type(form,"textNote","Example note");
				});
			}) { Permission=EnumPermType.InsPayCreate,User=TrialUser.Administrator };
		}

		private static void PayCrown(TrialContext trialContext,Form formClaimEdit) {
			On(trialContext,nameof(FormClaimPayTotal),form => TypePaid(form,0,"500"));
			SelectRow(trialContext,formClaimEdit,"crown");
			Press(formClaimEdit,"butPayProc_Click");
		}
		#endregion Edit Claim is saved, and it shows the claim as it was before a payment

		///<summary>Two paid claims of the patient without a check, and nobody else's: Batch takes all that is paid.</summary>
		private static void ArrangeTwoPaid(TrialContext trialContext) {
			ArrangePaid(trialContext);
			trialContext.Keys["first_claim"]=trialContext.Keys["claim"];
			Patient patient=Patients.GetPat(trialContext.Keys["patient"]);
			NewWork(patient,FILLING,"5",220);
			Estimate(patient.PatNum);
			trialContext.Keys["claim"]=0;
			List<long> listClaimNums=Claims.Refresh(patient.PatNum).Select(x => x.ClaimNum).ToList();
			NewClaims(trialContext);
			trialContext.Keys["claim"]=Claims.Refresh(patient.PatNum).Select(x => x.ClaimNum).Single(x => !listClaimNums.Contains(x));
			SetPaid(trialContext.Keys["claim"],110);
			DataCore.NonQ("UPDATE claimproc SET ClaimPaymentNum="+POut.Long(NewCheck(1000,true))+" WHERE ClaimPaymentNum=0 AND InsPayAmt!=0 AND PatNum!="+POut.Long(patient.PatNum));
		}

		///<summary>The filling is the plan's automatic ortho procedure, and the patient has a received ortho claim with the banding (a cleaning stands for it), where its payments belong.</summary>
		private static void ArrangeOrtho(TrialContext trialContext) {
			const string BANDING="D1110";
			ArrangeSent(trialContext);
			long claimNum=trialContext.Keys["claim"];
			Patient patient=Patients.GetPat(trialContext.Keys["patient"]);
			NewWork(patient,BANDING,"",220);
			Estimate(patient.PatNum);
			trialContext.Keys["claim"]=0;
			NewClaims(trialContext);
			long claimNumBanding=Claims.Refresh(patient.PatNum).Select(x => x.ClaimNum).Single(x => x!=claimNum);
			SetPaid(claimNumBanding,110);
			DataCore.NonQ("UPDATE claim SET IsOrtho=1 WHERE ClaimNum="+POut.Long(claimNumBanding));
			trialContext.Keys["claim"]=claimNum;
			DataCore.NonQ("UPDATE insplan INNER JOIN claim ON claim.PlanNum=insplan.PlanNum SET insplan.OrthoAutoProcCodeNumOverride="+POut.Long(ProcedureCodes.GetCodeNum(FILLING))+" WHERE claim.ClaimNum="+POut.Long(claimNum));
			SetPrefs((PrefName.OrthoInsPayConsolidated,"1"),(PrefName.OrthoBandingCodes,BANDING));
		}

		///<summary>All of them: nobody else enters any meanwhile.</summary>
		private static string CountChecks() {
			return DataCore.GetScalar("SELECT CONCAT_WS(' ',COUNT(*),ROUND(SUM(CheckAmt),2)) FROM claimpayment");
		}

		///<summary>The service is killed in the middle and started again, as by a power cut on the server. later: how many milliseconds after the command to kill it the save's own request goes out, for the command takes a
		///moment. What the program asks before it is answered.</summary>
		private static IEnumerable<TrialAction> GetKilled() {
			if(!ServiceSwitch.IsThere) {
				yield break;
			}
			foreach(int later in new[] { 0,40,80,120,160,200,240,280,320,360,400,450 }) {
				yield return new TrialAction("Killed, Edit Claim's rows: the save goes out "+later+" ms after the command",x => ArrangeSpread(x,60,null,240),x => {
					Edit(x,form => {
						TypeInRow(x,form,"filling",("Ins Pay","75"));
						TypeInRow(x,form,"crown",("Ins Pay","500"));
						SaveKilled(x,later,() => Press(form,"butSavePayment_Click"),() => Get<Control>(form,"butSavePayment").Enabled);
					});
					SayShares(x,"After it");
				}) { Permission=EnumPermType.InsPayCreate };
			}
		}

		public static void SaveKilled(TrialContext trialContext,int later,Action save,Func<bool> isToDo) {
			if(!ApiRouting.IsRouted(ApiArea.Claims)) {
				save();
				return;
			}
			string before=GetState(trialContext);
			SaveBreaker.Note("");
			SaveBreaker.Quiet();
			try {
				//It comes back by itself while the save may still be asking "once more?": answered Yes each time, the save would wait for it otherwise until the action's time is over
				string between="";
				Exception? exception=null;
				Thread thread=new Thread(() => {
					try {
						ServiceSwitch.Turn("stop");
						SaveBreaker.Note("the service is gone, and the command has come back");
						Thread.Sleep(1500);
						between=GetState(trialContext);
						ServiceSwitch.Turn("start");
					}
					catch(Exception ex) {
						exception=ex;
					}
				}) { IsBackground=true };
				bool isSent=false;
				SaveBreaker.AsItGoesOut(RECEIVE,() => {
					isSent=true;
					thread.Start();
					Thread.Sleep(later);
					SaveBreaker.Note("the save goes out");
				});
				save();
				if(!isSent) {
					throw new InvalidOperationException("The save's request did not go out: "+RECEIVE+".");
				}
				thread.Join();
				if(exception!=null) {
					throw new InvalidOperationException("The service was not stopped and started.",exception);
				}
				bool isAgain=isToDo();
				SaveBreaker.Note("killed, the save "+later+" ms later: "+(between==before ? "nothing is saved" : "something is saved")+(isAgain ? "; saved again" : ""));
				if(isAgain) {
					Thread.Sleep(3000);//the program asks nothing of a service that did not answer for a moment
					save();
					Thread.Sleep(300);
				}
				string after=GetState(trialContext);
				SaveBreaker.Note("before: "+before);
				SaveBreaker.Note("between: "+between);
				SaveBreaker.Note("after: "+after);
				if(between!=before && between!=after) {
					trialContext.Say("HALF SAVED",between+" | in the end "+after);
				}
			}
			finally {
				SaveBreaker.End();
			}
		}
		#endregion The connection is cut
	}
}
