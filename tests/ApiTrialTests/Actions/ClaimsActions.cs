// The claims area (docs/specs/claims-move-program.md): claims made in the account and Edit Claim. Payments, checks and ERAs are in ClaimsPaymentsActions, sends in ClaimsSendActions, the rest in
// ClaimsOtherActions. No clearinghouse or payer is ever called: the start has them all off, and the service has no network.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Data;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Windows.Forms;
using CodeBase;
using OpenPmsDental;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using UnitTestsCore;
using static ApiTrialTests.Actions.ClaimsWindows;
using static ApiTrialTests.WindowParts;
using ApiArea=OpenPmsDentalBusiness.Api.ApiArea;
using ApiRouting=OpenPmsDentalBusiness.Api.ApiRouting;

namespace ApiTrialTests.Actions {
	public static class ClaimsActions {
		public static readonly TrialAction[] Actions=new[] {
			#region New claims
			new TrialAction("New Claim for the work of the day",x => ArrangeWork(x),NewClaim) { Permission=EnumPermType.ClaimView },
			new TrialAction("New Claim for one procedure",x => ArrangeWork(x),x => {
				EditNew(x);
				InAccount(x,account => {
					SelectWork(account,x.Keys["filling"]);
					PressNewClaim(account);
				});
			}) { Permission=EnumPermType.ClaimView },
			new TrialAction("New Claim with two plans makes the second claim too",ArrangeWorkOfTwoPlans,NewClaim) { Permission=EnumPermType.ClaimView },
			new TrialAction("New Claim is given up in Edit Claim",x => ArrangeWork(x),x => InAccount(x,PressNewClaim)) { Permission=EnumPermType.ClaimView,ChangesNothing="the new claim is cancelled" },
			new TrialAction("New Claim when all is on a claim already",ArrangeClaim,NewClaim) { Permission=EnumPermType.ClaimView,ChangesNothing="the window says that nothing is left to bill" },
			new TrialAction("New Claim for a patient without insurance",x => {
				Patient patient=NewOpenedPatient();
				x.Keys["patient"]=patient.PatNum;
				x.Keys["filling"]=NewWork(patient,FILLING,"3",200);
			},NewClaim) { Permission=EnumPermType.ClaimView,ChangesNothing="the window says that there is no plan" },
			new TrialAction("New Claim is held for the first insurance",x => {
				ArrangeWorkOfTwoPlans(x);
				DataCore.NonQ("UPDATE insplan SET IsMedical=0 WHERE PlanNum="+POut.Long(x.Keys["second_plan"]));
			},x => {
				EditNew(x,form => Type(form,"textNote","Two plans"));
				InAccount(x,PressNewClaim);
			}) { Permission=EnumPermType.ClaimView },
			new TrialAction("Primary makes a claim",x => ArrangeWork(x),x => ByMenu(x,"menuInsPri_Click",x.Keys["filling"],x.Keys["crown"])) { Permission=EnumPermType.ClaimView },
			new TrialAction("Secondary makes a claim",x => {
				ArrangeWorkOfTwoPlans(x);
				NewClaims(x);
				ClaimL.DeleteClaimHelper(Claims.GetClaim(x.Keys["second_claim"]));
			},x => ByMenu(x,"menuInsSec_Click",x.Keys["filling"],x.Keys["crown"])) { Permission=EnumPermType.ClaimView },
			new TrialAction("Secondary without a second plan",x => ArrangeWork(x),x => ByMenu(x,"menuInsSec_Click",x.Keys["filling"],x.Keys["crown"])) { Permission=EnumPermType.ClaimView,
				ChangesNothing="the account says that there is no second plan" },
			new TrialAction("Medical makes a claim",x => {
				ArrangeWork(x);
				Cover(x,CARRIER+" Medical","medical_",80,2,isMedical:true);
				DataCore.NonQ("UPDATE procedurelog SET MedicalCode='41899',DiagnosticCode='K02.9',IcdVersion=10 WHERE ProcNum="+POut.Long(x.Keys["crown"]));
			},x => ByMenu(x,"menuInsMedical_Click",x.Keys["crown"])) { Permission=EnumPermType.ClaimView },
			new TrialAction("Other makes a claim for a chosen plan",x => ArrangeWork(x),x => {
				x.Windows[nameof(FormClaimCreate)]=form => {
					GridOD gridOD=Get<GridOD>(form,"gridMain");
					gridOD.SetSelected(0,true);
					Press(form,"butOK_Click");
				};
				ByMenu(x,"menuInsOther_Click",x.Keys["filling"],x.Keys["crown"]);
			}) { Permission=EnumPermType.ClaimView },
			new TrialAction("A claim is made when a procedure is not to be billed",x => {
				ArrangeWork(x);
				DataCore.NonQ("UPDATE claimproc SET NoBillIns=1 WHERE ProcNum="+POut.Long(x.Keys["filling"]));
			},NewClaim) { Permission=EnumPermType.ClaimView },
			new TrialAction("Unearned money goes to the new claim's procedures",x => {
				ArrangeWork(x);
				PaymentT.MakePayment(x.Keys["patient"],150,DateTime.Today.AddDays(-3),unearnedType:Defs.GetDefsForCategory(DefCat.PaySplitUnearnedType,true)[0].DefNum,clinicNum:Rows.CLINIC);
			},NewClaim) { Permission=EnumPermType.ClaimView },
			new TrialAction("New Claims for what was not billed",x => ArrangeWork(x),x => {
				long patNum=x.Keys["patient"];
				List<CreateClaimItem> listCreateClaimItems=OpenPmsDentalBusiness.Procedures.Refresh(patNum).Select(y => new CreateClaimItem { ProcNum=y.ProcNum,ChargesDouble=y.ProcFee,IsSelected=true }).ToList();
				CreateClaimDataWrapper wrapper=ClaimL.GetCreateClaimDataWrapper(Patients.GetPat(patNum),Patients.GetFamily(patNum),listCreateClaimItems,false);
				wrapper=ClaimL.CreateClaimFromWrapper(false,wrapper);
				x.Say("Claims made",wrapper.CountClaimsCreated+" "+wrapper.ErrorMessage);
				SayClaims(x);
				CheckSums(x);
			}) { Permission=EnumPermType.ClaimView },
			#endregion New claims

			#region Edit Claim
			new TrialAction("A claim's note and numbers are changed",ArrangeClaim,x => Edit(x,form => {
				Type(form,"textNote","Example note\r\non two lines");
				Type(form,"textRefNum","REF-1");
				Type(form,"textPriorAuth","PA-22");
				Type(form,"textRadiographs","2");
				Type(form,"textReasonUnder","Waits for the plan");
			})) { Permission=EnumPermType.ClaimView },
			new TrialAction("A claim is saved as it is",ArrangeClaim,x => Edit(x,form => { })) { Permission=EnumPermType.ClaimView,ChangesNothing="nothing was typed" },
			new TrialAction("A claim is closed after typing",ArrangeClaim,x => Edit(x,form => Type(form,"textNote","Given up"),"")) { Permission=EnumPermType.ClaimView,
				ChangesNothing="the window is closed without Save" },
			new TrialAction("A claim gets an accident and orthodontics",ArrangeClaim,x => Edit(x,form => {
				Get<OpenPmsDental.UI.ComboBox>(form,"comboAccident").SelectedIndex=2;
				Type(form,"textAccidentDate",DateTime.Today.AddDays(-30).ToShortDateString());
				Type(form,"textAccidentST","OR");
				Get<OpenPmsDental.UI.CheckBox>(form,"checkIsOrtho").Checked=true;
				Type(form,"textOrthoTotalM","24");
				Type(form,"textOrthoRemainM","20");
				Type(form,"textOrthoDate",DateTime.Today.AddDays(-120).ToShortDateString());
			})) { Permission=EnumPermType.ClaimView },
			new TrialAction("A claim waits instead of being sent",ArrangeClaim,x => Edit(x,form => PickStatus(form,ClaimStatus.Unsent))) { Permission=EnumPermType.ClaimView },
			new TrialAction("A claim is marked as sent",ArrangeClaim,x => Edit(x,form => {
				PickStatus(form,ClaimStatus.Sent);
				Type(form,"textDateSent",DateTime.Today.ToShortDateString());
			})) { Permission=EnumPermType.ClaimView },
			new TrialAction("A sent claim gets a note",ArrangeSent,x => Edit(x,form => Type(form,"textNote","Asked for it by phone"))) { Permission=EnumPermType.ClaimSentEdit,DaysAgo=5 },
			new TrialAction("A sent claim waits again",ArrangeSent,x => Edit(x,form => PickStatus(form,ClaimStatus.WaitingToSend))) { Permission=EnumPermType.ClaimSentEdit,DaysAgo=5 },
			new TrialAction("A claim is received without a payment",ArrangeSent,x => Edit(x,form => PickStatus(form,ClaimStatus.Received))) { Permission=EnumPermType.ClaimSentEdit,DaysAgo=5 },
			//the same two with what follows from them: the second plan's claim, a lab's row, and who may correct a row only on the day it was received
			new TrialAction("The claim of the first of two plans is marked as sent, with a lab",x => {
				ArrangeClaimsOfTwoPlans(x);
				AddLab(x);
			},x => Edit(x,form => {
				PickStatus(form,ClaimStatus.Sent);
				Type(form,"textDateSent",DateTime.Today.ToShortDateString());
			})) { Permission=EnumPermType.ClaimView },
			new TrialAction("The claim of the first of two plans is received without a payment, with a lab, and corrected the same day",x => {
				ArrangeClaimsOfTwoPlans(x);
				SetSent(x.Keys["claim"],5);
				AddLab(x);
				LimitReceivedRows(isLimited:true);
			},x => {
				try {
					Edit(x,form => PickStatus(form,ClaimStatus.Received));
					On(x,nameof(FormClaimProc),form => {
						bool isEditable=Get<Control>(form,"butSave").Enabled;
						x.Say("The row can be corrected",isEditable);
						if(isEditable) {
							Type(form,"textRemarks","Corrected the same day");
							Press(form,"butSave_Click");
						}
					},"");
					Edit(x,form => DoubleClick(form,"gridProc"));
				}
				finally {
					ApiTrialTests.RoutedConnection.Arrange(() => LimitReceivedRows(isLimited:false));
				}
			}) { Permission=EnumPermType.ClaimSentEdit,DaysAgo=5 },
			new TrialAction("A received claim is sent again",ArrangePaid,x => Edit(x,form => PickStatus(form,ClaimStatus.Sent))) { Permission=EnumPermType.ClaimSentEdit,DaysAgo=5 },
			new TrialAction("Recalculate Estimates after a change of the plan",x => {
				ArrangeClaim(x);
				DataCore.NonQ("UPDATE benefit SET Percent=80 WHERE BenefitType="+POut.Int((int)InsBenefitType.CoInsurance)+" AND Percent=50 AND PlanNum="+POut.Long(x.Keys["plan"]));
			},x => Edit(x,form => Press(form,"butRecalc_Click"))) { Permission=EnumPermType.ClaimView },
			//what repairs a second claim whose estimates stayed as they were before the first plan's payment
			new TrialAction("Recalculate Estimates in the second claim after the first plan paid",x => {
				ArrangeClaimsOfTwoPlans(x);
				SetSent(x.Keys["claim"],5);
				SetPaid(x.Keys["claim"],100,500);
			},x => Edit(x,form => Press(form,"butRecalc_Click"),claim:"second_claim")) { Permission=EnumPermType.ClaimView },
			new TrialAction("A claim is saved that somebody else changed meanwhile",ArrangeClaim,x => Edit(x,form => {
				DataCore.NonQ("UPDATE claim SET ClaimNote='From the other desk',SecDateTEdit=NOW()+INTERVAL 1 SECOND WHERE ClaimNum="+POut.Long(x.Keys["claim"]));
				Type(form,"textRefNum","REF-2");
			})) { Permission=EnumPermType.ClaimView },
			new TrialAction("A claim is saved that somebody else deleted meanwhile",ArrangeClaim,x => Edit(x,form => {
				ApiTrialTests.RoutedConnection.Arrange(() => ClaimL.DeleteClaimHelper(Claims.GetClaim(x.Keys["claim"])));
				Type(form,"textRefNum","REF-3");
			})) { Permission=EnumPermType.ClaimView },
			new TrialAction("A claim is deleted",ArrangeClaim,x => Edit(x,form => { },"butDelete_Click")) { Permission=EnumPermType.ClaimDelete },
			new TrialAction("The claim of the first of two plans is deleted",ArrangeClaimsOfTwoPlans,x => Edit(x,form => { },"butDelete_Click")) { Permission=EnumPermType.ClaimDelete },
			new TrialAction("A received claim is not deleted",ArrangePaid,x => Edit(x,form => { },"butDelete_Click")) { Permission=EnumPermType.ClaimDelete,ChangesNothing="the claim has a payment" },
			new TrialAction("A claim is split",ArrangeClaim,x => Edit(x,form => {
				SelectRows(form,x.Keys["crown"]);
				Press(form,"butSplit_Click");
			})) { Permission=EnumPermType.ClaimView },
			new TrialAction("A claim is not split when all is marked",ArrangeClaim,x => Edit(x,form => {
				SelectRows(form);
				Press(form,"butSplit_Click");
			},"")) { Permission=EnumPermType.ClaimView,ChangesNothing="one procedure has to stay" },
			//Two crowns that a payer pays on the day they are seated. The API keeps such a claim until then; the program knows no waiting, so its way does by hand what the release does.
			new TrialAction("A claim that waited for its seat is sent on the day of the preparation and split",ArrangeCrowns,x => {
				NewClaims(x);
				if(ApiRouting.IsRouted(ApiArea.Claims)) {
					Unsaid(x,() => Release(x,"claim","butSeatPrepDate_Click"));
				}
				Edit(x,form => {
					SelectRows(form,x.Keys["second_crown"]);
					Press(form,"butSplit_Click");
				});
			}) { Permission=EnumPermType.ClaimSend },
			new TrialAction("Two crowns of one claim are seated on different days",ArrangeCrowns,x => {
				NewClaims(x);
				Seat(x,"crown",4);
				if(ApiRouting.IsRouted(ApiArea.Claims)) {
					Unsaid(x,() => Release(x,"claim","butSeatDateOnSeat_Click"));
				}
				else {
					Unsaid(x,() => SplitSeated(x,"crown",4));
				}
				Seat(x,"second_crown",2);
				if(ApiRouting.IsRouted(ApiArea.Claims)) {
					Unsaid(x,() => Release(x,"claim","butSeatDateOnSeat_Click"));
				}
				else {
					SetSeated(x.Keys["claim"],2);
				}
				SayClaims(x);
				CheckSums(x);
			}) { Permission=EnumPermType.ClaimSend },
			new TrialAction("The note of an old claim is changed",x => { },x => {
				x.Keys["claim"]=x.Keys["claim"];
				Edit(x,form => Type(form,"textNote","Note of the trial"));
			}) { Permission=EnumPermType.ClaimView,KindsOf="claim",User=TrialUser.Administrator },
			#endregion Edit Claim

			#region A procedure of a claim
			new TrialAction("The fee billed and the code of a claim's procedure are changed",ArrangeClaim,x => EditRow(x,form => {
				Type(form,"textFeeBilled","180");
				Type(form,"textCodeSent","D2391");
			})) { User=TrialUser.Administrator,Permission=EnumPermType.ClaimProcFieldsBilledToInsEdit },
			new TrialAction("The estimate of a claim's procedure is overridden",ArrangeClaim,x => EditRow(x,form => {
				Type(form,"textInsEstTotalOverride","77.5");
				Press(form,"textInsEstTotalOverride_Leave");
				Type(form,"textRemarks","By phone");
			})) { Permission=EnumPermType.ClaimView },
			new TrialAction("A claim's procedure is received in its own window",ArrangeSent,x => EditRow(x,form => {
				OpenPmsDental.UI.ComboBox comboBox=Get<OpenPmsDental.UI.ComboBox>(form,"comboStatus");
				comboBox.SelectedIndex=Enumerable.Range(0,comboBox.Items.Count).First(i => comboBox.Items.GetTextShowingAt(i)=="Received");
				Press(form,"comboStatus_SelectionChangeCommitted");
				Type(form,"textInsPayAmt","95");
				Press(form,"textInsPayAmt_Leave");
			})) { Permission=EnumPermType.InsPayCreate },
			new TrialAction("What insurance paid for one procedure is changed",ArrangePaid,x => EditRow(x,form => {
				Type(form,"textInsPayAmt","90");
				Press(form,"textInsPayAmt_Leave");
			})) { Permission=EnumPermType.InsPayEdit },
			new TrialAction("A supplemental payment's row is deleted",x => {
				ArrangePaid(x);
				ClaimProc claimProc=GetRows(x.Keys["claim"])[0];
				claimProc.Status=ClaimProcStatus.Supplemental;
				claimProc.InsPayAmt=20;
				claimProc.InsPayEst=0;
				claimProc.FeeBilled=0;
				ClaimProcs.Insert(claimProc);
				DataCore.NonQ("UPDATE claim SET InsPayAmt=620 WHERE ClaimNum="+POut.Long(x.Keys["claim"]));
			},x => EditRow(x,form => { },"butDelete_Click",1)) { Permission=EnumPermType.InsPayEdit },
			#endregion A procedure of a claim
		}.Select(WithChangeBack).ToArray();

