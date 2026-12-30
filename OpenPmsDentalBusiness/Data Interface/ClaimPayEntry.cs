// FB-2a.4 (docs/specs/fb2-chart-notes-and-claims.md, sections 4.2 and 8): By Procedure's payment logic, taken out of FormClaimPayTotal so Edit
// Claim's in-place entry (FB-2a.5) runs the same rules. Message boxes stay in the windows: the checks return their text.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using CodeBase;

namespace OpenPmsDentalBusiness {
	///<summary>What the user typed in one row of a claim payment grid, as text, before it is applied to its claim procedure.</summary>
	public class ClaimPayEntryRow {
		public string Deduct="";
		///<summary>Blank means no allowed override (-1).</summary>
		public string Allowed="";
		public string InsPay="";
		public string WriteOff="";
		public string Remarks="";
		///<summary>The pay tracking definition, 0 for none. Null when the column is not shown, or shows one that was hidden since: the claim procedure keeps its value.</summary>
		public long? PayTrackingDefNum;

		///<summary>The row as the claim procedure holds it now, in the grid's 0.00 form.</summary>
		public static ClaimPayEntryRow FromClaimProc(ClaimProc claimProc,bool isPayTrackingShown) {
			return new ClaimPayEntryRow {
				Deduct=claimProc.DedApplied.ToStringNetFx("F"),
				Allowed=claimProc.AllowedOverride==-1 ? "" : claimProc.AllowedOverride.ToStringNetFx("F"),
				InsPay=claimProc.InsPayAmt.ToStringNetFx("F"),
				WriteOff=claimProc.WriteOff.ToStringNetFx("F"),
				Remarks=claimProc.Remarks??"",
				PayTrackingDefNum=isPayTrackingShown ? claimProc.ClaimPaymentTracking : (long?)null,
			};
		}
	}

	///<summary>Edit Claim's typed cells (FB-2a.5).</summary>
	public enum ClaimPayCell {
		Deduct,
		Allowed,
		InsPay,
		WriteOff,
		PayTracking,
		Remarks,
	}

	///<summary>What GetCellRefusal needs to know about the claim and the user; the window fills it from Security.</summary>
	public class ClaimPayCellRights {
		public string ClaimType="";
		public string ClaimStatus="";
		///<summary>ClaimSentEdit at the date sent, for a sent or received claim; true otherwise.</summary>
		public bool CanEditSentClaim=true;
		///<summary>InsPayCreate.</summary>
		public bool CanCreatePayment;
		///<summary>InsWriteOffEdit at the earliest completion date of the claim's procedures.</summary>
		public bool CanEditWriteOff;
		///<summary>ClaimProcReceivedEdit at the row's DateEntry.</summary>
		public Func<ClaimProc,bool> FuncCanEditReceived=x => false;
		///<summary>InsPayEdit at the row's DateCP.</summary>
		public Func<ClaimProc,bool> FuncCanEditPayment=x => false;
		///<summary>An ortho auto procedure with consolidated ortho payments.</summary>
		public Func<ClaimProc,bool> FuncIsOrthoAutoConsolidated=x => false;
	}

	///<summary>The totals under a claim payment grid.</summary>
	public class ClaimPayEntryTotals {
		public double ClaimFee;
		public double LabFees;
		public double DedApplied;
		public double Allowed;
		public double InsPayAmt;
		public double WriteOff;
		public double ProcFeeTotal;
		public double PatResp => ProcFeeTotal-WriteOff-InsPayAmt;
	}

	///<summary>By Procedure's rules for the claim procedures of one payment: the checks on the typed values, applying them, Pat Resp and the totals,
	///Deductible, Write Off Unpaid and the save sequence. Used by FormClaimPayTotal and by Edit Claim.</summary>
	public static class ClaimPayEntry {
		private const string _lanSource="FormClaimPayTotal";

		#region Rules (no database)
		///<summary>The procedure fee Pat Resp counts for a row: none for a supplemental payment.</summary>
		public static double GetProcFeeForPatResp(ClaimProc claimProc,List<Procedure> listProcedures) {
			if(claimProc.Status==ClaimProcStatus.Supplemental) {
				return 0;
			}
			return Procedures.GetProcFromList(listProcedures,claimProc.ProcNum).ProcFeeTotal;
		}

