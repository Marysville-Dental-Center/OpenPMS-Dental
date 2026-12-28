// The table of cases for how much of an ERA claim's payment is not entered yet (docs/port-notes/B-ERA.md, "An ERA of which a part is entered"). The OpenPMS API gives the same amounts by the same
// table. Synthetic data only, no database.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;

namespace BERATests {
	[TestClass]
	public class EraAmountMissingTests {
		//N fits nothing. Procedures A and E are on the claim, B and X on the claim that was split off. G on the claim and H on the other one are alike: the line U has no number, and their code and fee.
		private static readonly Dictionary<string,(long ProcNum,string Code)> _dictProcs=new Dictionary<string,(long,string)> {
			{ "A",(1,"Z0001") },{ "E",(2,"Z0002") },{ "G",(3,"Z0009") },{ "B",(4,"Z0004") },{ "X",(5,"Z0005") },{ "H",(6,"Z0009") },{ "U",(0,"Z0009") },{ "F",(7,"Z0004") },{ "N",(0,"Z0099") },{ "total",(0,"") } };
		private const long LINK_THIS=10;
		private const long LINK_OTHER=20;

		///<summary>lines: what the ERA says, in the loops that are entered together; "claim -10" is an amount of the payer on the claim itself. rows: on the claim, on the one that was split off, or on
		///another claim of the patient but in an insurance payment with the ERA's number. linked: entered from this ERA claim. other: entered from another ERA, or from another loop of this one (the
		///reversal before a correction). typed: without a link. A line's ? is a paid amount that cannot be read; "clp" is the claim's, else the sum of what is there. missing ?: open, nobody knows how much.</summary>
		[TestMethod]
		//The usual course.
		[DataRow("entered in the window: the line for the split-off procedure has no row","A 40, B 48","claim A linked 40, split B waits","48")]
		[DataRow("then typed on the split-off claim","A 40, B 48","claim A linked 40, split B typed 48","0")]
		[DataRow("as a total payment there","A 40, B 48","claim A linked 40, split B waits, split total typed 48","0")]
		[DataRow("typed in the total row of the window","A 40, B 48","claim A linked 40, claim total linked 48, split B waits","0")]
		[DataRow("a part of it is typed","A 40, B 48","claim A linked 40, split B typed 20","28")]
		[DataRow("it fits a procedure on either claim","A 40, U 48","claim A linked 40, claim G waits, split H waits","48")]
		[DataRow("and was entered on this one","A 40, U 48","claim A linked 40, claim G typed 48, split H waits","0")]
		[DataRow("and was entered on the other one","A 40, U 48","claim A linked 40, claim G waits, split H typed 48","0")]
		[DataRow("and a part was entered on the other one","A 40, U 48","claim A linked 40, claim G waits, split H typed 30","18")]
		[DataRow("and a part was entered on the other one from this ERA","A 40, U 48","claim A linked 40, claim G waits, split H linked 30","18")]
		[DataRow("another line names the split-off procedure, so it is for the claim's","U 48, H 0","claim G linked 40, split H waits","0")]
		//1. Money entered on another claim that was not split off.
		[DataRow("1 on another claim, in a payment with another number","A 40, B 48","claim A linked 40, split B waits","48")]
		[DataRow("1 on another claim, in a payment with the ERA's number","A 40, B 48","claim A linked 40, split B waits, number F typed 48","0")]
		//2. The split-off claim is gone, or its procedure back on the claim. There it waits, and a waiting procedure keeps the ERA open by itself.
		[DataRow("2 the split-off claim was deleted","A 40, B 48","claim A linked 40","0")]
		[DataRow("2 the procedure is back on the claim","A 40, B 48","claim A linked 40, claim B waits","0")]
		//3. A payment that the practice returns.
		[DataRow("3 entered and given back","A 40, B 48","claim A linked 40, split B typed 48, split B typed -48","0")]
		[DataRow("3 given back and never entered","A 40, B 48","claim A linked 40, split B waits","48")]
		//4. Sums below 0.
		[DataRow("4 a reversal, half of it entered","reversal, A -40, B -48","claim A linked -40, split B typed 48","0")]
		[DataRow("4 a predetermination","predetermination, A 40, B 48","claim A linked 40, split B waits","0")]
		[DataRow("4 the loops say -52","A -100, B 48","claim A linked -100, split B waits","48")]
		[DataRow("4 the loops say -52, all entered","A -100, B 48","claim A linked -100, split B typed 48","0")]
		[DataRow("4 the loops say 0","A -48, B 48","claim A linked -48, split B waits","48")]
		[DataRow("4 the open line is below 0","A 40, B -12","claim A linked 40, split B waits","0")]
		//5. A detached loop is not among those entered together, so its lines are not here.
		[DataRow("5 the loop of the split-off procedure is detached","A 40","claim A linked 40, split B waits","0")]
		//6. Staff entered another amount for another line, or left out the payer's amount on the claim itself.
		[DataRow("6 another line lowered, the open one entered","A 40, B 48","claim A linked 35, split B typed 48","0")]
		[DataRow("6 another line lowered, the open one not entered","A 40, B 48","claim A linked 35, split B waits","48")]
		[DataRow("6 only another line lowered","A 40, E 48","claim A linked 35, claim E linked 48, split B waits","0")]
		[DataRow("6 the payer kept 10 on the claim","A 40, B 48, claim -10","claim A linked 40, claim total linked -10, split B waits","48")]
		[DataRow("6 the payer kept 10 on the claim, left out","A 40, B 48, claim -10","claim A linked 40, split B typed 48","0")]
		[DataRow("6 the payer added 5 on the claim, left out","A 40, B 48, claim 5","claim A linked 40, split B typed 48","0")]
		//7. A reversal and a correction in one ERA: the original 88 was paid by another ERA or typed. The reversal's rows are linked to its own loop.
		[DataRow("7 both entered, original from an ERA","A 40, B 48","claim A other 88, claim A other -88, claim A linked 40, split B waits","48")]
		[DataRow("7 both entered, original typed","A 40, B 48","claim A typed 88, claim A other -88, claim A linked 40, split B waits","48")]
		[DataRow("7 both entered, original typed, and the open one","A 40, B 48","claim A typed 88, claim A other -88, claim A linked 40, split B typed 48","0")]
		[DataRow("7 the reversal is not entered, original from an ERA","A 40, B 48","claim A other 88, claim A linked 40, split B waits","48")]
		//The old typed payment counts until the reversal is entered. The reversal's own loop keeps the ERA open so long.
		[DataRow("7 the reversal is not entered, original typed","A 40, B 48","claim A typed 88, claim A linked 40, split B waits","0")]
		//8. Whose rows count.
		[DataRow("8 typed there for another procedure","A 40, B 48","claim A linked 40, split B waits, split X typed 48","48")]
		[DataRow("8 entered there from another ERA","A 40, B 48","claim A linked 40, split B other 48","48")]
		[DataRow("8 only a deductible is open","A 40, B 0","claim A linked 40, split B waits","0")]
		[DataRow("8 nothing was entered from the ERA: the rule for typed payments decides","A 40, B 48","claim A typed 40, split B waits","0")]
		//9. A paid amount of a line cannot be read, the claim's can: it is worth what the other lines leave of that.
		[DataRow("9 not entered","A 40, B ?, clp 88","claim A linked 40, split B waits","48")]
		[DataRow("9 entered","A 40, B ?, clp 88","claim A linked 40, split B typed 48","0")]
		[DataRow("9 another line lowered, all entered","A 40, B ?, clp 88","claim A linked 35, split B typed 48","0")]
		[DataRow("9 another line lowered, not entered","A 40, B ?, clp 88","claim A linked 35, split B waits","48")]
		[DataRow("9 on the claim itself, entered with another amount","A 40, E ?, clp 88","claim A linked 40, claim E linked 45","0")]
		[DataRow("9 one on the claim and one split off","A 40, E ?, B ?, clp 100","claim A linked 40, claim E linked 20, split B waits","40")]
		[DataRow("9 worth 0","A 40, B ?, clp 40","claim A linked 40, split B waits","0")]
		[DataRow("9 the claim has less than the other lines","A 40, B ?, clp 30","claim A linked 30, split B waits","0")]
		//10. The claim's cannot be read either: open until staff entered something for each such line, 0 too.
		[DataRow("10 not entered","A 40, B ?, clp ?","claim A linked 40, split B waits","?")]
		[DataRow("10 entered with 0","A 40, B ?, clp ?","claim A linked 40, split B typed 0","0")]
		[DataRow("10 entered from the ERA","A 40, B ?, clp ?","claim A linked 40, split B linked 48","0")]
		[DataRow("10 entered there from another ERA","A 40, B ?, clp ?","claim A linked 40, split B other 48","?")]
		//The payment window makes a total row of 0.00 for a deductible or a write-off alone, or staff empty it. That says nothing of the line.
		[DataRow("10 a total row on the claim","A 40, B ?, clp ?","claim A linked 40, claim total linked 0, split B waits","?")]
		[DataRow("10 a total row on the claim, typed with 0","A 40, B ?, clp ?","claim A linked 40, claim total typed 0, split B waits","?")]
		[DataRow("10 a total row on the claim, below 0","A 40, B ?, clp ?","claim A linked 40, claim total linked -40, split B waits","?")]
		[DataRow("10 a total row on the claim, with money","A 40, B ?, clp ?","claim A linked 40, claim total linked 48, split B waits","0")]
		[DataRow("10 a total row on the split-off claim, with 0","A 40, B ?, clp ?","claim A linked 40, split B waits, split total typed 0","0")]
		[DataRow("10 a total row on the split-off claim, below 0","A 40, B ?, clp ?","claim A linked 40, split B waits, split total typed -5","0")]
		[DataRow("10 the procedure on the claim waits, a total row with 0","A 40, E ?, clp ?","claim A linked 40, claim E waits, claim total linked 0","?")]
		[DataRow("10 a total row on the split-off claim","A 40, B ?, clp ?","claim A linked 40, split B waits, split total typed 48","0")]
		[DataRow("10 the procedure on the claim waits","A 40, E ?, clp ?","claim A linked 40, claim E waits","?")]
		[DataRow("10 the procedure on the claim, entered with 0","A 40, E ?, clp ?","claim A linked 40, claim E linked 0","0")]
		[DataRow("10 what its row has is not for another line","A 40, E ?, B 20, clp ?","claim A linked 40, claim E linked 70, split B waits","20")]
		[DataRow("10 also beside a total row","A 40, E ?, B 20, clp ?","claim A linked 40, claim E linked 70, claim total linked 0, split B waits","20")]
		[DataRow("10 a total row is for the others too","A 40, E ?, B 20, clp ?","claim A linked 40, claim E waits, claim total linked 20, split B waits","0")]
		[DataRow("10 two alike without numbers, one entered","A 40, U ?, U ?, clp ?","claim A linked 40, claim G typed 10, split H waits","?")]
		[DataRow("10 two alike without numbers, both entered","A 40, U ?, U ?, clp ?","claim A linked 40, claim G typed 10, split H typed 0","0")]
		[DataRow("10 two alike, the one that can be read has the row","U 48, U ?, clp ?","claim G linked 48, split H waits","?")]
		[DataRow("10 it fits no procedure","A 40, N ?, clp ?","claim A linked 40","?")]
		[DataRow("10 it fits no procedure, entered on one that no other line is for","A 40, N ?, clp ?","claim A linked 40, claim E linked 5","0")]
		[DataRow("10 it fits no procedure, a total row","A 40, N ?, clp ?","claim A linked 40, claim total linked 5","0")]
		[DataRow("10 it fits no procedure, a total row with 0","A 40, N ?, clp ?","claim A linked 40, claim total linked 0","?")]
		[DataRow("10 a claim without lines, entered","clp ?","claim A linked 0","0")]
		[DataRow("10 a claim without lines, a total row with 0","clp ?","claim A waits, claim total linked 0","0")]
		[DataRow("10 only the claim's cannot be read","A 40, B 48, clp ?","claim A linked 40, split B waits","48")]
		public void AmountMissing(string name,string lines,string rows,string missing) {
			long claimProcNum=100;
			EraRowsSplitOff eraRowsSplitOff=new EraRowsSplitOff();
			List<Hx835_ShortClaimProc> listRowsOfCheckNum=new List<Hx835_ShortClaimProc>();
			EraAmountRows eraAmountRows=new EraAmountRows { ListAttachNumsThis={ LINK_THIS },ListAttachNumsOther={ LINK_OTHER },FuncGetRowsSplitOff=() => eraRowsSplitOff,FuncGetRowsOfCheckNum=() => listRowsOfCheckNum };
			foreach(string[] arrayParts in rows.Split(new[] { ", " },StringSplitOptions.None).Select(x => x.Split(' '))) {
				(long procNum,string code)=_dictProcs[arrayParts[1]];
				bool isWaiting=arrayParts[2]=="waits";
				Hx835_ShortClaimProc row=new Hx835_ShortClaimProc { ClaimProcNum=claimProcNum++,ProcNum=procNum,CodeSent=code,FeeBilled=60,
					Status=isWaiting ? ClaimProcStatus.NotReceived : ClaimProcStatus.Received,InsPayAmt=isWaiting ? 0 : double.Parse(arrayParts[3],CultureInfo.InvariantCulture),
					Etrans835AttachNum=arrayParts[2]=="linked" ? LINK_THIS : arrayParts[2]=="other" ? LINK_OTHER : 0 };
				(arrayParts[0]=="claim" ? eraAmountRows.ListClaim : arrayParts[0]=="split" ? eraRowsSplitOff.ListNamed : listRowsOfCheckNum).Add(row);
			}
			eraRowsSplitOff.ListAlike=eraRowsSplitOff.ListNamed;
			Hx835_Claim hx835_Claim=new Hx835_Claim { ListProcs=new List<Hx835_Proc>() };
			foreach(string line in lines.Split(new[] { ", " },StringSplitOptions.None)) {
				hx835_Claim.IsReversal|=line=="reversal";
				hx835_Claim.IsPreauth|=line=="predetermination";
				if(!line.Contains(" ")) {
					continue;
				}
				string amount=line.Split(' ')[1];
				string notRead=amount=="?" ? "4O.00" : "";
				decimal paid=notRead=="" ? decimal.Parse(amount,CultureInfo.InvariantCulture) : 0;
				if(line.StartsWith("clp",StringComparison.Ordinal)) {
					hx835_Claim.InsPaid=paid;
					hx835_Claim.InsPaidNotRead=notRead;
					continue;
				}
				hx835_Claim.InsPaid+=paid;
				if(_dictProcs.TryGetValue(line.Split(' ')[0],out (long ProcNum,string Code) proc)) {
					hx835_Claim.ListProcs.Add(EraObjects.EraProc(proc.Code,60,paid,proc.ProcNum));
					hx835_Claim.ListProcs.Last().InsPaidNotRead=notRead;
				}
			}
			EraMissing eraMissing=EraAmountMissing.Get(new List<Hx835_Claim> { hx835_Claim },eraAmountRows);
			Assert.AreEqual(missing,eraMissing.IsNotRead ? "?" : eraMissing.Amount.ToString("0.##",CultureInfo.InvariantCulture),name);
			Assert.AreEqual(missing!="0",eraMissing.IsOpen,name);
		}