		public static readonly TrialRace[] Races=new[] {
			new TrialRace("Two people make a claim for the same work",x => ArrangeWork(x),NewClaim,NewClaim,SayAfter) { Permission=EnumPermType.ClaimView },
			new TrialRace("One receives a claim, the other deletes it",ArrangeSent,x => ClaimsPaymentsActions.PayByProcedure(x),x => Edit(x,form => { },"butDelete_Click"),SayAfter) { Permission=EnumPermType.ClaimView },
			new TrialRace("Two people save the same claim",ArrangeClaim,x => Edit(x,form => Type(form,"textNote","First")),x => Edit(x,form => Type(form,"textRefNum","Second")),x => {
				Claim claim=Claims.GetClaim(x.Keys["claim"]);//whoever is refused is told so, and nobody's change is lost without a word
				x.Say("Kept",(claim.ClaimNote=="First" ? 1 : 0)+(claim.RefNumString=="Second" ? 1 : 0)+" of the two changes");
				SayAfter(x);
			}) { Permission=EnumPermType.ClaimView },
			new TrialRace("Two people split the same claim",ArrangeClaim,Split,Split,SayAfter) { Permission=EnumPermType.ClaimView },
			new TrialRace("An estimate is overridden while a change of the plan makes the estimates again",ArrangeClaim,x => EditRow(x,form => {
				Type(form,"textInsEstTotalOverride","77.5");
				Press(form,"textInsEstTotalOverride_Leave");
				Type(form,"textRemarks","By phone");
			}),x => InsuranceSetupRows.EditCoverage(x,form => InsuranceSetupRows.EditBenefits(x,form,y => Type(y,"textAnnualMax","200"))),x => {
				foreach(ClaimProc claimProc in GetRows(x.Keys["claim"])) {
					x.Say("Estimate",claimProc.CodeSent+" "+Text(claimProc.InsEstTotal)+", overridden "+Text(claimProc.InsEstTotalOverride)+", on the claim "+Text(claimProc.InsPayEst)+", "+claimProc.Remarks);
				}
				SayAfter(x);
			}) { Permission=EnumPermType.InsPlanEdit },
		};