		///<summary>Pat Resp of one row with the typed Ins Pay and Write-off (invalid text counts as 0, as the grid did).</summary>
		public static double GetPatResp(ClaimProc claimProc,ClaimPayEntryRow row,List<Procedure> listProcedures) {
			return GetProcFeeForPatResp(claimProc,listProcedures)-PIn.Double(row.InsPay)-PIn.Double(row.WriteOff);
		}

		///<summary>The totals of the rows as typed. labFeesForRow gives each row's lab fees in Canada (null elsewhere).</summary>
		public static ClaimPayEntryTotals GetTotals(IList<ClaimProc> listClaimProcs,IList<ClaimPayEntryRow> listRows,List<Procedure> listProcedures,
			Func<int,double>? funcLabFeesForRow)
		{
			ClaimPayEntryTotals totals=new ClaimPayEntryTotals();
			for(int i=0;i<listClaimProcs.Count;i++) {
				totals.ClaimFee+=listClaimProcs[i].FeeBilled;
				if(funcLabFeesForRow!=null) {
					totals.LabFees+=funcLabFeesForRow(i);
				}
				totals.DedApplied+=PIn.Double(listRows[i].Deduct);
				totals.Allowed+=PIn.Double(listRows[i].Allowed);
				totals.InsPayAmt+=PIn.Double(listRows[i].InsPay);
				totals.WriteOff+=PIn.Double(listRows[i].WriteOff);
				totals.ProcFeeTotal+=GetProcFeeForPatResp(listClaimProcs[i],listProcedures);
			}
			return totals;
		}

		///<summary>True when each non-blank amount of the row reads as a number in the current culture (By Procedure's "0.00 form").</summary>
		public static bool AreNumbersValid(ClaimPayEntryRow row) {
			foreach(string text in new[] { row.Deduct,row.Allowed,row.InsPay,row.WriteOff }) {
				if(text!="" && !double.TryParse(text,out _)) {
					return false;
				}
			}
			return true;
		}

		///<summary>By Procedure's checks on the typed rows, in its order: numbers, a negative write-off only on a supplemental payment, and never so
		///the procedure's total write-off on the claim goes below zero. funcOtherWriteOffTotal gives, for a row index, the write-off already received
		///on the claim for its procedure outside these rows (ClaimProcs.GetClaimWriteOffTotal). Returns the message to show, or "" when valid.</summary>
		public static string GetRowsError(IList<ClaimProc> listClaimProcs,IList<ClaimPayEntryRow> listRows,Func<int,double> funcOtherWriteOffTotal) {
			ClaimPayEntryRow rowTooLong=listRows.FirstOrDefault(x => !ColumnWidths.Get<ClaimProc>(nameof(ClaimProc.Remarks)).Fits(x.Remarks));
			if(rowTooLong!=null) {
				return TextFit.GetTooLongText(Lans.g("TableClaimProc","Remarks"),rowTooLong.Remarks,ColumnWidths.Get<ClaimProc>(nameof(ClaimProc.Remarks)));
			}
			for(int i=0;i<listRows.Count;i++) {
				if(!AreNumbersValid(listRows[i])) {
					return Lans.g(_lanSource,"Invalid number.  It needs to be in 0.00 form.");
				}
				if(listRows[i].WriteOff=="") {
					continue;
				}
				double writeOff=Convert.ToDouble(listRows[i].WriteOff);
				if(writeOff<0 && listClaimProcs[i].Status!=ClaimProcStatus.Supplemental) {
					return Lans.g(_lanSource,"Only supplemental payments can have a negative write-off.");
				}
				double claimWriteOffTotal=funcOtherWriteOffTotal(i);
				if(claimWriteOffTotal+writeOff<0) {
					return Lans.g(_lanSource,"The current write-off value for supplemental payment")+" "+(i+1).ToString()+" "
						+Lans.g(_lanSource,"will cause the procedure's total write-off to be negative.  Please change it to be at least")+" "
						+(writeOff-(claimWriteOffTotal+writeOff)).ToStringNetFx()+" "+Lans.g(_lanSource,"to continue.");
				}
			}
			return "";
		}

