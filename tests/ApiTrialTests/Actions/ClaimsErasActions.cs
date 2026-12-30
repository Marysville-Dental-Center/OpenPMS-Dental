// The claims area: electronic remittances (ERA, X12 835). The message is made up here: one claim of the trial's patient with its two procedures. It comes from no payer.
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
	public static class ClaimsErasActions {
		private const string IDENTIFIER="TRIAL1";
		private const string SECOND_ERA="second_era";
		public static readonly TrialAction[] Actions=new[] {
			new TrialAction("The payment of an ERA's claim is entered",ArrangeEra,x => {
				On(x,nameof(FormEtrans835ClaimPay),form => { });
				Open(x,form => DoubleClick(form,"gridClaimDetails"));
			}) { Permission=EnumPermType.InsPayCreate },
			new TrialAction("The payment of an ERA's claim is entered, with the write-off told as the payer's own reduction",ArrangeEraOfPayersReduction,x => {
				On(x,nameof(FormEtrans835ClaimPay),form => SayPayments(x,form,"Before it is entered"));
				Open(x,form => DoubleClick(form,"gridClaimDetails"));
			}) { Permission=EnumPermType.InsPayCreate },
			new TrialAction("An ERA is processed by one click, with the write-off told as the payer's own reduction",ArrangeEraOfPayersReduction,x => Open(x,form => Press(form,"butAutoProcess_Click"),"")) {
				Permission=EnumPermType.InsPayCreate },
			new TrialAction("The payment of an ERA's claim is entered with changed amounts",ArrangeEra,x => {
				On(x,nameof(FormEtrans835ClaimPay),form => {
					TypePayment(form,0,"_idxInsPayEst","90");
					TypePayment(form,0,"_idxRemarks","Less than the plan says");
				});
				Open(x,form => DoubleClick(form,"gridClaimDetails"));
			}) { Permission=EnumPermType.InsPayCreate },
			#region An ERA for a claim whose total payment was spread over its procedures, with a snapshot at the payment and a schedule of allowed fees
			new TrialAction("The payment of an ERA's claim is entered, for a claim that waits and has a total payment that was spread",x => ArrangeEraOfSpread(x,null,false),x => {
				On(x,nameof(FormEtrans835ClaimPay),form => SayPayments(x,form,"Before it is entered"));
				Open(x,form => DoubleClick(form,"gridClaimDetails"));
				ClaimsPaymentsActions.SayBesides(x);
				ClaimsPaymentsActions.SayShares(x,"After the ERA");
			}) { Permission=EnumPermType.InsPayCreate,User=TrialUser.Administrator },
			new TrialAction("An ERA is processed by one click, for a claim that waits and has a total payment that was spread",x => ArrangeEraOfSpread(x,null,false),x => {
				Open(x,form => Press(form,"butAutoProcess_Click"),"");
				ClaimsPaymentsActions.SayBesides(x);
				ClaimsPaymentsActions.SayShares(x,"After the ERA");
			}) { Permission=EnumPermType.InsPayCreate,User=TrialUser.Administrator },
			new TrialAction("The payment of an ERA's claim is entered, for a received claim with a total payment that was spread",x => ArrangeEraOfSpread(x,400,false),x => {
				On(x,nameof(FormEtrans835ClaimPay),form => SayPayments(x,form,"Before it is entered"));
				Open(x,form => DoubleClick(form,"gridClaimDetails"));
				ClaimsPaymentsActions.SayBesides(x);
				ClaimsPaymentsActions.SayShares(x,"After the ERA");
			}) { Permission=EnumPermType.InsPayCreate,User=TrialUser.Administrator },
			new TrialAction("An ERA is processed by one click, for a received claim with a total payment that was spread",x => ArrangeEraOfSpread(x,400,false),x => {
				Open(x,form => Press(form,"butAutoProcess_Click"),"");
				ClaimsPaymentsActions.SayBesides(x);
				ClaimsPaymentsActions.SayShares(x,"After the ERA");
			}) { Permission=EnumPermType.InsPayCreate,User=TrialUser.Administrator },
			new TrialAction("The payment of an ERA's claim is entered, which takes back and corrects what was paid for a claim with a total payment that was spread",x => ArrangeEraOfSpread(x,400,true),x => {
				On(x,nameof(FormEtrans835ClaimPay),form => SayPayments(x,form,"Before it is entered"));
				Open(x,form => DoubleClick(form,"gridClaimDetails"));
				ClaimsPaymentsActions.SayShares(x,"Taken back");
				Open(x,form => DoubleClick(form,"gridClaimDetails",1));
				ClaimsPaymentsActions.SayBesides(x);
				ClaimsPaymentsActions.SayShares(x,"After the ERA");
			}) { Permission=EnumPermType.InsPayCreate,User=TrialUser.Administrator },
			new TrialAction("An ERA is processed by one click, which takes back and corrects what was paid for a claim with a total payment that was spread",x => ArrangeEraOfSpread(x,400,true),x => {
				Open(x,form => Press(form,"butAutoProcess_Click"),"");
				ClaimsPaymentsActions.SayBesides(x);
				ClaimsPaymentsActions.SayShares(x,"After the ERA");
			}) { Permission=EnumPermType.InsPayCreate,User=TrialUser.Administrator },
			new TrialAction("An ERA is processed by one click for a claim that waits, with a snapshot at the payment and a schedule of allowed fees",x => ClaimsPaymentsActions.ArrangeBesides(x,ArrangeEra),x => {
				Open(x,form => Press(form,"butAutoProcess_Click"),"");
				ClaimsPaymentsActions.SayBesides(x);
				SayRows(x);
			}) { Permission=EnumPermType.InsPayCreate,User=TrialUser.Administrator },
			new TrialAction("An ERA with a further payment is processed by one click for a claim that an ERA paid, with a snapshot at the payment and a schedule of allowed fees",x => ArrangeLaterEra(x,false,false),x => {
				Open(x,form => Press(form,"butAutoProcess_Click"),"");
				ClaimsPaymentsActions.SayBesides(x);
				SayRows(x);
			}) { Permission=EnumPermType.InsPayCreate,User=TrialUser.Administrator },
			new TrialAction("An ERA that takes back and corrects what an ERA paid is processed by one click, with a snapshot at the payment and a schedule of allowed fees",x => ArrangeLaterEra(x,true,false),x => {
				Open(x,form => Press(form,"butAutoProcess_Click"),"");
				ClaimsPaymentsActions.SayBesides(x);
				SayRows(x);
			}) { Permission=EnumPermType.InsPayCreate,User=TrialUser.Administrator },
			new TrialAction("An ERA with a further payment is processed by one click for a claim that an ERA paid, a total payment of it too, which was spread",x => ArrangeLaterEra(x,false,true),x => {
				Open(x,form => Press(form,"butAutoProcess_Click"),"");
				ClaimsPaymentsActions.SayBesides(x);
				SayRows(x);
			}) { Permission=EnumPermType.InsPayCreate,User=TrialUser.Administrator },
			#endregion An ERA for a claim whose total payment was spread over its procedures
			#region A split, and the total payment that the ERA then has for the procedure that left
			new TrialAction("A procedure that an ERA denies is split off in Edit Claim, and then the payment is entered, as staff are told",x => ArrangeEra(x,100,0),x => {
				On(x,nameof(FormEtrans835ClaimPay),form => SayPayments(x,form,"First"),"");
				Open(x,form => DoubleClick(form,"gridClaimDetails"));
				Edit(x,form => {
					SelectRows(form,x.Keys["crown"]);
					Press(form,"butSplit_Click");
				});
				On(x,nameof(FormEtrans835ClaimPay),form => ClearTotal(x,form));
				Open(x,form => DoubleClick(form,"gridClaimDetails"));
			}) { Permission=EnumPermType.InsPayCreate },
			new TrialAction("A procedure is split off in the ERA's window, which is closed, and the ERA is opened again",ArrangeEra,x => {
				On(x,nameof(FormEtrans835ClaimPay),form => Split(form,1),"");
				Open(x,form => DoubleClick(form,"gridClaimDetails"));
				On(x,nameof(FormEtrans835ClaimPay),form => SayPayments(x,form,"Opened again"));//the split off procedure's line has no row, and no total payment stands for it
				Open(x,form => DoubleClick(form,"gridClaimDetails"));
			}) { Permission=EnumPermType.InsPayCreate },
			new TrialAction("A procedure of an ERA's claim is split off, with total payments not allowed",x => {
				ArrangeEra(x);
				SetPrefs((PrefName.EraAllowTotalPayments,"0"));
			},x => {
				On(x,nameof(FormEtrans835ClaimPay),form => Split(form,1));
				Open(x,form => DoubleClick(form,"gridClaimDetails"));
			}) { Permission=EnumPermType.InsPayCreate },
			new TrialAction("A procedure of an ERA's supplemental payment is split off",x => {
				ArrangeEra(x);
				SetPaid(x.Keys["claim"],50,0);
			},x => {
				On(x,nameof(FormEtrans835ClaimPay),form => {
					SayPayments(x,form,"Opened");
					Split(form,Get<GridOD>(form,"gridPayments").ListGridRows.FindIndex(y => ((ClaimProc)y.Tag).ProcNum==x.Keys["crown"] && ((ClaimProc)y.Tag).Status==ClaimProcStatus.Supplemental));
				});
				Open(x,form => DoubleClick(form,"gridClaimDetails"));
			}) { Permission=EnumPermType.InsPayCreate },
			new TrialAction("A total payment that nobody entered is deleted in Edit Claim",x => ArrangeUnseenTotal(x,500,700),x => EditTotal(x,form => Press(form,"butDelete_Click"),"")) { Permission=EnumPermType.InsPayEdit },
			new TrialAction("A total payment that nobody entered is set to 0 in Edit Claim",x => ArrangeUnseenTotal(x,500,700),x => EditTotal(x,form => {
				Type(form,"textInsPayAmt","0");
				Type(form,"textWriteOff","0");
				Press(form,"textWriteOff_Leave");//the window takes what is typed when the box is left
			})) { Permission=EnumPermType.InsPayEdit },
			new TrialAction("A write-off that nobody entered is set to 0 in Edit Claim, with the claim on a finished check",x => {
				ArrangeUnseenTotal(x,0,1200);
				x.Keys["check"]=NewCheck(100,x.Keys["claim"]);
			},x => EditTotal(x,form => {
				SayLocks(x,form);
				Type(form,"textWriteOff","0");
				Press(form,"textWriteOff_Leave");//the window takes what is typed when the box is left
			})) { Permission=EnumPermType.InsPayEdit },
			new TrialAction("A total payment that nobody entered is on a finished check: the check is deleted first and entered again after",x => {
				ArrangeUnseenTotal(x,500,700);
				x.Keys["check"]=NewCheck(600,x.Keys["claim"]);
			},x => {
				EditTotal(x,form => SayLocks(x,form),"");
				ClaimsPaymentsActions.Batch(x,form => {
					x.Say("Detach can be pressed",Get<Control>(form,"butDetach").Visible);//not on a finished check
					Press(form,"butDelete_Click");
				});
				MoveToSplitClaim(x);
				ClaimsPaymentsActions.EnterCheck(x,"600",x.Keys["claim"],x.Keys["split_claim"]);
			}) { Permission=EnumPermType.InsPayEdit },
			new TrialAction("A total payment that nobody entered is on a finished check: the check is opened again by another amount, and gets its own at the end",x => {
				ArrangeUnseenTotal(x,500,700);
				x.Keys["check"]=NewCheck(600,x.Keys["claim"]);
			},x => {
				ClaimsPaymentsActions.EditCheck(x,form => Type(form,"textAmount","601"));//"will be flagged as a partial payment": OK
				ClaimsPaymentsActions.Batch(x,form => {
					x.Say("Detach can be pressed",Get<Control>(form,"butDetach").Visible);
					Get<GridOD>(form,"gridAttached").SetSelected(0,true);
					Press(form,"butDetach_Click");
				});
				MoveToSplitClaim(x);
				On(x,nameof(FormClaimPayEdit),form => Type(form,"textAmount","600"));
				ClaimsPaymentsActions.Batch(x,form => {
					ClaimsPaymentsActions.AttachClaims(x,form,x.Keys["claim"],x.Keys["split_claim"]);
					Press(form,"butClaimPayEdit_Click");
				});
				x.Say("The check is unfinished",ClaimPayments.GetOne(x.Keys["check"]).IsPartial);
			}) { Permission=EnumPermType.InsPayEdit },
			#endregion A split, and the total payment that the ERA then has for the procedure that left
			new TrialAction("The payment of an ERA's claim is given up",ArrangeEra,x => {
				On(x,nameof(FormEtrans835ClaimPay),form => { },"");
				Open(x,form => DoubleClick(form,"gridClaimDetails"));
			}) { Permission=EnumPermType.InsPayCreate },
			new TrialAction("A procedure of an ERA's claim is split off",ArrangeEra,x => {
				On(x,nameof(FormEtrans835ClaimPay),form => {
					TypePayment(form,1,"_idxInsPayEst","0");//else the claim keeps the amount of a row that it no longer has
					TypePayment(form,1,"_idxWriteoff","0");
					TypePayment(form,1,"_idxSplit","X");
					Press(form,"butSplitProcs_Click");
				});
				Open(x,form => DoubleClick(form,"gridClaimDetails"));
			}) { Permission=EnumPermType.InsPayCreate },
			new TrialAction("The payment of an ERA's claim is entered once more",x => {
				ArrangeEra(x);
				Attach(x);
				SetPaid(x.Keys["claim"],100,500);
			},x => {
				On(x,nameof(FormEtrans835ClaimPay),form => { });
				Open(x,form => EtransL.ImportEraClaimData(Get<X835>(form,"_x835"),Get<X835>(form,"_x835").ListClaimsPaid[0],Claims.GetClaim(x.Keys["claim"]),Patients.GetPat(x.Keys["patient"]),
					ClaimProcs.RefreshForClaim(x.Keys["claim"])));
			}) { Permission=EnumPermType.InsPayCreate },
			#region Two ERAs of one file, with one time of import, for one claim
			new TrialAction("Two ERAs of one file pay one claim, and both are entered",ArrangeTwoEras,x => {
				On(x,nameof(FormEtrans835ClaimPay),form => SayPayments(x,form,"Opened"));
				Open(x,form => DoubleClick(form,"gridClaimDetails"));
				SayEras(x);
				Open(x,form => DoubleClick(form,"gridClaimDetails"),era:SECOND_ERA);
				SayEras(x);
			}) { Permission=EnumPermType.InsPayCreate },
			new TrialAction("Two ERAs of one file pay one claim, and both are processed by one click",ArrangeTwoEras,x => {
				Open(x,form => Press(form,"butAutoProcess_Click"),"");
				SayEras(x);
				Open(x,form => Press(form,"butAutoProcess_Click"),"",SECOND_ERA);
				SayEras(x);
			}) { Permission=EnumPermType.InsPayCreate },
			#endregion Two ERAs of one file, with one time of import, for one claim
			new TrialAction("The note of an ERA is changed",ArrangeEra,x => Open(x,form => Type(form,"textNote","Example note"))) { Permission=EnumPermType.InsPayCreate },
			new TrialAction("An ERA is processed by one click",ArrangeEra,x => Open(x,form => Press(form,"butAutoProcess_Click"),"")) { Permission=EnumPermType.InsPayCreate },
			new TrialAction("An ERA with a denied procedure is processed by one click",x => {
				ArrangeEra(x,100,0);
				SetPrefs((PrefName.EraNoAutoProcessCarcCodes,"97"));
				EraAutoSplit.SetEnabled(true);
			},x => Open(x,form => Press(form,"butAutoProcess_Click"),"")) { Permission=EnumPermType.InsPayCreate },
			new TrialAction("The check of an ERA is entered",ArrangeEraPaid,x => {
				On(x,nameof(FormClaimPayEdit),form => Type(form,"textNote","From the ERA"));
				On(x,nameof(FormClaimPayBatch),form => { });
				Open(x,form => Press(form,"butBatch_Click"),"");
			}) { Permission=EnumPermType.InsPayCreate },
			new TrialAction("The check of an ERA is given up",ArrangeEraPaid,x => {
				On(x,nameof(FormClaimPayEdit),form => x.Keys[GIVEN_UP]=Get<ClaimPayment>(form,"ClaimPaymentCur").ClaimPaymentNum,"");
				Open(x,form => Press(form,"butBatch_Click"),"");
			}) { Permission=EnumPermType.InsPayCreate },
			new TrialAction("A claim is detached from an ERA",x => {
				ArrangeEra(x);
				Attach(x);
			},x => Open(x,form => {
				Get<GridOD>(form,"gridClaimDetails").SetSelected(0,true);
				Press(form,"butDetachClaim_Click");
			})) { Permission=EnumPermType.InsPayCreate },
			new TrialAction("The claim of an ERA is looked for again",x => {
				ArrangeEra(x);
				Etrans835Attaches.Insert(new Etrans835Attach { EtransNum=x.Keys["era"],ClaimNum=0,ClpSegmentIndex=GetEra(x).ListClaimsPaid[0].ClpSegmentIndex });
			},x => Open(x,form => {
				Get<GridOD>(form,"gridClaimDetails").SetSelected(0,true);
				Press(form,"buttonFindClaimMatch_Click");
			})) { Permission=EnumPermType.InsPayCreate },
			new TrialAction("The claim of an ERA is picked from the patient's claims, and its payment is entered",ArrangeEraNotFound,x => {
				On(x,nameof(FormEtrans835ClaimSelect),form => Get<GridOD>(form,"gridClaims").SetSelected(0,true),"butOK_Click");//says that the date of service is another one, and goes on
				On(x,nameof(FormEtrans835ClaimPay),form => SayPayments(x,form,"To be saved"));
				Open(x,form => DoubleClick(form,"gridClaimDetails"));
			}) { Permission=EnumPermType.InsPayCreate },
			new TrialAction("The claim of an ERA gets a custom tracking entry from the ERA's window",ArrangeEra,x => {
				On(x,nameof(FormClaimCustomTrackingUpdate),form => ClaimsOtherActions.ChooseTracking(form,"Asked the payer about the denial"));
				Open(x,form => {
					Get<GridOD>(form,"gridClaimDetails").SetSelected(0,true);
					Press(form,"gridClaimDetails_RightClickHelper",Get<ContextMenuStrip>(form,"_contextMenuClaimDetails").Items[1],EventArgs.Empty);
				});
			}) { Permission=EnumPermType.InsPayCreate },
			new TrialAction("The payment of a claim that the payer split into two is entered",ArrangeEraOfTwoParts,x => {
				On(x,nameof(FormEtrans835ClaimPay),form => SayPayments(x,form,"To be saved"));
				Open(x,form => DoubleClick(form,"gridClaimDetails"));
			}) { Permission=EnumPermType.InsPayCreate },
			new TrialAction("An ERA is deleted",ArrangeEra,x => Open(x,form => Press(form,"butDelete_Click"),"")) { Permission=EnumPermType.InsPayCreate },
			new TrialAction("An ERA whose claim is received is not deleted",ArrangeEraPaid,x => Open(x,form => Press(form,"butDelete_Click"),"")) { Permission=EnumPermType.InsPayCreate },
			new TrialAction("The list of ERAs makes the summaries that are missing",ArrangeEra,x => EtransL.AddMissingEtrans835s(DateTime.Today.AddDays(-1),DateTime.Today.AddDays(1))) { Permission=EnumPermType.InsPayCreate },
			new TrialAction("An ERA that was processed by itself is acknowledged",x => {
				ArrangeEraPaid(x);
				AddSummary(x);
			},x => InReport(x,form => Press(form,"butAcknowledge_Click"))) { Permission=EnumPermType.InsPayCreate },
			new TrialAction("The second claims of an ERA are sent on",x => {
				ArrangeClaimsOfTwoPlans(x);
				AddEra(x,100,500);
				Attach(x);
				SetSent(x.Keys["claim"],5);
				SetPaid(x.Keys["claim"],100,500);
				AddSummary(x);
			},x => InReport(x,form => {
				Press(form,"butSelectEob_Click");
				Get<GridOD>(form,"gridClaims").SetSelected(0,true);
				Press(form,"MenuItemProcessSecondaryClaims_Click");
			})) { Permission=EnumPermType.InsPayCreate },
		}.Select(WithChangeBack).ToArray();

		public static readonly TrialRace[] Races=new[] {
			new TrialRace("A claim's note is saved while its payment is entered from an ERA",x => {
				ArrangeEra(x);
				DataCore.NonQ("UPDATE etrans SET DateTimeTrans=CURDATE() WHERE EtransNum="+POut.Long(x.Keys["era"]));//the window's log line prints it
			},x => Edit(x,form => Type(form,"textNote","First")),x => {
				On(x,nameof(FormEtrans835ClaimPay),form => { });
				Open(x,form => DoubleClick(form,"gridClaimDetails"));
			},x => {
				x.Say("The claim's note",Claims.GetClaim(x.Keys["claim"]).ClaimNote);
				ClaimsActions.SayAfter(x);
				OpenAgain(x);
				DataCore.NonQ("UPDATE claim SET ClaimIdentifier='' WHERE ClaimNum="+POut.Long(x.Keys["claim"]));//or the next round would do it, to a claim that belongs to this one
			}) { Permission=EnumPermType.InsPayCreate,MeetAt=new[] { "saveClaimEdit","receiveEraClaim" } },
			new TrialRace("A claim's note is saved while its payment is entered",x => ArrangeSent(x),x => Edit(x,form => Type(form,"textNote","First")),ClaimsPaymentsActions.PayByProcedure,x => {
				x.Say("The claim's note",Claims.GetClaim(x.Keys["claim"]).ClaimNote);
				ClaimsActions.SayAfter(x);
				OpenAgain(x);
			}) { Permission=EnumPermType.InsPayCreate,MeetAt=new[] { "saveClaimEdit","receiveClaimPayment" } },
			//The second time Edit Claim asks for the claim is for the version that its payment goes with; it has read the claim's row before.
			new TrialRace("A claim's note is saved between what Edit Claim read and its payment",x => ArrangeSent(x),x => Edit(x,form => Type(form,"textNote","First")),ClaimsPaymentsActions.PayByProcedure,x => {
				x.Say("The claim's note",Claims.GetClaim(x.Keys["claim"]).ClaimNote);
				ClaimsActions.SayAfter(x);
				OpenAgain(x);
			}) { Permission=EnumPermType.InsPayCreate,MeetAt=new[] { "saveClaimEdit","receiveClaimPayment" },SavedBefore="getClaim",TimesAsked=2 },
		};

		///<summary>Edit Claim as whoever was refused opens it again: it must show what is stored now. Closed without a save.</summary>
		private static void OpenAgain(TrialContext trialContext) {
			Claim claim=Claims.GetClaim(trialContext.Keys["claim"]);
			string stored=ClaimReceiveRelated.GetClaimStatusText(Claims.GetClaimStatusEnumFromCurClaim(claim))+", paid "+Text(claim.InsPayAmt)+", note "+claim.ClaimNote;
			using FormClaimEdit formClaimEdit=new FormClaimEdit(claim,Patients.GetPat(claim.PatNum),Patients.GetFamily(claim.PatNum));
			Show(trialContext,formClaimEdit,form => {
				string shown=Get<OpenPmsDental.UI.ComboBox>(form,"comboClaimStatus").GetStringSelectedItems()+", paid "+Text(PIn.Double(Get<Control>(form,"textInsPayAmt").Text))
					+", note "+Get<Control>(form,"textNote").Text;
				if(shown!=stored) {
					throw new InvalidOperationException("Edit Claim opened again shows \""+shown+"\", and \""+stored+"\" is stored.");
				}
				trialContext.Say("Opened again",shown);
			},"");
		}

		#region Rows
		///<summary>A claim that was sent, and an ERA that pays 100.00 for the filling and 500.00 for the crown.</summary>
		private static void ArrangeEra(TrialContext trialContext) {
			ArrangeEra(trialContext,100,500);
		}

		private static void ArrangeEra(TrialContext trialContext,double paidFilling,double paidCrown) {
			ArrangeSent(trialContext);
			AddEra(trialContext,paidFilling,paidCrown);
		}

		///<summary>What is above the fee is told as a reduction of the payer's own (PI), with the reason of a contract (45): the program takes it for a contractual obligation all the same.</summary>
		private static void ArrangeEraOfPayersReduction(TrialContext trialContext) {
			ArrangeSent(trialContext);
			AddEra(trialContext,100,500,"PI");
		}

		///<summary>60.00 for the filling, a total payment of 240.00 that was spread, and for the crown paidCrown (null: the claim waits). The ERA pays 100.00 and 500.00; isCorrection: it first takes back
		///what was paid for the two procedures (claim status 22), and then tells 75.00 and 500.00 in its place.</summary>
		private static void ArrangeEraOfSpread(TrialContext trialContext,double? paidCrown,bool isCorrection) {
			ClaimsPaymentsActions.ArrangeBesides(trialContext,x => ClaimsPaymentsActions.ArrangeSpread(x,60,paidCrown,240));
			if(paidCrown==null) {
				DataCore.NonQ("UPDATE claim SET ClaimStatus='S',DateReceived='0001-01-01' WHERE ClaimNum="+POut.Long(trialContext.Keys["claim"]));
			}
			AddEra(trialContext,isCorrection ? 75 : 100,500);
			if(!isCorrection) {
				return;
			}
			TakeBackFirst(trialContext);
		}

		///<summary>The ERA tells first that 60.00 and 400.00 are taken back (claim status 22), and only then what it pays, 575.00.</summary>
		private static void TakeBackFirst(TrialContext trialContext) {
			Patient patient=Patients.GetPat(trialContext.Keys["patient"]);
			string dayDone=DateTime.Today.AddDays(-DAYS_AGO).ToString("yyyyMMdd",CultureInfo.InvariantCulture);
			string[] arrayTakenBack=new[] { "CLP*"+IDENTIFIER+"*22*-1400*-460*0*12*EXAMPLECONTROL*11","NM1*QC*1*"+patient.LName.ToUpperInvariant()+"*"+patient.FName.ToUpperInvariant()+"****MI*1234",
				"SVC*AD:"+FILLING+"*-200*-60**1","DTM*472*"+dayDone,"CAS*CO*45*-140","SVC*AD:"+CROWN+"*-1200*-400**1","DTM*472*"+dayDone,"CAS*CO*45*-800" };
			string start="~CLP*"+IDENTIFIER+"*1*";
			ChangeMessage(trialContext,x => x.Replace(start,"~"+string.Join("~",arrayTakenBack)+start).Replace("BPR*I*575*","BPR*I*115*")
				.Replace("~SE*"+CountSegments(x)+"*","~SE*"+(CountSegments(x)+arrayTakenBack.Length)+"*"));
		}

		///<summary>An ERA paid 60.00 and 400.00 (isSpread: and 240.00 as a total, which was spread), and another one is there now: it pays 20.00 and 30.00 more, or takes the two back and pays 75.00 and 500.00 in their place.</summary>
		private static void ArrangeLaterEra(TrialContext trialContext,bool isCorrection,bool isSpread) {
			ClaimsPaymentsActions.ArrangeBesides(trialContext,x => {
				if(isSpread) {
					ClaimsPaymentsActions.ArrangeSpread(x,60,400,240);
					return;
				}
				ArrangeSent(x);
				SetPaid(x.Keys["claim"],60,400);
			});
			AddEra(trialContext,60,400);
			Attach(trialContext);
			DataCore.NonQ("UPDATE claimproc SET Etrans835AttachNum=(SELECT MAX(Etrans835AttachNum) FROM etrans835attach WHERE ClaimNum="+POut.Long(trialContext.Keys["claim"])+") WHERE IsTransfer=0 AND ClaimNum="+POut.Long(trialContext.Keys["claim"]));
			DataCore.NonQ("UPDATE etrans SET DateTimeTrans=CURDATE()-INTERVAL 2 DAY WHERE EtransNum="+POut.Long(trialContext.Keys["era"]));
			trialContext.Keys["earlier_era"]=trialContext.Keys["era"];
			AddEra(trialContext,isCorrection ? 75 : 20,isCorrection ? 500 : 30);
			ChangeMessage(trialContext,x => x.Replace("*EXAMPLECHECK*","*EXAMPLECHECK2*"));
			if(isCorrection) {
				TakeBackFirst(trialContext);
			}
		}

		private static void ArrangeEraPaid(TrialContext trialContext) {
			ArrangeEra(trialContext);
			Attach(trialContext);
			SetPaid(trialContext.Keys["claim"],100,500);
		}

		private static void AddEra(TrialContext trialContext,double paidFilling,double paidCrown,string groupCode="CO") {
			SetPrefs((PrefName.EraAutomationBehavior,POut.Int((int)EraAutomationMode.SemiAutomatic)),(PrefName.EraNoAutoProcessCarcCodes,""));
			EraAutoSplit.SetEnabled(false);
			DataCore.NonQ("UPDATE claim SET ClaimIdentifier='' WHERE ClaimIdentifier='"+IDENTIFIER+"'");//of the action before
			DataCore.NonQ("UPDATE claim SET ClaimIdentifier='"+IDENTIFIER+"' WHERE ClaimNum="+POut.Long(trialContext.Keys["claim"]));
			Patient patient=Patients.GetPat(trialContext.Keys["patient"]);
			trialContext.Keys["era"]=EtransT.Insert835Etrans(GetMessage(patient,(FILLING,200,paidFilling),(CROWN,1200,paidCrown)).Replace("CAS*CO*","CAS*"+groupCode+"*"),DateTime.Today).EtransNum;
			trialContext.Keys["era_text"]=Etranss.GetEtrans(trialContext.Keys["era"]).EtransMessageTextNum;
		}

		///<summary>The ERA has a control number that no claim has and another date of service, so nothing is found. Only the patient's name leads to the claim: nobody else may have it.</summary>
		private static void ArrangeEraNotFound(TrialContext trialContext) {
			ArrangeSent(trialContext);
			DataCore.NonQ("UPDATE patient SET LName='Example',FName='Robin' WHERE LName='Pickering' AND FName='Nell'");//of the action before
			DataCore.NonQ("UPDATE patient SET LName='Pickering',FName='Nell' WHERE PatNum="+POut.Long(trialContext.Keys["patient"]));
			AddEra(trialContext,100,500);
			DataCore.NonQ("UPDATE claim SET ClaimIdentifier='' WHERE ClaimNum="+POut.Long(trialContext.Keys["claim"]));
			string ToDay(int daysAgo) => DateTime.Today.AddDays(-daysAgo).ToString("yyyyMMdd",CultureInfo.InvariantCulture);
			ChangeMessage(trialContext,x => x.Replace("DTM*472*"+ToDay(DAYS_AGO),"DTM*472*"+ToDay(DAYS_AGO+1)));
		}

		///<summary>The same payment with the filling and the crown each in a claim of its own, both under the one control number.</summary>
		private static void ArrangeEraOfTwoParts(TrialContext trialContext) {
			ArrangeEra(trialContext);
			Patient patient=Patients.GetPat(trialContext.Keys["patient"]);
			string start="CLP*"+IDENTIFIER+"*1*";
			string end="*0*12*EXAMPLECONTROL*11";
			string second="~"+start+"1200*500"+end+"~NM1*QC*1*"+patient.LName.ToUpperInvariant()+"*"+patient.FName.ToUpperInvariant()+"****MI*1234";
			ChangeMessage(trialContext,x => x.Replace(start+"1400*600"+end,start+"200*100"+end).Replace("~SVC*AD:"+CROWN+"*",second+"~SVC*AD:"+CROWN+"*")
				.Replace("~SE*"+CountSegments(x)+"*","~SE*"+(CountSegments(x)+2)+"*"));
		}

		///<summary>From ST to SE, as SE says it.</summary>
		private static int CountSegments(string message) {
			List<string> listSegments=message.Split('~').ToList();
			return listSegments.FindIndex(x => x.StartsWith("SE*",StringComparison.Ordinal))-listSegments.FindIndex(x => x.StartsWith("ST*",StringComparison.Ordinal))+1;
		}

		private static void ChangeMessage(TrialContext trialContext,Func<string,string> funcChange) {
			string where=" WHERE EtransMessageTextNum="+POut.Long(trialContext.Keys["era_text"]);
			string message=DataCore.GetScalar("SELECT MessageText FROM etransmessagetext"+where);
			string messageNew=funcChange(message);
			if(messageNew==message) {
				throw new InvalidOperationException("The ERA's message is not as this action expects it: nothing was changed in it.");
			}
			DataCore.NonQ("UPDATE etransmessagetext SET MessageText='"+POut.String(messageNew)+"'"+where);
		}

		///<summary>The second one is a payment of its own, 20.00 and 30.00 more for the same claim. The import gives all ERAs of a file one time.</summary>
		private static void ArrangeTwoEras(TrialContext trialContext) {
			ArrangeEra(trialContext);
			Attach(trialContext);
			string text=GetMessage(Patients.GetPat(trialContext.Keys["patient"]),(FILLING,200,20),(CROWN,1200,30)).Replace("*EXAMPLECHECK*","*EXAMPLECHECK2*");
			trialContext.Keys[SECOND_ERA]=EtransT.Insert835Etrans(text,DateTime.Today).EtransNum;
			trialContext.Keys["second_era_text"]=Etranss.GetEtrans(trialContext.Keys[SECOND_ERA]).EtransMessageTextNum;
			Attach(trialContext,SECOND_ERA);
			DataCore.NonQ("UPDATE etrans SET DateTimeTrans=CURDATE() WHERE EtransNum IN("+POut.Long(trialContext.Keys["era"])+","+POut.Long(trialContext.Keys[SECOND_ERA])+")");
		}

		///<summary>As version 0.5.3 left a claim whose crown was split off in the ERA's window, which was then saved: a total payment with what the ERA says of the crown.</summary>
		private static void ArrangeUnseenTotal(TrialContext trialContext,double paid,double writeOff) {
			ArrangeEra(trialContext,100,paid);
			Attach(trialContext);
			long claimNum=trialContext.Keys["claim"];
			Claim claimSplit=Claims.InsertSplitClaim(Claims.GetClaim(claimNum),new List<ClaimProc> { GetRows(claimNum).First(x => x.ProcNum==trialContext.Keys["crown"]) });
			trialContext.Keys["split_claim"]=claimSplit.ClaimNum;
			Etrans835Attaches.Insert(new Etrans835Attach { EtransNum=trialContext.Keys["era"],ClaimNum=claimSplit.ClaimNum,ClpSegmentIndex=GetEra(trialContext).ListClaimsPaid[0].ClpSegmentIndex });
			SetPaid(claimNum,100);
			ClaimProc claimProc=GetRows(claimNum)[0];
			claimProc.WriteOff=100;
			ClaimProcs.Update(claimProc);
			ClaimProc claimProcTotal=claimProc.Copy();
			claimProcTotal.ClaimProcNum=0;
			claimProcTotal.ProcNum=0;
			claimProcTotal.FeeBilled=0;
			claimProcTotal.InsPayEst=0;
			claimProcTotal.CodeSent="";
			claimProcTotal.InsPayAmt=paid;
			claimProcTotal.WriteOff=writeOff;
			ClaimProcs.Insert(claimProcTotal);
			Claim claim=Claims.GetClaim(claimNum);
			claim.InsPayAmt=100+paid;
			claim.WriteOff=100+writeOff;
			Claims.Update(claim);
		}

		private static X835 GetEra(TrialContext trialContext,string era="era") {
			Etrans etrans=Etranss.GetEtrans(trialContext.Keys[era]);
			return new X835(etrans,EtransMessageTexts.GetMessageText(etrans.EtransMessageTextNum),etrans.TranSetId835);
		}

		private static void Attach(TrialContext trialContext,string era="era") {
			Etrans835Attaches.Insert(new Etrans835Attach { EtransNum=trialContext.Keys[era],ClaimNum=trialContext.Keys["claim"],ClpSegmentIndex=GetEra(trialContext,era).ListClaimsPaid[0].ClpSegmentIndex });
		}

		///<summary>As the import leaves an ERA that it could not finish by itself.</summary>
		private static void AddSummary(TrialContext trialContext) {
			Etrans835 etrans835=new Etrans835 { EtransNum=trialContext.Keys["era"] };
			Etrans835s.Upsert(etrans835,GetEra(trialContext),newAutoProcessedStatus:X835AutoProcessed.FullAutoIncomplete);
		}

		///<summary>An 835 with one claim. What is not paid is above the plan's fee when something is paid, and else denied with 97.</summary>
		private static string GetMessage(Patient patient,params (string Code,double Fee,double Paid)[] arrayLines) {
			string day=DateTime.Today.ToString("yyyyMMdd",CultureInfo.InvariantCulture);
			string dayDone=DateTime.Today.AddDays(-DAYS_AGO).ToString("yyyyMMdd",CultureInfo.InvariantCulture);
			string total=Amount(arrayLines.Sum(x => x.Paid));
			List<string> listSegments=new List<string> { "ST*835*0001","BPR*I*"+total+"*C*CHK************"+day,"TRN*1*EXAMPLECHECK*1999999999","DTM*405*"+day,"N1*PR*EXAMPLE DENTAL PLAN","N3*1 EXAMPLE PLAZA",
				"N4*SALEM*OR*97301","N1*PE*EXAMPLE DENTAL OFFICE*XX*1999999999","LX*1","CLP*"+IDENTIFIER+"*1*"+Amount(arrayLines.Sum(x => x.Fee))+"*"+total+"*0*12*EXAMPLECONTROL*11",
				"NM1*QC*1*"+patient.LName.ToUpperInvariant()+"*"+patient.FName.ToUpperInvariant()+"****MI*1234","DTM*050*"+day };
			foreach((string code,double fee,double paid) in arrayLines) {
				listSegments.AddRange(new[] { "SVC*AD:"+code+"*"+Amount(fee)+"*"+Amount(paid)+"**1","DTM*472*"+dayDone,"CAS*CO*"+(paid==0 ? "97" : "45")+"*"+Amount(fee-paid) });
			}
			listSegments.Add("SE*"+(listSegments.Count+1).ToString(CultureInfo.InvariantCulture)+"*0001");
			return "ISA*00*"+"".PadRight(10)+"*00*"+"".PadRight(10)+"*ZZ*"+"EXAMPLEPAYER".PadRight(15)+"*ZZ*"+"EXAMPLEOFFICE".PadRight(15)+"*"+day.Substring(2)+"*1200*U*00501*000000001*0*T*:~"
				+"GS*HP*EXAMPLEPAYER*EXAMPLEOFFICE*"+day+"*1200*1*X*005010X221A1~"+string.Join("~",listSegments)+"~GE*1*1~IEA*1*000000001~";
		}

		private static string Amount(double amount) {
			return amount.ToStringNetFx("0.##",CultureInfo.InvariantCulture);
		}
		#endregion Rows

		#region What a click does
		///<summary>The ERA's window, as Claims Send opens it.</summary>
		private static void Open(TrialContext trialContext,Action<Form> action,string close="butSave_Click",string era="era") {
			Etrans etrans=Etranss.GetEtrans(trialContext.Keys[era]);
			using FormEtrans835Edit formEtrans835Edit=new FormEtrans835Edit { EtransCur=etrans,MessageText835=EtransMessageTexts.GetMessageText(etrans.EtransMessageTextNum),TranSetId835=etrans.TranSetId835 };
			Show(trialContext,formEtrans835Edit,action,close);
			SayClaims(trialContext);
			CheckSums(trialContext);
		}

		///<summary>What the lists of ERAs say of both, and the claim's rows.</summary>
		private static void SayEras(TrialContext trialContext) {
			trialContext.Say("Statuses",GetEra(trialContext).GetStatus()+", "+GetEra(trialContext,SECOND_ERA).GetStatus());
			SayRows(trialContext);
		}

		private static void SayRows(TrialContext trialContext) {
			foreach(ClaimProc claimProc in ClaimProcs.RefreshForClaim(trialContext.Keys["claim"]).OrderBy(x => x.CodeSent,StringComparer.Ordinal).ThenBy(x => x.ClaimProcNum)) {//supplemental rows are made in no fixed order
				trialContext.Say("Row",claimProc.CodeSent+" "+claimProc.Status+", paid "+Text(claimProc.InsPayAmt)+", write-off "+Text(claimProc.WriteOff)+", deductible "+Text(claimProc.DedApplied));
			}
		}

		private static void TypePayment(Form form,int row,string column,string text) {
			Get<GridOD>(form,"gridPayments").ListGridRows[row].Cells[Get<int>(form,column)].Text=text;
			Press(form,"gridMain_CellTextChanged",form,EventArgs.Empty);//the grid raises it only for keys, and the totals are asked about when it is saved
		}

		private static void Split(Form form,int row) {
			TypePayment(form,row,"_idxInsPayEst","0");
			TypePayment(form,row,"_idxWriteoff","0");
			TypePayment(form,row,"_idxSplit","X");
			Press(form,"butSplitProcs_Click");
		}

		///<summary>The rows staff see: what they are of, and the four amounts.</summary>
		private static void SayPayments(TrialContext trialContext,Form form,string when) {
			foreach(GridRow gridRow in Get<GridOD>(form,"gridPayments").ListGridRows) {
				trialContext.Say(when,(((ClaimProc)gridRow.Tag).ProcNum==0 ? "a total payment" : "a procedure")+string.Concat(new[] { "_idxDeduct","_idxAllowed","_idxInsPayEst","_idxWriteoff" }.Select(x => " | "
					+gridRow.Cells[Get<int>(form,x)].Text)));
			}
		}

		///<summary>All amounts of the total payment row are typed to 0.</summary>
		private static void ClearTotal(TrialContext trialContext,Form form) {
			SayPayments(trialContext,form,"Opened again");
			int row=Get<GridOD>(form,"gridPayments").ListGridRows.FindIndex(x => ((ClaimProc)x.Tag).ProcNum==0);
			if(row<0) {
				throw new InvalidOperationException("The window has no total payment.");
			}
			foreach(string column in new[] { "_idxDeduct","_idxAllowed","_idxInsPayEst","_idxWriteoff" }) {
				TypePayment(form,row,column,"0");
			}
			SayPayments(trialContext,form,"To be saved");
		}

		///<summary>A double-click in Edit Claim on the total payment, that window's button, and Edit Claim's Save.</summary>
		private static void EditTotal(TrialContext trialContext,Action<Form> action,string close="butSave_Click") {
			On(trialContext,nameof(FormClaimProc),action,close);
			Edit(trialContext,form => DoubleClick(form,"gridProc",Get<GridOD>(form,"gridProc").ListGridRows.FindIndex(x => ((ClaimProc)x.Tag).ProcNum==0)));
		}

		///<summary>The row that nobody entered is deleted; the payer's 500 and its write-off of 700 are entered in the claim that they belong to.</summary>
		private static void MoveToSplitClaim(TrialContext trialContext) {
			EditTotal(trialContext,form => {
				SayLocks(trialContext,form);
				Press(form,"butDelete_Click");
			},"");
			On(trialContext,nameof(FormClaimPayTotal),form => {
				TypeCell(form,0,"Write-off","700");
				ClaimsPaymentsActions.TypePaid(form,0,"500");
			});
			Edit(trialContext,form => {
				SelectRows(form,trialContext.Keys["crown"]);
				Press(form,"butPayProc_Click");
			},claim:"split_claim");
		}

		private static void SayLocks(TrialContext trialContext,Form form) {
			trialContext.Say("Paid can be typed",!Get<TextBox>(form,"textInsPayAmt").ReadOnly);
			trialContext.Say("Write-off can be typed",!Get<TextBox>(form,"textWriteOff").ReadOnly);
			trialContext.Say("Delete can be pressed",Get<Control>(form,"butDelete").Enabled);
			trialContext.Say("Save can be pressed",Get<Control>(form,"butSave").Enabled);
		}

		///<summary>ERAs Automatically Processed, with the ERA marked.</summary>
		private static void InReport(TrialContext trialContext,Action<Form> action) {
			using FormRpEraAutoProcessed formRpEraAutoProcessed=new FormRpEraAutoProcessed();
			Show(trialContext,formRpEraAutoProcessed,form => {
				GridOD gridOD=Get<GridOD>(form,"gridEras");
				for(int i=0;i<gridOD.ListGridRows.Count;i++) {
					object tag=gridOD.ListGridRows[i].Tag;
					Etrans etrans=(Etrans)(tag.GetType().GetProperty("EtransForRow")?.GetValue(tag)??tag.GetType().GetField("EtransForRow")!.GetValue(tag))!;
					gridOD.SetSelected(i,etrans.EtransNum==trialContext.Keys["era"]);
				}
				action(form);
			},"");
			SayClaims(trialContext);
			CheckSums(trialContext);
		}
		#endregion What a click does
	}
}