		#region What a click does
		private static void Split(TrialContext trialContext) {
			Edit(trialContext,form => {
				SelectRows(form,trialContext.Keys["crown"]);
				Press(form,"butSplit_Click");
			});
		}

		public static void SayAfter(TrialContext trialContext) {
			SayClaims(trialContext);
			SayWritten(trialContext);
		}

		///<summary>New Claim in the account's toolbar with nothing marked, and Save in each Edit Claim that opens.</summary>
		private static void NewClaim(TrialContext trialContext) {
			EditNew(trialContext);
			InAccount(trialContext,PressNewClaim);
		}

		public static void EditNew(TrialContext trialContext,Action<Form>? action=null) {
			On(trialContext,nameof(FormClaimEdit),action??(x => { }));
		}

		public static void PressNewClaim(ControlAccount controlAccount) {
			ToolBarOD toolBarOD=Get<ToolBarOD>(controlAccount,"ToolBarMain");
			Press(controlAccount,"ToolBarMain_ButtonClick",controlAccount,new ODToolBarButtonClickEventArgs(toolBarOD.Buttons["Insurance"]));
		}

		private static void ByMenu(TrialContext trialContext,string handler,params long[] arrayProcNums) {
			EditNew(trialContext);
			InAccount(trialContext,account => {
				if(arrayProcNums.Length>0) {
					SelectWork(account,arrayProcNums);
				}
				Press(account,handler);
			});
		}