		///<summary>The claim procedures with the typed Ins Pay and Write-off, as copies (the overpayment check, ClaimL.AreCreditsGreaterThanProcFee).
		///</summary>
		public static List<ClaimProc> GetHypothetical(IList<ClaimProc> listClaimProcs,IList<ClaimPayEntryRow> listRows) {
			List<ClaimProc> listHypothetical=new List<ClaimProc>();
			for(int i=0;i<listClaimProcs.Count;i++) {
				ClaimProc claimProc=listClaimProcs[i].Copy();
				claimProc.InsPayAmt=PIn.Double(listRows[i].InsPay);
				claimProc.WriteOff=PIn.Double(listRows[i].WriteOff);
				listHypothetical.Add(claimProc);
			}
			return listHypothetical;
		}

		///<summary>Writes the typed values into the claim procedures (in memory).</summary>
		public static void ApplyRows(IList<ClaimProc> listClaimProcs,IList<ClaimPayEntryRow> listRows) {
			for(int i=0;i<listClaimProcs.Count;i++) {
				ClaimPayEntryRow row=listRows[i];
				listClaimProcs[i].DedApplied=PIn.Double(row.Deduct);
				listClaimProcs[i].AllowedOverride=row.Allowed=="" ? -1 : PIn.Double(row.Allowed);
				listClaimProcs[i].InsPayAmt=PIn.Double(row.InsPay);
				listClaimProcs[i].WriteOff=PIn.Double(row.WriteOff);
				if(row.PayTrackingDefNum.HasValue) {
					listClaimProcs[i].ClaimPaymentTracking=row.PayTrackingDefNum.Value;
				}
				listClaimProcs[i].Remarks=row.Remarks;
			}
		}

		///<summary>Deductible: moves every row's deductible onto the row at indexTarget, adjusting the estimates and payments as By Procedure does.
		///False, changing nothing, when there is no deductible to move.</summary>
		public static bool MoveDeductible(IList<ClaimProc> listClaimProcs,int indexTarget) {
			if(!listClaimProcs.Any(x => x.DedApplied>0)) {
				return false;
			}
			double dedAmt=0;
			for(int i=0;i<listClaimProcs.Count;i++) {
				if(listClaimProcs[i].DedApplied>0) {
					dedAmt+=listClaimProcs[i].DedApplied;
					listClaimProcs[i].InsPayEst+=listClaimProcs[i].DedApplied;
					listClaimProcs[i].InsPayAmt+=listClaimProcs[i].DedApplied;
					listClaimProcs[i].DedApplied=0;
				}
			}
			listClaimProcs[indexTarget].DedApplied=dedAmt;
			listClaimProcs[indexTarget].InsPayEst-=dedAmt;
			listClaimProcs[indexTarget].InsPayAmt-=dedAmt;
			return true;
		}

		///<summary>Write Off Unpaid: each row's write-off becomes its procedure's fee less its deductible and payment (as By Procedure, which also
		///lets it go negative). Rows of Canadian lab procedures (listProceduresLabs) are skipped: their write-off is the lab payment's.</summary>
		public static void WriteOffUnpaid(IList<ClaimProc> listClaimProcs,List<Procedure> listProcedures,List<Procedure> listProceduresLabs) {
			for(int i=0;i<listClaimProcs.Count;i++) {
				if(listProceduresLabs.Any(x => x.ProcNum==listClaimProcs[i].ProcNum)) {
					continue;
				}
				listClaimProcs[i].WriteOff=Procedures.GetProcFromList(listProcedures,listClaimProcs[i].ProcNum).ProcFeeTotal
					-listClaimProcs[i].DedApplied
					-listClaimProcs[i].InsPayAmt;
			}
		}

