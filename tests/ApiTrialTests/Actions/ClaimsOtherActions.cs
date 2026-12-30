// The claims area: custom tracking, attachments, overpayments made supplemental, insurance adjustments, preauthorizations, estimates from Edit Procedure, transfers of insurance money,
// what a payment plan and orthodontics do to claims, the stored eligibility answers, and who keeps the claims. No request for eligibility is sent: the answers are made up.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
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
	public static class ClaimsOtherActions {
		public static readonly TrialAction[] Actions=new[] {
			#region Custom tracking
			new TrialAction("A claim gets a custom tracking entry",ArrangeUntracked,x => Track(x,new[] { "claim" },null,"Called the payer")) { Permission=EnumPermType.ClaimView },
			new TrialAction("A claim's custom tracking is set to none",ArrangeTracked,x => Track(x,new[] { "claim" },null,"Nothing open",isNone:true)) { Permission=EnumPermType.ClaimView },
			new TrialAction("Two claims get one custom tracking entry each",x => {
				ArrangeSent(x);
				x.Keys["other_claim"]=x.Keys["claim"];
				ArrangeUntracked(x);
			},x => Track(x,new[] { "claim","other_claim" },null,"Both asked about")) { Permission=EnumPermType.ClaimSend },
			new TrialAction("A custom tracking entry is changed",ArrangeTracked,x => Track(x,new[] { "claim" },x.Keys["tracking"],"Asked again")) { Permission=EnumPermType.ClaimView },
			new TrialAction("A claim is cleared with zero payments in Outstanding Insurance Claims",ArrangeSent,x => ZeroOut(x,"claim")) { Permission=EnumPermType.SecurityAdmin,User=TrialUser.Administrator },
			new TrialAction("A claim is cleared with zero payments, and the second plan's is worked out again",x => {
				ArrangeClaimsOfTwoPlans(x);
				SetSent(x.Keys["claim"],5);
			},x => ZeroOut(x,"claim")) { Permission=EnumPermType.SecurityAdmin,User=TrialUser.Administrator },
			new TrialAction("A medical EOB is attached to a claim",ArrangeSent,x => {
				string path=Path.Combine(x.Folder,"answer.pdf");
				File.WriteAllText(path,"%PDF-1.4\n%%EOF\n");
				if(OpenPmsDentalBusiness.Api.ApiClaims.IsClaimsAreaServed()) {
					ClaimsMedicalEob.AttachFileRouted(x.Keys["claim"],path,ClaimAttaches.MEDICAL_EOB_DISPLAY_PREFIX+"answer.pdf");
				}
				else {
					ClaimAttaches.AttachFileToClaim(x.Keys["claim"],path,ClaimAttaches.MEDICAL_EOB_DISPLAY_PREFIX+"answer.pdf");
				}
			}) { Permission=EnumPermType.ClaimView },
			new TrialAction("A claim is given to a user in Outstanding Insurance Claims",ArrangeSent,x => Assign(x,0,Security.CurUser.UserNum)) { Permission=EnumPermType.ClaimSend },
			new TrialAction("A claim is given to another user",ArrangeAssigned,x => Assign(x,x.Keys["tracking"],Security.CurUser.UserNum)) { Permission=EnumPermType.ClaimSend },
			new TrialAction("A claim is given to nobody again",ArrangeAssigned,x => Assign(x,x.Keys["tracking"],0)) { Permission=EnumPermType.ClaimSend },
			#endregion Custom tracking

			#region Attachments
			new TrialAction("A claim gets an attachment, a narrative and the clearinghouse's ID",ArrangeClaim,x => Attach(x,claim => {
				claim.Attachments.Add(new ClaimAttach { ClaimNum=claim.ClaimNum,DisplayedFileName="Example.jpg",ActualFileName="Example.jpg",ImageReferenceId=0 });
				claim.AttachedFlags="Mail,XRay";
				claim.AttachmentID="EX12345";
				claim.Narrative="Fractured cusp.";
			})) { Permission=EnumPermType.ClaimView },
			new TrialAction("A claim's attachment is taken away",x => {
				ArrangeClaim(x);
				DataCore.NonQ("INSERT INTO claimattach (ClaimNum,DisplayedFileName,ActualFileName,ImageReferenceId) VALUES ("+POut.Long(x.Keys["claim"])+",'Example.jpg','Example.jpg',0)");
			},x => Attach(x,claim => claim.Attachments.Clear())) { Permission=EnumPermType.ClaimView },
			new TrialAction("A claim's attachment window changes nothing",ArrangeClaim,x => Attach(x,claim => { })) { Permission=EnumPermType.ClaimView,ChangesNothing="nothing was changed in the window" },
			#endregion Attachments

			#region Overpayments
			new TrialAction("What insurance overpaid is made a supplemental payment",x => {
				ArrangePaid(x);
				List<ClaimProc> listClaimProcs=GetRows(x.Keys["claim"]);
				ClaimProc claimProc=ClaimProcs.CreateOverpay(listClaimProcs[0],-40);
				ClaimProcs.Insert(claimProc);
			},x => Edit(x,form => {
				On(x,nameof(FormClaimOverpay),formOverpay => {
					Get<GridOD>(formOverpay,"gridMain").SetSelected(0,true);
					Press(formOverpay,"butToSupplemental_Click");
				},"");
				Press(form,"butInsuranceOverpaid_Click");
			})) { Permission=EnumPermType.InsPayCreate },
			#endregion Overpayments

			#region Insurance adjustments
			new TrialAction("An insurance adjustment is added to the plan",x => ArrangeWork(x),x => Adjust(x,ClaimProcs.CreateInsPlanAdjustment(x.Keys["patient"],x.Keys["plan"],x.Keys["inssub"]),true,"300","50")) { Permission=EnumPermType.FamilyModule },
			new TrialAction("An insurance adjustment is changed",ArrangeAdjusted,x => Adjust(x,ClaimProcs.GetOneClaimProc(x.Keys["adjustment"]),false,"250","25")) { Permission=EnumPermType.FamilyModule },
			new TrialAction("An insurance adjustment is saved as it was",ArrangeAdjusted,x => Adjust(x,ClaimProcs.GetOneClaimProc(x.Keys["adjustment"]),false,"",""))
				{ Permission=EnumPermType.FamilyModule,ChangesNothing="the same values are saved" },
			new TrialAction("An insurance adjustment is deleted",ArrangeAdjusted,x => Adjust(x,ClaimProcs.GetOneClaimProc(x.Keys["adjustment"]),false,"","","butDelete_Click")) { Permission=EnumPermType.FamilyModule },
			#endregion Insurance adjustments

			#region Preauthorizations
			new TrialAction("A preauthorization is made",ArrangePlanned,x => NewPreAuth(x,"butSave_Click")) { Permission=EnumPermType.ClaimView },
			new TrialAction("A preauthorization is given up in Edit Claim",ArrangePlanned,x => NewPreAuth(x,"")) { Permission=EnumPermType.ClaimView,ChangesNothing="the new preauthorization is cancelled" },
			new TrialAction("The answer to a preauthorization is entered",ArrangePreAuth,x => Edit(x,form => {
				On(x,nameof(FormClaimPayPreAuth),formPay => {
					TypeCell(formPay,0,"Estimate","80");
					TypeCell(formPay,1,"Estimate","550");
					TypeCell(formPay,1,"Remarks","Once in five years");
				});
				Press(form,"butPayProc_Click");
			})) { Permission=EnumPermType.InsPayCreate },
			new TrialAction("A preauthorization whose rows became those of a claim, with rows in the blue book, has them back as it is saved",x => {
				ArrangePreAuth(x);
				DataCore.NonQ("UPDATE claimproc SET Status="+(int)ClaimProcStatus.NotReceived+" WHERE ClaimNum="+POut.Long(x.Keys["claim"]));
				DataCore.NonQ("INSERT INTO insbluebook (ProcCodeNum,CarrierNum,PlanNum,GroupNum,InsPayAmt,AllowedOverride,DateTEntry,ProcNum,ProcDate,ClaimType,ClaimNum) "
					+"SELECT procedurelog.CodeNum,insplan.CarrierNum,insplan.PlanNum,insplan.GroupNum,0,-1,NOW(),procedurelog.ProcNum,procedurelog.ProcDate,'P',claimproc.ClaimNum FROM claimproc "
					+"INNER JOIN procedurelog ON procedurelog.ProcNum=claimproc.ProcNum INNER JOIN insplan ON insplan.PlanNum=claimproc.PlanNum WHERE claimproc.ClaimNum="+POut.Long(x.Keys["claim"]));
			},x => {
				Edit(x,form => Press(form,"butSave_Click"));//says that the rows were changed back, and stays open; the second one saves
				x.Say("Rows in the blue book",DataCore.GetScalar("SELECT COUNT(*) FROM insbluebook WHERE ClaimNum="+POut.Long(x.Keys["claim"])));
			}) { Permission=EnumPermType.ClaimView },
			new TrialAction("A preauthorization is deleted",ArrangePreAuth,x => Edit(x,form => Press(form,"butDelete_Click"),"")) { Permission=EnumPermType.ClaimDelete },
			new TrialAction("A preauthorization with a scanned EOB is deleted",x => {
				ArrangePreAuth(x);
				DataCore.NonQ("INSERT INTO eobattach (ClaimPaymentNum,DateTCreated,FileName,RawBase64,ClaimNumPreAuth) VALUES (0,CURDATE(),'estimate.pdf','',"+POut.Long(x.Keys["claim"])+")");
			},x => Edit(x,form => Press(form,"butDelete_Click"),"")) { Permission=EnumPermType.ClaimDelete },
			#endregion Preauthorizations

			#region Edit Procedure
			new TrialAction("Add Estimate in Edit Procedure",x => {
				ArrangePlanned(x);
				DataCore.NonQ("DELETE FROM claimproc WHERE ProcNum="+POut.Long(x.Keys["crown"]));
			},x => EditProcedure(x,form => Press(form,"butAddEstimate_Click"),true)) { Permission=EnumPermType.InsWriteOffEdit },
			new TrialAction("Add Estimate in Edit Procedure is given up",x => {
				ArrangePlanned(x);
				DataCore.NonQ("DELETE FROM claimproc WHERE ProcNum="+POut.Long(x.Keys["crown"]));
			},x => EditProcedure(x,form => Press(form,"butAddEstimate_Click"),false)) { Permission=EnumPermType.InsWriteOffEdit },
			new TrialAction("The estimates of a procedure are worked out and not saved",ArrangePlanned,x => {
				long patNum=x.Keys["patient"];
				Family family=Patients.GetFamily(patNum);
				List<InsSub> listInsSubs=InsSubs.RefreshForFam(family);
				List<InsPlan> listInsPlans=InsPlans.RefreshForSubList(listInsSubs);
				List<PatPlan> listPatPlans=PatPlans.Refresh(patNum);
				List<ClaimProc> listClaimProcs=ClaimProcs.Refresh(patNum);
				Procedure procedure=Procedures.GetOneProc(x.Keys["crown"],false);
				procedure.ProcFee=900;//typed, and not saved
				OpenPmsDentalBusiness.Procedures.ComputeEstimates(procedure,patNum,ref listClaimProcs,false,listInsPlans,listPatPlans,Benefits.Refresh(listPatPlans,listInsSubs),new List<ClaimProcHist>(),
					new List<ClaimProcHist>(),false,family.GetPatient(patNum).Age,listInsSubs);
				x.Say("Estimates",string.Join("; ",listClaimProcs.Where(y => y.ProcNum==x.Keys["crown"]).Select(y => y.Status+" "+y.InsEstTotal+" "+y.Percentage+" "+y.BaseEst+" "+y.WriteOffEst+" "+y.DoDelete)));
			}) { ChangesNothing="the estimates are only shown",Permission=EnumPermType.ClaimView,OpenToAnybody=new[] { "previewClaimEstimates" } },
			#endregion Edit Procedure

			#region Transfers
			new TrialAction("Claims paid as a total are spread over their procedures",x => {
				ArrangeSent(x);
				PayAsTotal(x,300);
			},x => {
				ClaimTransferResult claimTransferResult=PaymentEdit.TransferClaimsPayAsTotal(x.Keys["patient"],Patients.GetFamily(x.Keys["patient"]).GetPatNums(),
					"Automatic transfer of claims pay as total from income transfer.");
				x.Say("Rows made",claimTransferResult?.ListClaimProcsInserted.Count);
				SayClaims(x);
				CheckSums(x);
			}) { Permission=EnumPermType.AccountModule },
			new TrialAction("Claims paid as a total, when there are none",ArrangePaid,x => {
				ClaimTransferResult claimTransferResult=PaymentEdit.TransferClaimsPayAsTotal(x.Keys["patient"],Patients.GetFamily(x.Keys["patient"]).GetPatNums(),
					"Automatic transfer of claims pay as total from income transfer.");
				x.Say("Rows made",claimTransferResult?.ListClaimProcsInserted.Count);
			}) { Permission=EnumPermType.AccountModule,ChangesNothing="no claim was paid as a total" },
			new TrialAction("What insurance paid too much goes to other procedures and to unearned",x => {
				ArrangeSent(x);
				SetPaid(x.Keys["claim"],1500,100);//more than both fees, 1400.00: only what is over goes to unearned
				x.Keys["check"]=NewCheck(1600,x.Keys["claim"]);
			},x => {
				InsOverpayResult insOverpayResult=PaymentEdit.TransferInsuranceOverpaymentsForFamily(Patients.GetFamily(x.Keys["patient"]),DateTime.Today);
				x.Say("Rows suggested",insOverpayResult.ListClaimProcSupplementals.Count);
				PaymentEdit.InsertInsOverpayResult(insOverpayResult,"Created via Insurance Overpayments within the Family Balancer tool.");
				SayClaims(x);
				//no CheckSums: the claim's own total does not follow the rows that the transfer adds
				Claim claim=Claims.GetClaim(x.Keys["claim"]);
				x.Say("Paid by the claim, and by its rows",claim.InsPayAmt.ToString("F2",CultureInfo.InvariantCulture)+", "
					+ClaimProcs.RefreshForClaim(claim.ClaimNum).Sum(y => y.InsPayAmt).ToString("F2",CultureInfo.InvariantCulture));
			}) { User=TrialUser.Administrator,Permission=EnumPermType.SecurityAdmin },
			#endregion Transfers

			#region Plans that pay by the month
			new TrialAction("A payment plan of insurance is deleted, whose claim is still open",x => {
				ArrangeSent(x);
				PayPlan payPlan=PayPlanT.CreatePayPlanNoCharges(x.Keys["patient"],600,DateTime.Today,Patients.GetPat(x.Keys["patient"]).Guarantor,planNum:x.Keys["plan"],insSubNum:x.Keys["inssub"]);
				x.Keys["payplan"]=payPlan.PayPlanNum;
				DataCore.NonQ("UPDATE claimproc SET PayPlanNum="+POut.Long(payPlan.PayPlanNum)+" WHERE ClaimNum="+POut.Long(x.Keys["claim"]));
			},x => {
				PayPlans.Delete(PayPlans.GetOne(x.Keys["payplan"]));
				SayClaims(x);
				CheckSums(x);
			}) { Permission=EnumPermType.PayPlanEdit },
			new TrialAction("The monthly claim of orthodontics is made",x => {
				ArrangeWork(x);
				Patient patient=Patients.GetPat(x.Keys["patient"]);
				DataCore.NonQ("UPDATE insplan SET OrthoType="+POut.Enum(OrthoClaimType.InitialPlusPeriodic)+",OrthoAutoProcFreq=0,OrthoAutoFeeBilled=150 WHERE PlanNum="+POut.Long(x.Keys["plan"]));
				x.Keys["ortho"]=NewWork(patient,"D8670","",0,daysAgo:0);
			},x => {//as FormOrthoAutoClaims.butGenerateClaims_Click, on the procedure that an earlier try left
				Patient patient=Patients.GetPat(x.Keys["patient"]);
				PatPlan patPlan=PatPlans.GetByPatPlanNum(x.Keys["patplan"]);
				InsSub insSub=InsSubs.GetOne(patPlan.InsSubNum);
				InsPlan insPlan=InsPlans.GetPlan(insSub.PlanNum,null);
				List<Benefit> listBenefits=Benefits.Refresh(new List<PatPlan> { patPlan },new List<InsSub> { insSub });
				Procedure procedureOrtho=Procedures.GetOneProc(x.Keys["ortho"],false);
				OrthoAutoEarlier orthoAutoEarlier=OrthoAutoClaims.GetEarlier(patient.PatNum,procedureOrtho.CodeNum,procedureOrtho.ProcDate,insSub.InsSubNum);
				x.Say("The procedure is found again",orthoAutoEarlier.Procedure?.ProcNum==procedureOrtho.ProcNum);
				OrthoAutoMade orthoAutoMade=OrthoAutoClaims.Make(orthoAutoEarlier,() => throw new InvalidOperationException("A second procedure."),procedure => {
					ClaimProc claimProc=Claims.ComputeOrthoAutoEstimate(procedure,patient,patPlan,insPlan,insSub,listBenefits);
					Claims.CreateClaimForOrthoProc("P",patPlan,insPlan,insSub,claimProc,procedure,150,DateTime.Today.AddMonths(-6),24,18);
				},OrthoAutoClaims.Remove);
				x.Say("Claim made",orthoAutoMade.IsMade+" "+orthoAutoMade.Reason);
				SayClaims(x);
				CheckSums(x);
			}) { Permission=EnumPermType.ClaimView },//asked by the menu, Tools > Ortho Auto Claims
			#endregion Plans that pay by the month

			#region Eligibility
			new TrialAction("The note of a stored eligibility request is changed",ArrangeEligibility,x => ShowEligibility(x,form => Type(form,"textNote","Active until the end of the year"),"butSave_Click")) { Permission=EnumPermType.ClaimSend },
			new TrialAction("A stored eligibility request is deleted with its answer",ArrangeEligibility,x => ShowEligibility(x,form => Press(form,"butDelete_Click"),"")) { Permission=EnumPermType.ClaimSend },
			#endregion Eligibility

			#region Who keeps the claims
			new TrialAction("Legacy Open Dental claims is turned on",x => {
				ArrangeWork(x);
				DataCore.NonQ("UPDATE claim SET ClaimStatus='Z',SecDateTEdit=SecDateTEdit WHERE ClaimStatus='W'");//the start has claims that wait to be sent, and the API does not change the setting before they are gone
			},x => {
				x.Say("Saved",SaveLegacy(true)!=ClaimsLegacySaveResult.Unchanged);
				DataCore.NonQ("UPDATE claim SET ClaimStatus='W',SecDateTEdit=SecDateTEdit WHERE ClaimStatus='Z'");
			}) { Permission=EnumPermType.Setup,User=TrialUser.Administrator },
			new TrialAction("Legacy Open Dental claims is turned off",x => {
				ArrangeWork(x);
				SetLegacyRow(true);
			},x => x.Say("Saved",SaveLegacy(false)!=ClaimsLegacySaveResult.Unchanged)) { Permission=EnumPermType.Setup,User=TrialUser.Administrator },
			//With the second row (docs/specs/legacy-claims-sending.md, section 9): claims that wait are no reason to refuse then, for whoever sends next takes them.
			new TrialAction("Legacy Open Dental claims is turned on while claims wait to be sent",x => {
				ArrangeWork(x);
				SetSendingOnly();
			},x => x.Say("Saved",SaveLegacy(true)!=ClaimsLegacySaveResult.Unchanged)) { Permission=EnumPermType.Setup,User=TrialUser.Administrator },
			new TrialAction("Legacy Open Dental claims is saved as it is",x => ArrangeWork(x),x => x.Say("Saved",SaveLegacy(false)!=ClaimsLegacySaveResult.Unchanged)) { Permission=EnumPermType.Setup,User=TrialUser.Administrator,
				ChangesNothing="the setting is as it was" },
			#endregion Who keeps the claims
		}.Select(WithChangeBack).ToArray();

		#region Rows
		///<summary>With the entries of the list that staff choose from: the start has none.</summary>
		private static void ArrangeUntracked(TrialContext trialContext) {
			ArrangeSent(trialContext);
			for(int i=Defs.GetDefsForCategory(DefCat.ClaimCustomTracking,true).Count;i<2;i++) {
				DefT.CreateDefinition(DefCat.ClaimCustomTracking,i==0 ? "Asked the payer" : "Payer answered");
			}
		}

		private static void ArrangeTracked(TrialContext trialContext) {
			ArrangeUntracked(trialContext);
			long defNum=Defs.GetDefsForCategory(DefCat.ClaimCustomTracking,true)[0].DefNum;
			trialContext.Keys["tracking"]=ClaimTrackings.Insert(new ClaimTracking { ClaimNum=trialContext.Keys["claim"],TrackingType=ClaimTrackingType.StatusHistory,Note="First call",TrackingDefNum=defNum,
				UserNum=Security.CurUser.UserNum });
			DataCore.NonQ("UPDATE claim SET CustomTracking="+POut.Long(defNum)+" WHERE ClaimNum="+POut.Long(trialContext.Keys["claim"]));
		}

		private static void ArrangeAssigned(TrialContext trialContext) {
			ArrangeSent(trialContext);
			trialContext.Keys["tracking"]=ClaimTrackings.Insert(new ClaimTracking { ClaimNum=trialContext.Keys["claim"],TrackingType=ClaimTrackingType.ClaimUser,
				UserNum=Userods.GetUserByName(TrialUser.Administrator,false).UserNum });
		}

		private static void ArrangeAdjusted(TrialContext trialContext) {
			ArrangeWork(trialContext);
			ClaimProc claimProc=ClaimProcs.CreateInsPlanAdjustment(trialContext.Keys["patient"],trialContext.Keys["plan"],trialContext.Keys["inssub"]);
			claimProc.InsPayAmt=300;
			claimProc.DedApplied=50;
			trialContext.Keys["adjustment"]=ClaimProcs.Insert(claimProc);
		}

		///<summary>The filling and the crown are planned and not done.</summary>
		private static void ArrangePlanned(TrialContext trialContext) {
			ArrangeWork(trialContext,ProcStat.TP);
		}

		private static void ArrangePreAuth(TrialContext trialContext) {
			ArrangePlanned(trialContext);
			PreAuthClaimResult preAuthClaimResult=CreatePreAuth(trialContext);
			if(preAuthClaimResult.Claim==null) {
				throw new InvalidOperationException("No preauthorization was made: "+preAuthClaimResult.Reason);
			}
			trialContext.Keys["claim"]=preAuthClaimResult.Claim.ClaimNum;
			SetSent(preAuthClaimResult.Claim.ClaimNum,5);
		}

		private static PreAuthClaimResult CreatePreAuth(TrialContext trialContext) {
			long patNum=trialContext.Keys["patient"];
			return PreAuthClaims.Create(Patients.GetPat(patNum),Patients.GetFamily(patNum),new List<long> { trialContext.Keys["filling"],trialContext.Keys["crown"] },trialContext.Keys["plan"],
				trialContext.Keys["inssub"],x => true);
		}

		///<summary>Entered with As Total: one row of the claim without a procedure.</summary>
		private static void PayAsTotal(TrialContext trialContext,double amount) {
			Claim claim=Claims.GetClaim(trialContext.Keys["claim"]);
			ClaimProcs.Insert(new ClaimProc { ClaimNum=claim.ClaimNum,PatNum=claim.PatNum,PlanNum=claim.PlanNum,InsSubNum=claim.InsSubNum,ProvNum=claim.ProvTreat,ClinicNum=claim.ClinicNum,
				Status=ClaimProcStatus.Received,InsPayAmt=amount,ProcDate=claim.DateService,DateCP=DateTime.Today,DateEntry=DateTime.Today });
			foreach(ClaimProc claimProc in GetRows(claim.ClaimNum).Where(x => x.ProcNum!=0)) {
				claimProc.Status=ClaimProcStatus.Received;
				claimProc.DateCP=DateTime.Today;
				claimProc.DateEntry=DateTime.Today;
				ClaimProcs.Update(claimProc);
			}
			DataCore.NonQ("UPDATE claim SET ClaimStatus='R',DateReceived=CURDATE(),InsPayAmt="+POut.Double(amount)+" WHERE ClaimNum="+POut.Long(claim.ClaimNum));
		}

		///<summary>A request and its answer as the program keeps them. Both are made up; no payer was asked.</summary>
		private static void ArrangeEligibility(TrialContext trialContext) {
			ArrangeWork(trialContext);
			long Insert(EtransType etransType,string text,long ackEtransNum) {
				EtransMessageText etransMessageText=new EtransMessageText { MessageText=text };
				EtransMessageTexts.Insert(etransMessageText);
				Etrans etrans=new Etrans { DateTimeTrans=DateTime.Today.AddHours(9),PatNum=trialContext.Keys["patient"],PlanNum=trialContext.Keys["plan"],InsSubNum=trialContext.Keys["inssub"],
					CarrierNum=trialContext.Keys["carrier"],Etype=etransType,EtransMessageTextNum=etransMessageText.EtransMessageTextNum,AckEtransNum=ackEtransNum,Note="" };
				return Etranss.Insert(etrans);
			}
			string envelope="ISA*00*          *00*          *ZZ*EXAMPLE        *ZZ*EXAMPLE        *260101*1200*U*00501*000000001*0*T*:~GS*{0}*EXAMPLE*EXAMPLE*20260101*1200*1*X*005010X279A1~"
				+"ST*{1}*0001*005010X279A1~BHT*0022*{2}*1*20260101*1200~HL*1**20*1~NM1*PR*2*EXAMPLE DENTAL PLAN*****PI*EX001~HL*2*1*21*1~NM1*1P*2*EXAMPLE DENTAL OFFICE*****XX*1234567893~"
				+"HL*3*2*22*0~NM1*IL*1*EXAMPLE*ROBIN****MI*1234~{3}SE*{4}*0001~GE*1*1~IEA*1*000000001~";
			long etransNumAnswer=Insert(EtransType.BenefitResponse271,string.Format(envelope,"HB","271","11","EB*1*IND*35~EB*C*IND*35***23*50~","11"),0);
			trialContext.Keys["request"]=Insert(EtransType.BenefitInquiry270,string.Format(envelope,"HS","270","13","EQ*35~","10"),etransNumAnswer);
		}

		private static void SetSendingOnly() {
			DataCore.NonQ("UPDATE forksetting SET SettingValue='1' WHERE SettingKey='"+ClaimsLegacySetting.KEY_SENDING_ONLY+"'");
			ForkSettings.GetTableFromCache(true);
		}

		private static void SetLegacyRow(bool isOn) {
			SetSender(isProgram:false);
			DataCore.NonQ("UPDATE forksetting SET SettingValue='"+(isOn ? "1" : "0")+"' WHERE SettingKey='"+ClaimsLegacySetting.KEY_LEGACY+"'");
			ForkSettings.GetTableFromCache(true);
		}
		#endregion Rows

		#region What a click does
		///<summary>As Clearinghouses saves it. Whether the API keeps the setting is given here: the program asks for that at the address of this computer, and the trial's sides have none.</summary>
		private static ClaimsLegacySaveResult SaveLegacy(bool isOn) {
			if(ClaimsLegacySetting.IsLegacyOn()==isOn && ForkSettings.GetCachedOrDefault(ClaimsLegacySetting.KEY_LEGACY,null)!=null) {
				return ClaimsLegacySaveResult.Unchanged;
			}
			ClaimsLegacySaveResult claimsLegacySaveResult=ClaimsLegacySetting.SaveLegacy(isOn,OpenPmsDentalBusiness.Api.ApiClaims.IsClaimsAreaServed(),OpenPmsDentalBusiness.Api.ApiClaims.GetOwner,
				OpenPmsDentalBusiness.Api.ApiClaims.SetOwner,x => ForkSettings.Save(new List<ForkSetting> { new ForkSetting { SettingKey=ClaimsLegacySetting.KEY_LEGACY,SettingValue=x ? "1" : "0" } },
					EnumPermType.Setup,ClaimsLegacySetting.LOG_PREFIX));
			ForkSettings.GetTableFromCache(true);
			if(claimsLegacySaveResult==ClaimsLegacySaveResult.SavedByApi) {
				Signalods.SetInvalid(InvalidType.Prefs);
			}
			return claimsLegacySaveResult;
		}

		private static void Track(TrialContext trialContext,string[] arrayKeys,long? trackingNum,string note,bool isNone=false) {
			List<Claim> listClaims=arrayKeys.Select(x => Claims.GetClaim(trialContext.Keys[x])).ToList();
			using FormClaimCustomTrackingUpdate formClaimCustomTrackingUpdate=trackingNum==null ? new FormClaimCustomTrackingUpdate(listClaims)
				: new FormClaimCustomTrackingUpdate(listClaims[0],ClaimTrackings.RefreshForClaim(ClaimTrackingType.StatusHistory,listClaims[0].ClaimNum).Find(x => x.ClaimTrackingNum==trackingNum));
			Show(trialContext,formClaimCustomTrackingUpdate,form => ChooseTracking(form,note,isNone));
			SayClaims(trialContext);
		}

		internal static void ChooseTracking(Form form,string note,bool isNone=false) {
			List<Def> listDefs=Defs.GetDefsForCategory(DefCat.ClaimCustomTracking,true);
			Get<OpenPmsDental.UI.ComboBox>(form,"comboCustomTracking").SetSelectedDefNum(isNone ? 0 : listDefs[Math.Min(1,listDefs.Count-1)].DefNum);
			Type(form,"textNotes",note);
		}

		private static void Assign(TrialContext trialContext,long trackingNum,long userNum) {
			List<ClaimTracking> listClaimTrackings=ClaimTrackings.Assign(new List<ODTuple<long,long>> { new ODTuple<long,long>(trackingNum,trialContext.Keys["claim"]) },userNum);
			trialContext.Say("Entries",listClaimTrackings.Count);
		}

		private static void Attach(TrialContext trialContext,Action<Claim> action) {
			Claim claim=Claims.GetClaim(trialContext.Keys["claim"]);
			ClaimAttachmentSave claimAttachmentSave=new ClaimAttachmentSave(claim);
			claim.Attachments??=new List<ClaimAttach>();
			action(claim);
			trialContext.Say("Saved",ClaimL.SaveAttachments(claimAttachmentSave));
		}

		private static void ZeroOut(TrialContext trialContext,string claim) {
			RpOutstandingIns.ZeroClaims(Claims.GetClaimsFromClaimNums(new List<long> { trialContext.Keys[claim] }));
			SayClaims(trialContext);
			CheckSumsUnasked(trialContext);
		}

		private static void Adjust(TrialContext trialContext,ClaimProc claimProc,bool isNew,string insUsed,string dedUsed,string close="butSave_Click") {
			using FormInsAdj formInsAdj=new FormInsAdj(claimProc);
			formInsAdj.IsNew=isNew;
			Show(trialContext,formInsAdj,form => {
				if(insUsed!="") {
					Type(form,"textInsUsed",insUsed);
					Type(form,"textDedUsed",dedUsed);
				}
			},close);
		}

		private static void NewPreAuth(TrialContext trialContext,string close) {
			long patNum=trialContext.Keys["patient"];
			On(trialContext,nameof(FormClaimEdit),form => { },close);
			trialContext.Say("Made",PreAuthL.CreatePreAuth(Patients.GetPat(patNum),Patients.GetFamily(patNum),new List<long> { trialContext.Keys["filling"],trialContext.Keys["crown"] },
				trialContext.Keys["plan"],trialContext.Keys["inssub"]));
			SayClaims(trialContext);
		}

		private static void EditProcedure(TrialContext trialContext,Action<Form> action,bool isEstimateSaved) {
			long patNum=trialContext.Keys["patient"];
			trialContext.Windows[nameof(FormInsPlanSelectFam)]=form => DoubleClick(form,"gridMain");
			On(trialContext,nameof(FormClaimProc),form => {
				if(!isEstimateSaved) {
					trialContext.Keys[GIVEN_UP_ROW]=Get<ClaimProc>(form,"_claimProc").ClaimProcNum;
				}
			},isEstimateSaved ? "butSave_Click" : "");
			using FormProcEdit formProcEdit=new FormProcEdit(Procedures.GetOneProc(trialContext.Keys["crown"],true),Patients.GetPat(patNum),Patients.GetFamily(patNum));
			Show(trialContext,formProcEdit,action);
			trialContext.Say("Estimates",ClaimProcs.RefreshForProc(trialContext.Keys["crown"]).Count);
		}

		private static void ShowEligibility(TrialContext trialContext,Action<Form> action,string close) {
			using FormEtrans270Edit formEtrans270Edit=new FormEtrans270Edit(trialContext.Keys["patplan"],trialContext.Keys["plan"],trialContext.Keys["inssub"],false,trialContext.Keys["patient"],false);
			formEtrans270Edit.EtransCur=Etranss.GetEtrans(trialContext.Keys["request"]);
			formEtrans270Edit.ListBenefits=Benefits.GetForPlanOrPatPlan(trialContext.Keys["plan"],trialContext.Keys["patplan"]);
			Show(trialContext,formEtrans270Edit,action,close);
		}
		#endregion What a click does
	}
}