		///<summary>A lab's fee of the filling, on the first claim.</summary>
		private static void AddLab(TrialContext trialContext) {
			Procedure procedure=Procedures.GetOneProc(trialContext.Keys["filling"],false);
			long procNumLab=NewWork(Patients.GetPat(procedure.PatNum),FILLING,"3",60);
			DataCore.NonQ("UPDATE procedurelog SET ProcNumLab="+POut.Long(procedure.ProcNum)+" WHERE ProcNum="+POut.Long(procNumLab));
			ClaimProc claimProc=GetRows(trialContext.Keys["claim"]).First(x => x.ProcNum==procedure.ProcNum).Copy();
			claimProc.ProcNum=procNumLab;
			claimProc.FeeBilled=60;
			claimProc.InsPayEst=30;
			ClaimProcs.Insert(claimProc);
			trialContext.Keys["lab"]=procNumLab;
		}

		///<summary>The right to change a received row only on the day it was received, for whoever is signed in; or without a limit, as the start has it.</summary>
		private static void LimitReceivedRows(bool isLimited) {
			DataCore.NonQ("UPDATE grouppermission SET NewerDays="+(isLimited ? "1" : "0")+" WHERE NewerDays="+(isLimited ? "0" : "1")+" AND PermType="+POut.Int((int)EnumPermType.ClaimProcReceivedEdit)
				+" AND UserGroupNum IN (SELECT UserGroupNum FROM usergroupattach WHERE UserNum="+POut.Long(Security.CurUser.UserNum)+")");
			GroupPermissions.RefreshCache();
		}