		///<summary>Canada, Write Off Unpaid with labs: the total payment row that pays and writes off the labs, capping each procedure's payment at its
		///billed fee (the excess goes to the labs). Changes the procedures' InsPayAmt; returns null when there is nothing for the labs.</summary>
		public static ClaimProc? GetLabsTotalPayment(IList<ClaimProc> listClaimProcs,Claim claim,List<Procedure> listProceduresLabs,DateTime dateTimeNow) {
			ClaimProc claimProcTotalLabs=new ClaimProc();
			claimProcTotalLabs.ClaimNum=claim.ClaimNum;
			claimProcTotalLabs.PatNum=claim.PatNum;
			claimProcTotalLabs.ProvNum=claim.ProvTreat;
			claimProcTotalLabs.Status=ClaimProcStatus.Received;
			claimProcTotalLabs.PlanNum=claim.PlanNum;
			claimProcTotalLabs.InsSubNum=claim.InsSubNum;
			claimProcTotalLabs.DateCP=dateTimeNow.Date;
			claimProcTotalLabs.ProcDate=claim.DateService;
			claimProcTotalLabs.DateEntry=dateTimeNow;
			claimProcTotalLabs.ClinicNum=claim.ClinicNum;
			claimProcTotalLabs.WriteOff=0;
			claimProcTotalLabs.InsPayAmt=0;
			for(int i=0;i<listClaimProcs.Count;i++) {
				ClaimProc claimProc=listClaimProcs[i];
				double claimProcOverpayment=0;
				if(claimProc.InsPayAmt>claimProc.FeeBilled) {
					claimProcOverpayment=claimProc.InsPayAmt-claimProc.FeeBilled;
					claimProc.InsPayAmt=claimProc.FeeBilled;
				}
				List<Procedure> listProceduresLabsCur=listProceduresLabs.FindAll(x => x.ProcNumLab==claimProc.ProcNum);
				double procLabTotal=0;
				double procLabInsPaidAmt=0;
				for(int j=0;j<listProceduresLabsCur.Count;j++) {
					ClaimProc claimProcLab=listClaimProcs.First(x => x.ProcNum==listProceduresLabsCur[j].ProcNum);
					procLabInsPaidAmt+=claimProcLab.InsPayAmt;
					procLabTotal+=listProceduresLabs[j].ProcFeeTotal;//as By Procedure has it (the list of all labs, by the same index)
				}
				if(claimProcOverpayment>procLabTotal) {
					claimProcOverpayment=procLabTotal-procLabInsPaidAmt;
				}
				claimProcTotalLabs.InsPayAmt+=claimProcOverpayment;
				claimProcTotalLabs.WriteOff+=procLabTotal-(claimProcOverpayment+procLabInsPaidAmt);
			}
			claimProcTotalLabs.InsPayAmt=Math.Max(0,claimProcTotalLabs.InsPayAmt);
			claimProcTotalLabs.WriteOff=Math.Max(0,claimProcTotalLabs.WriteOff);
			if(claimProcTotalLabs.InsPayAmt>0 || claimProcTotalLabs.WriteOff>0) {
				return claimProcTotalLabs;
			}
			return null;
		}
		#region Edit Claim in place (FB-2a.5, section 4.2)
		///<summary>Edit Claim's typed cells: which of a row's cells may be typed into, and why not. "" when it may.</summary>
		public static string GetCellRefusal(ClaimProc claimProc,ClaimPayCell cell,ClaimPayCellRights rights) {
			if(rights.ClaimType=="PreAuth") {
				return Lans.g(_lanSource,"Preauthorization estimates are entered with By Procedure.");
			}
			if(rights.ClaimType=="Cap") {
				return Lans.g(_lanSource,"Capitation claims are paid with As Total.");
			}
			if(rights.ClaimStatus=="I") {
				return Lans.g(_lanSource,"Cannot receive a claim with a status of 'Hold for In Process'.");
			}
			if(!rights.CanEditSentClaim) {
				return Lans.g(_lanSource,"Editing a sent claim needs the Claim Sent Edit permission.");
			}
			if(claimProc.ProcNum==0) {
				return Lans.g(_lanSource,"A total payment is changed by double-clicking its row.");
			}
			if(rights.FuncIsOrthoAutoConsolidated(claimProc)) {
				return Lans.g(_lanSource,"Payments for this ortho procedure are made on the claim with the original banding procedure.");
			}
			if(claimProc.ClaimPaymentNum!=0) {
				if(cell!=ClaimPayCell.Remarks && cell!=ClaimPayCell.PayTracking) {
					return Lans.g(_lanSource,"This payment is on an insurance check: double-click the row to change it.");
				}
				if(!rights.FuncCanEditPayment(claimProc)) {
					return Lans.g(_lanSource,"Changing an entered payment needs the Insurance Payment Edit permission for its date.");
				}
				return "";
			}
			if(claimProc.Status==ClaimProcStatus.NotReceived) {
				if(!rights.CanCreatePayment) {
					return Lans.g(_lanSource,"Entering a payment needs the Insurance Payment Create permission.");
				}
			}
			else if(claimProc.Status==ClaimProcStatus.Received || claimProc.Status==ClaimProcStatus.Supplemental) {
				if(!rights.FuncCanEditReceived(claimProc) || !rights.FuncCanEditPayment(claimProc)) {
					return Lans.g(_lanSource,"Changing a received payment needs the Claim Procedure Received Edit and Insurance Payment Edit permissions for its dates.");
				}
			}
			else {
				return Lans.g(_lanSource,"This row cannot take a payment.");
			}
			if(cell==ClaimPayCell.WriteOff && !rights.CanEditWriteOff) {
				return Lans.g(_lanSource,"Changing a write-off needs the Insurance Write-off Edit permission.");
			}
			return "";
		}