		///<summary>The payer split the claim over two loops, which are entered together and have the link of either.</summary>
		[TestMethod]
		public void TwoLoops_AreAddedUp() {
			Hx835_Claim[] arrayLoops=new[] { ("A",40m),("B",48m) }.Select(x => new Hx835_Claim { InsPaid=x.Item2,
				ListProcs=new List<Hx835_Proc> { EraObjects.EraProc(_dictProcs[x.Item1].Code,60,x.Item2,_dictProcs[x.Item1].ProcNum) } }).ToArray();
			EraAmountRows eraAmountRows=new EraAmountRows { ListAttachNumsThis={ LINK_THIS,LINK_THIS+1 },
				ListClaim={ new Hx835_ShortClaimProc { ClaimProcNum=1,ProcNum=1,Status=ClaimProcStatus.Received,InsPayAmt=40,Etrans835AttachNum=LINK_THIS+1 } },
				FuncGetRowsSplitOff=() => new EraRowsSplitOff { ListNamed={ new Hx835_ShortClaimProc { ClaimProcNum=2,ProcNum=4,CodeSent="Z0004",Status=ClaimProcStatus.NotReceived } } } };
			Assert.AreEqual(48m,EraAmountMissing.Get(arrayLoops.ToList(),eraAmountRows).Amount);
		}

		///<summary>What costs a read is asked only when the claim's own rows do not have the payment.</summary>
		[TestMethod]
		public void NothingIsAsked_WhenTheClaimHasThePayment() {
			Hx835_Claim hx835_Claim=new Hx835_Claim { InsPaid=40,ListProcs=new List<Hx835_Proc> { EraObjects.EraProc("Z0001",60,40,1) } };
			EraAmountRows eraAmountRows=new EraAmountRows { ListAttachNumsThis={ LINK_THIS },FuncGetRowsSplitOff=() => throw new InvalidOperationException(),
				FuncGetRowsOfCheckNum=() => throw new InvalidOperationException(),
				ListClaim={ new Hx835_ShortClaimProc { ClaimProcNum=1,ProcNum=1,Status=ClaimProcStatus.Received,InsPayAmt=40,Etrans835AttachNum=LINK_THIS } } };
			Assert.AreEqual(0m,EraAmountMissing.Get(new List<Hx835_Claim> { hx835_Claim },eraAmountRows).Amount);
		}
	}
}