		private const string SEAT="N4119";

		///<summary>Two crowns, done and not billed, of a plan whose payer pays crowns when they are seated: the API knows such a payer by its number.</summary>
		private static void ArrangeCrowns(TrialContext trialContext) {
			SetSender(isProgram:false);
			Patient patient=NewOpenedPatient();
			trialContext.Keys["patient"]=patient.PatNum;
			trialContext.Keys["crown"]=NewWork(patient,CROWN,"14",1200);
			trialContext.Keys["second_crown"]=NewWork(patient,CROWN,"19",1100);
			Cover(trialContext,CARRIER,"",50);
			DataCore.NonQ("UPDATE carrier SET ElectID='77777' WHERE CarrierNum="+POut.Long(trialContext.Keys["carrier"]));
			Carriers.RefreshCache();
			ProcedureCodeT.AddIfNotPresent(SEAT);
		}

		///<summary>The crown was seated: its code is completed in the chart, on both sides by the program.</summary>
		private static void Seat(TrialContext trialContext,string crown,int daysAgo) {
			RoutedConnection.Arrange(() => NewWork(Patients.GetPat(trialContext.Keys["patient"]),SEAT,Procedures.GetOneProc(trialContext.Keys[crown],false).ToothNum,0,daysAgo:daysAgo));
		}