		///<summary>The rows By Procedure takes with nothing highlighted: the claim's not-received procedure rows, pending supplementals and ortho auto
		///rows with consolidated payments excepted.</summary>
		public static bool IsStagedWithFirstEdit(ClaimProc claimProc,Func<ClaimProc,bool> funcIsOrthoAutoConsolidated) {
			return claimProc.Status==ClaimProcStatus.NotReceived && claimProc.ProcNum>0 && !claimProc.IsOverpay && claimProc.ClaimPaymentNum==0
				&& !funcIsOrthoAutoConsolidated(claimProc);
		}

		///<summary>By Procedure's starting values for a row it receives: Received, entered now, paid today, Ins Pay the estimate, no payment plan yet.
		///</summary>
		public static void SetStartingValues(ClaimProc claimProc,DateTime dateTimeNow) {
			claimProc.Status=ClaimProcStatus.Received;
			claimProc.DateEntry=dateTimeNow;
			claimProc.InsPayAmt=claimProc.InsPayEst;
			claimProc.PayPlanNum=0;
			claimProc.DateCP=dateTimeNow.Date;
		}

		///<summary>Writes one typed cell into a staged claim procedure. Invalid number text is kept out (the row keeps its value) and reported by
		///GetRowsError at Save.</summary>
		public static void ApplyCell(ClaimProc claimProc,ClaimPayCell cell,string text,long payTrackingDefNum=0) {
			switch(cell) {
				case ClaimPayCell.Deduct:
					claimProc.DedApplied=PIn.Double(text);
					break;
				case ClaimPayCell.Allowed:
					claimProc.AllowedOverride=text=="" ? -1 : PIn.Double(text);
					break;
				case ClaimPayCell.InsPay:
					claimProc.InsPayAmt=PIn.Double(text);
					break;
				case ClaimPayCell.WriteOff:
					claimProc.WriteOff=PIn.Double(text);
					break;
				case ClaimPayCell.PayTracking:
					claimProc.ClaimPaymentTracking=payTrackingDefNum;
					break;
				case ClaimPayCell.Remarks:
					claimProc.Remarks=text;
					break;
			}
		}

		///<summary>The claim procedures whose payment fields differ from what was loaded (the corrections and the staged rows to write).</summary>
		public static bool IsPaymentChanged(ClaimProc claimProc,ClaimProc claimProcOld) {
			return claimProc.Status!=claimProcOld.Status
				|| claimProc.DedApplied!=claimProcOld.DedApplied
				|| claimProc.AllowedOverride!=claimProcOld.AllowedOverride
				|| claimProc.InsPayAmt!=claimProcOld.InsPayAmt
				|| claimProc.WriteOff!=claimProcOld.WriteOff
				|| claimProc.ClaimPaymentTracking!=claimProcOld.ClaimPaymentTracking
				|| (claimProc.Remarks??"")!=(claimProcOld.Remarks??"");
		}
		#endregion Edit Claim in place