		///<summary>For a step that the two sides take by other windows: only the rows after it are compared. A failure is said.</summary>
		private static void Unsaid(TrialContext trialContext,Action action) {
			int count=trialContext.Said.Count;
			action();
			List<string> listFailures=trialContext.Said.Skip(count).Where(x => x.StartsWith(SideHost.FAILED,StringComparison.Ordinal)).ToList();
			trialContext.Said.RemoveRange(count,trialContext.Said.Count-count);
			trialContext.Said.AddRange(listFailures);
		}

		///<summary>The button over the procedures of a claim that waits.</summary>
		private static void Release(TrialContext trialContext,string claim,string button) {
			Claim claimWaiting=Claims.GetClaim(trialContext.Keys[claim]);
			trialContext.Windows[nameof(FormGridSelection)]=form => {
				Get<GridOD>(form,"gridMain").SetSelected(0,true);//the newest seat first
				Press(form,"butOK_Click");
			};
			trialContext.Windows[nameof(FormClaimEdit)]=form => {
				Stopwatch stopwatch=Stopwatch.StartNew();
				while(Get<Panel?>(form,"_panelSeat")?.Visible!=true) {//read in the background
					if(stopwatch.Elapsed>TimeSpan.FromSeconds(30)) {
						throw new TimeoutException("Edit Claim does not say that the claim waits for its seat.");
					}
					Application.DoEvents();
					Thread.Sleep(10);
				}
				Press(form,button);
			};
			using FormClaimEdit formClaimEdit=new FormClaimEdit(claimWaiting,Patients.GetPat(claimWaiting.PatNum),Patients.GetFamily(claimWaiting.PatNum));
			formClaimEdit.ShowDialog();
		}

		///<summary>What the release does, by hand: the seated crown on a claim of its own, and that claim and its rows on the day of the seat (docs/specs/seat-date-claims.md).</summary>
		private static void SplitSeated(TrialContext trialContext,string crown,int daysAgo) {
			Edit(trialContext,form => {
				SelectRows(form,trialContext.Keys[crown]);
				Press(form,"butSplit_Click");
			});
			SetSeated(Claims.Refresh(trialContext.Keys["patient"]).Max(x => x.ClaimNum),daysAgo);
		}

		private static void SetSeated(long claimNum,int daysAgo) {
			string date=POut.Date(DateTime.Today.AddDays(-daysAgo));
			DataCore.NonQ("UPDATE claim SET DateService="+date+" WHERE ClaimNum="+POut.Long(claimNum));
			DataCore.NonQ("UPDATE claimproc SET ProcDate="+date+" WHERE ClaimNum="+POut.Long(claimNum));
		}

		public static void PickStatus(Form form,ClaimStatus claimStatus) {
			OpenPmsDental.UI.ComboBox comboBox=Get<OpenPmsDental.UI.ComboBox>(form,"comboClaimStatus");
			comboBox.SelectedIndex=Get<List<ClaimStatus>>(form,"_listClaimStatuses").IndexOf(claimStatus);
			Press(form,"comboClaimStatus_SelectionChangeCommitted");
		}

		///<summary>A double-click on a procedure of the claim, and that window's Save or Delete; then Edit Claim's Save.</summary>
		public static void EditRow(TrialContext trialContext,Action<Form> action,string close="butSave_Click",int row=0) {
			On(trialContext,nameof(FormClaimProc),action,close);
			Edit(trialContext,form => DoubleClick(form,"gridProc",row));
		}
		#endregion What a click does
	}
}