		#endregion Rules (no database)

		#region With the database
		///<summary>The write-off already received on the claim for the row's procedure, outside the rows being edited.</summary>
		public static double GetOtherWriteOffTotal(IList<ClaimProc> listClaimProcs,int index) {
			return ClaimProcs.GetClaimWriteOffTotal(listClaimProcs[0].ClaimNum,listClaimProcs[index].ProcNum,listClaimProcs.ToList());
		}

		///<summary>GetRowsError with GetOtherWriteOffTotal. Through the OpenPMS API the claim's rows are read once for all, when the first write-off asks. Throws ApiException when they can't be read.</summary>
		public static string GetRowsError(IList<ClaimProc> listClaimProcs,IList<ClaimPayEntryRow> listRows) {
			if(!Api.ClaimsArea.ClaimProcRows.IsOn()) {
				return GetRowsError(listClaimProcs,listRows,i => GetOtherWriteOffTotal(listClaimProcs,i));
			}
			List<ClaimProc>? listClaimProcsOfClaim=null;
			return GetRowsError(listClaimProcs,listRows,i => {
				listClaimProcsOfClaim??=Api.ClaimsArea.ClaimProcRows.GetOfClaims(new[] { listClaimProcs[0].ClaimNum });
				return ClaimProcs.SumWriteOffs(listClaimProcsOfClaim,listClaimProcs[i].ProcNum,listClaimProcs.ToList());
			});
		}

		///<summary>Whether the row's allowed amount goes into the plan's allowed fee schedule: one of a procedure, that somebody typed or an ERA told. Not that of a transfer (a total payment spread over
		///the procedures: its 0.00 is nobody's amount) nor one below 0 (an ERA takes a payment back). -1 is none.</summary>
		public static bool IsAllowedFeeToSave(ClaimProc claimProc) {
			return claimProc.ProcNum!=0 && !claimProc.IsTransfer && claimProc.AllowedOverride>=0;
		}

		///<summary>By Procedure's Save, after the checks and before the caller writes the claim procedures: allowed fees saved to the plan's allowed
		///fee schedule (not with Blue Book; actionSaveAllowedFees is the window's FeeL.SaveAllowedFeesFromClaimPayment, which asks first), the claim
		///snapshot, the claim tracking "received" entry and one audit entry per changed payment or write-off.</summary>
		public static void SaveSideEffects(IList<ClaimProc> listClaimProcs,List<ClaimProc> listClaimProcsOld,BlueBookEstimateData blueBookEstimateData,
			Action<List<ClaimProc>> actionSaveAllowedFees,bool isCalledFromClaimEdit,long userNum)
		{
			if(!blueBookEstimateData.IsValidForEstimate(listClaimProcs[0],false)) {
				actionSaveAllowedFees(listClaimProcs.ToList());
			}
			if(PrefC.GetBool(PrefName.ClaimSnapshotEnabled)) {
				Claim claim=Claims.GetClaim(listClaimProcsOld[0].ClaimNum);
				if(claim.ClaimType!="PreAuth") {
					ClaimSnapshots.CreateClaimSnapshot(listClaimProcsOld,ClaimSnapshotTrigger.InsPayment,claim.ClaimType);
				}
			}
			ClaimTrackings.InsertClaimProcReceived(listClaimProcs[0].ClaimNum,userNum);
			for(int i=0;i<listClaimProcs.Count;i++) {
				ClaimProc? claimProcOld=listClaimProcsOld.FirstOrDefault(x => x.ProcNum==listClaimProcs[i].ProcNum);
				ClaimProcs.CreateAuditTrailEntryForClaimProcPayment(listClaimProcs[i],claimProcOld,isCalledFromClaimEdit);
			}
		}
		#endregion With the database
	}
}
