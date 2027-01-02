// Paid amounts of an ERA that cannot be read (docs/port-notes/B-ERA.md, "A paid amount that can't be read"): when the ERA is entered, and what the payment window begins with. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Collections.Generic;
using System.Linq;
using DataConnectionBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using TwoEras=BERATests.EraSameTimeDbTests.TwoEras;

namespace BERATests {
	public partial class EraUnlinkedPaymentsDbTests {
		///<summary>One ERA that pays 40.00 and 30.00, write-offs of 20.00 and 10.00. The second line's amount cannot be read, and the claim's 70.00 only when isClaimRead.</summary>
		private static TwoEras CreateNotRead(bool isClaimRead) {
			TwoEras twoEras=EraSameTimeDbTests.Create(false,true,40,30);
			DataCore.NonQ("DELETE FROM etrans835attach WHERE EtransNum="+POut.Long(twoEras.ArrayEtransNums[0]));
			string file=GetFile(twoEras).Replace("AD:Z0220*40*30*","AD:Z0220*40*3O*");
			if(!isClaimRead) {
				file=file.Replace("*1*100*70*","*1*100*7O*");
			}
			SetFile(twoEras,"'"+POut.String(file)+"'");
			Hx835_Claim hx835_Claim=twoEras.Load(1,out _).ListClaimsPaid.Single();
			Assert.AreEqual((isClaimRead ? "" : "7O")+", , 3O",hx835_Claim.InsPaidNotRead+", "+string.Join(", ",hx835_Claim.ListProcs.Select(x => x.InsPaidNotRead)));
			return twoEras;
		}

		///<summary>With the write-off and the allowed amount that the ERA has.</summary>
		private static void TypeFirstOrSecond(TwoEras twoEras,int proc,double paid) {
			DataCore.NonQ("UPDATE claimproc SET Status="+POut.Int((int)ClaimProcStatus.Received)+",InsPayAmt="+POut.Double(paid)+",WriteOff="+(proc==0 ? "20" : "10")
				+",AllowedOverride="+(proc==0 ? "40" : "30")+" WHERE ProcNum="+POut.Long(twoEras.ListProcs[proc].ProcNum));
		}

		private static void TypeTotal(TwoEras twoEras,double paid,double writeOff,double deductible=0) {
			AddRow(twoEras,ClaimProcStatus.Received,-1,paid);
			DataCore.NonQ("UPDATE claimproc SET AllowedOverride=30,DedApplied="+POut.Double(deductible)+",WriteOff="+POut.Double(writeOff)+" WHERE ProcNum=0 AND ClaimNum="+POut.Long(twoEras.Claim.ClaimNum));
		}

		///<summary>Payments typed by hand, which name no ERA. first, second: what was typed for the procedures, -1 when they wait. total: a total row, -1 for none.</summary>
		[TestMethod]
		//The claim's 70.00 can be read: only rows of 70.00 in all are this payment.
		[DataRow(true,40,30,-1,true)]
		[DataRow(true,40,0,-1,false)]
		[DataRow(true,35,35,-1,true)]
		[DataRow(true,40,-1,30,true)]
		[DataRow(true,40,-1,20,false)]
		//Nothing says what the second line paid: any amount in its row, or in a total row, and beside it at least the 40.00 of the first.
		[DataRow(false,40,0,-1,true)]
		[DataRow(false,40,30,-1,true)]
		[DataRow(false,0,70,-1,false)]
		[DataRow(false,40,-1,20,true)]
		[DataRow(false,40,-1,0,false)]//a total row of 0.00 says nothing of the second line
		[DataRow(false,-1,-1,30,false)]
		[DataRow(false,-1,-1,75,true)]
		[DataRow(false,-1,70,0,false)]//the second line's own row is not for the first, also beside a total row
		public void TypedPayment_AndAnAmountThatCannotBeRead(bool isClaimRead,double first,double second,double total,bool isEntered) {
			TwoEras twoEras=CreateNotRead(isClaimRead);
			for(int i=0;i<2;i++) {
				double paid=i==0 ? first : second;
				if(paid>=0) {
					TypeFirstOrSecond(twoEras,i,paid);
				}
			}
			if(total>=0) {
				TypeTotal(twoEras,total,(first<0 ? 20 : 0)+(second<0 ? 10 : 0));
			}
			Assert.AreEqual(isEntered,IsEntered(twoEras,1,out _),GetRows(twoEras));
		}

		///<summary>Payments typed by hand, the second line's procedure on a claim that was split off: 40.00 for the first line, and a total row on that claim. Any amount there is for the second line, but all
		///rows together must have at least the 40.00 that the first one pays.</summary>
		[TestMethod]
		[DataRow(-5,false)]
		[DataRow(0,true)]
		[DataRow(48,true)]
		public void TypedTotalRow_OnTheClaimThatWasSplitOff(double total,bool isEntered) {
			TwoEras twoEras=CreateNotRead(isClaimRead:false);
			Claim claimSplitOff=SplitOff(twoEras,1);
			Attach(twoEras,claimSplitOff.ClaimNum,0);
			TypeFirstOrSecond(twoEras,0,40);
			TypeTotal(twoEras,total,10);
			DataCore.NonQ("UPDATE claimproc SET ClaimNum="+POut.Long(claimSplitOff.ClaimNum)+" WHERE ProcNum=0 AND ClaimNum="+POut.Long(twoEras.Claim.ClaimNum));
			X835 x835=twoEras.Load(1,out _);
			x835.RefreshAttachesAndClaimProcsFromDb(out List<Etrans835Attach> listAttaches,out List<Hx835_ShortClaimProc> listClaimProcs);
			Assert.AreEqual(1,listClaimProcs.Count(x => x.ProcNum==0 && x.ClaimNum==claimSplitOff.ClaimNum));
			Assert.AreEqual(isEntered,x835.ListClaimsPaid[0].IsProcessed(listClaimProcs,listAttaches));
		}

		///<summary>A total row of 0.00 leaves the ERA open, because the window makes one for a write-off alone. Whether the payment may be there already is asked of the same rows and is not stricter by it:
		///such an ERA is not deleted, and the next insurance's claims go on.</summary>
		[TestMethod]
		[DataRow(true,0,false)]
		[DataRow(true,48,true)]
		[DataRow(false,0,false)]
		[DataRow(false,48,true)]
		public void TotalRowOf0_LeavesTheEraOpen_ButThePaymentMayBeThere(bool isLinked,double total,bool isEntered) {
			TwoEras twoEras=CreateNotRead(isClaimRead:false);
			TypeFirstOrSecond(twoEras,0,40);
			TypeTotal(twoEras,total,10);
			twoEras.Load(1,out List<Etrans835Attach> listAttaches);
			if(isLinked) {
				DataCore.NonQ("UPDATE claimproc SET Etrans835AttachNum="+POut.Long(listAttaches.Single(x => x.EtransNum==twoEras.ArrayEtransNums[1]).Etrans835AttachNum)
					+" WHERE Status="+POut.Int((int)ClaimProcStatus.Received)+" AND ClaimNum="+POut.Long(twoEras.Claim.ClaimNum));
			}
			Assert.AreEqual(isEntered,IsEntered(twoEras,1,out X835 x835),GetRows(twoEras));
			Assert.IsTrue(x835.ListClaimsPaid[0].MayBeProcessed(Hx835_ShortClaimProc.RefreshForClaims(new List<long> { twoEras.Claim.ClaimNum }),listAttaches),GetRows(twoEras));
		}

		///<summary>The claim's own amount cannot be read, and staff set the claim to Received by hand. lines: both lines can be read, or one, or neither, or the claim has none.
		///Rows typed by hand that are 0.00 in all are never such a payment.</summary>
		[TestMethod]
		[DataRow("both","typed 0",false)]
		[DataRow("both","typed",true)]
		[DataRow("both","typed 0, check number",true)]
		[DataRow("both","bare 0, check number",false)]//no write-off, no allowed amount: no line of 40.00 is in such a row
		[DataRow("both, of 0","typed 0",false)]
		[DataRow("both, of 0","typed 0, check number",true)]
		[DataRow("both, of 0","bare 0, check number",true)]
		[DataRow("both, of 0","from the ERA with 0",true)]
		[DataRow("one","typed 0",false)]
		[DataRow("one","typed",true)]
		[DataRow("one","typed 0, check number",true)]
		[DataRow("one","bare 0, check number",false)]
		[DataRow("one","from the ERA with 0",true)]
		[DataRow("neither","typed 0",false)]
		[DataRow("neither","typed",true)]
		[DataRow("neither","typed 0, check number",true)]
		[DataRow("neither","from the ERA with 0",true)]
		[DataRow("none","typed 0",false)]
		[DataRow("none","typed",true)]
		[DataRow("none","typed 0, check number",true)]
		[DataRow("none","from the ERA with 0",true)]
		public void ClaimReceivedByHand_WhenItsAmountCannotBeRead(string lines,string way,bool isEntered) {
			TwoEras twoEras=EraSameTimeDbTests.Create(false,true,40,30);
			DataCore.NonQ("DELETE FROM etrans835attach WHERE EtransNum="+POut.Long(twoEras.ArrayEtransNums[0]));
			string file=GetFile(twoEras).Replace("*1*100*70*","*1*100*7O*");
			if(lines=="one" || lines=="neither") {
				file=file.Replace("AD:Z0220*40*30*","AD:Z0220*40*3O*");
			}
			if(lines=="neither") {
				file=file.Replace("AD:Z0120*60*40*","AD:Z0120*60*4O*");
			}
			if(lines=="both, of 0") {
				file=file.Replace("AD:Z0120*60*40*","AD:Z0120*60*0*").Replace("AD:Z0220*40*30*","AD:Z0220*40*0*");
			}
			if(lines=="none") {
				int start=file.IndexOf("SVC*",StringComparison.Ordinal);
				file=file.Remove(start,file.IndexOf("SE*",start,StringComparison.Ordinal)-start);
			}
			SetFile(twoEras,"'"+POut.String(file)+"'");
			Hx835_Claim hx835_Claim=twoEras.Load(1,out _).ListClaimsPaid.Single();
			Assert.AreEqual("7O"+(lines=="one" ? ", , 3O" : lines=="neither" ? ", 4O, 3O" : lines=="none" ? "" : ", , "),
				string.Join(", ",new[] { hx835_Claim.InsPaidNotRead }.Concat(hx835_Claim.ListProcs.Select(x => x.InsPaidNotRead))));
			Assert.IsFalse(IsEntered(twoEras,1,out _),"Nothing is received.");
			for(int i=0;i<2;i++) {
				TypeFirstOrSecond(twoEras,i,way!="typed" ? 0 : i==0 ? 40 : 30);
			}
			if(way.StartsWith("bare",StringComparison.Ordinal)) {
				DataCore.NonQ("UPDATE claimproc SET WriteOff=0,DedApplied=0,AllowedOverride=-1 WHERE ClaimNum="+POut.Long(twoEras.Claim.ClaimNum));
			}
			DataCore.NonQ("UPDATE claim SET ClaimStatus='R' WHERE ClaimNum="+POut.Long(twoEras.Claim.ClaimNum));
			if(way.Contains("check number")) {
				PutInCheck(twoEras,twoEras.Load(1,out _).TransRefNum);
			}
			if(way.StartsWith("from the ERA",StringComparison.Ordinal)) {
				twoEras.Load(1,out List<Etrans835Attach> listAttaches);
				DataCore.NonQ("UPDATE claimproc SET Etrans835AttachNum="+POut.Long(listAttaches.Single(x => x.EtransNum==twoEras.ArrayEtransNums[1]).Etrans835AttachNum)
					+" WHERE ClaimNum="+POut.Long(twoEras.Claim.ClaimNum));
			}
			Assert.AreEqual(isEntered,IsEntered(twoEras,1,out X835 x835),GetRows(twoEras));
			Assert.AreEqual(isEntered,x835.GetStatus()==X835Status.NotFinalized || x835.GetStatus()==X835Status.Finalized || x835.GetStatus()==X835Status.FinalizedAllDetached,x835.GetStatus().ToString());
		}

		///<summary>As above, both lines can be read: only what was paid counts, and of a claim that the payer split into parts one amount that cannot be read is enough.</summary>
		[TestMethod]
		[DataRow("a deductible")]
		[DataRow("a write-off")]
		[DataRow("the first part")]
		[DataRow("the second part")]
		public void ClaimReceivedByHand_With0Paid_StaysOpen(string way) {
			bool isInParts=way.EndsWith("part",StringComparison.Ordinal);
			TwoEras twoEras=isInParts ? CreateTwoLoops(true,48,20) : EraSameTimeDbTests.Create(false,true,40,30);
			DataCore.NonQ("DELETE FROM etrans835attach WHERE EtransNum="+POut.Long(twoEras.ArrayEtransNums[0]));
			if(isInParts) {
				Attach(twoEras,twoEras.Claim.ClaimNum,0);
				Attach(twoEras,twoEras.Claim.ClaimNum,1);
				SetFile(twoEras,"'"+POut.String(way=="the first part" ? GetFile(twoEras).Replace("*1*60*48*","*1*60*4S*") : GetFile(twoEras).Replace("*1*40*20*","*1*40*2O*"))+"'");
				CollectionAssert.AreEqual(way=="the first part" ? new[] { "4S","" } : new[] { "","2O" },twoEras.Load(1,out _).ListClaimsPaid.Select(x => x.InsPaidNotRead).ToArray());
			}
			else {
				SetFile(twoEras,"'"+POut.String(GetFile(twoEras).Replace("*1*100*70*","*1*100*7O*"))+"'");
			}
			DataCore.NonQ("UPDATE claimproc SET Status="+POut.Int((int)ClaimProcStatus.Received)+",InsPayAmt=0"+(way=="a deductible" ? ",DedApplied=40" : way=="a write-off" ? ",WriteOff=40" : "")
				+" WHERE ClaimNum="+POut.Long(twoEras.Claim.ClaimNum));
			X835 x835=twoEras.Load(1,out _);
			x835.RefreshAttachesAndClaimProcsFromDb(out List<Etrans835Attach> listAttaches,out List<Hx835_ShortClaimProc> listClaimProcs);
			Assert.IsTrue(x835.ListClaimsPaid.All(x => EraUnlinkedPayments.IsPaymentMissing(x,listClaimProcs,listAttaches)),GetRows(twoEras));
			Assert.IsTrue(x835.ListClaimsPaid.All(x => !x.IsProcessed(listClaimProcs,listAttaches)),GetRows(twoEras));
		}

		///<summary>An earlier ERA on the claim has the same check number and payer, "the same payment twice". Typed by hand with 0.00 the claim is no such payment, of either ERA, when its amount cannot be
		///read. Without a received row, or with an amount that can be read, nothing changes: the earlier ERA is the open one.</summary>
		[TestMethod]
		[DataRow(false,"typed 0",true,true)]
		[DataRow(false,"typed 0, check number",false,false)]
		[DataRow(false,"from the earlier ERA with 0",false,false)]
		[DataRow(false,"typed 0, one from a third ERA with 0",true,false)]
		[DataRow(false,"typed 0, one from a third ERA with 40",true,false)]
		[DataRow(false,"typed 40",true,false)]
		[DataRow(false,"waits",true,false)]
		[DataRow(true,"typed 0",true,false)]
		[DataRow(true,"waits",true,false)]
		public void SamePaymentTwice_WhenTheClaimsAmountCannotBeRead(bool isClaimRead,string way,bool isEarlierMissing,bool isSecondMissing) {
			TwoEras twoEras=EraSameTimeDbTests.Create(false,true,48,20);
			if(!isClaimRead) {
				DataCore.NonQ("UPDATE etransmessagetext INNER JOIN etrans ON etrans.EtransMessageTextNum=etransmessagetext.EtransMessageTextNum SET MessageText=REPLACE(MessageText,'*1*100*68*','*1*100*6B*') "
					+"WHERE etrans.EtransNum IN ("+string.Join(",",twoEras.ArrayEtransNums)+")");
			}
			//The earlier one gets the number of the second.
			string number=twoEras.Load(1,out _).TransRefNum;
			DataCore.NonQ("UPDATE etransmessagetext INNER JOIN etrans ON etrans.EtransMessageTextNum=etransmessagetext.EtransMessageTextNum SET MessageText=REPLACE(MessageText,'"
				+POut.String(twoEras.Load(0,out _).TransRefNum)+"','"+POut.String(number)+"') WHERE etrans.EtransNum="+POut.Long(twoEras.ArrayEtransNums[0]));
			long etransNumThird=way.Contains("third") ? EraSameTimeDbTests.AddEra(twoEras,"3",true,40,20) : 0;
			X835[] arrayX835s=new[] { twoEras.Load(0,out _),twoEras.Load(1,out List<Etrans835Attach> listAttaches) };
			Assert.IsTrue(arrayX835s.All(x => x.TransRefNum==number && (x.ListClaimsPaid[0].InsPaidNotRead=="")==isClaimRead));
			Etrans835s.Insert(new Etrans835 { EtransNum=twoEras.ArrayEtransNums[0],TransRefNum=number,PayerName=arrayX835s[0].PayerName,ControlId="",PaymentMethodCode="",PatientName="" });
			if(way!="waits") {
				DataCore.NonQ("UPDATE claimproc SET Status="+POut.Int((int)ClaimProcStatus.Received)+",InsPayAmt="+(way=="typed 40" ? "20" : "0")+",Etrans835AttachNum="
					+(way.StartsWith("from",StringComparison.Ordinal) ? POut.Long(listAttaches.Single(x => x.EtransNum==twoEras.ArrayEtransNums[0]).Etrans835AttachNum) : "0")
					+" WHERE ClaimNum="+POut.Long(twoEras.Claim.ClaimNum));
			}
			if(etransNumThird!=0) {
				DataCore.NonQ("UPDATE claimproc SET InsPayAmt="+(way.EndsWith("40",StringComparison.Ordinal) ? "40" : "0")+",Etrans835AttachNum="
					+POut.Long(listAttaches.Single(x => x.EtransNum==etransNumThird).Etrans835AttachNum)+" WHERE ProcNum="+POut.Long(twoEras.ListProcs[0].ProcNum));
			}
			if(way.Contains("check number")) {
				PutInCheck(twoEras,number);
			}
			List<Hx835_ShortClaimProc> listClaimProcs=Hx835_ShortClaimProc.RefreshForClaims(new List<long> { twoEras.Claim.ClaimNum });
			Assert.AreEqual(isEarlierMissing+" "+isSecondMissing,string.Join(" ",arrayX835s.Select(x => EraUnlinkedPayments.IsPaymentMissing(x.ListClaimsPaid[0],listClaimProcs,listAttaches))),GetRows(twoEras));
			Assert.IsFalse(isSecondMissing && arrayX835s[1].ListClaimsPaid[0].IsProcessed(listClaimProcs,listAttaches));
		}

		///<summary>A total row is compared with the lines in the deductible, the write-off and the allowed amount too, but not in one that cannot be read. That is for automatic processing: else the sum of what was paid decides, whatever the
		///write-off.</summary>
		[TestMethod]
		[DataRow("CO*45",10,true)]
		[DataRow("CO*45",99,false)]
		[DataRow("PR*1",10,true)]
		public void TotalRow_IsNotComparedInWhatCannotBeRead(string adjustment,double writeOffOfTotal,bool isMatchedWhenRead) {
			foreach(bool isRead in new[] { true,false }) {
				TwoEras twoEras=CreateNotRead(isClaimRead:true);
				string file=GetFile(twoEras).Replace("CAS*CO*45*10","CAS*CO*45*10~CAS*PR*1*0");
				if(!isRead) {
					file=adjustment=="PR*1" ? file.Replace("CAS*PR*1*0","CAS*PR*1*5O") : file.Replace("CAS*CO*45*10","CAS*CO*45*1O");
				}
				SetFile(twoEras,"'"+POut.String(file)+"'");
				TypeFirstOrSecond(twoEras,0,40);
				TypeTotal(twoEras,30,writeOffOfTotal,adjustment=="PR*1" && !isRead ? 50 : 0);
				string what="read: "+isRead+" "+GetRows(twoEras);
				Assert.IsTrue(IsEntered(twoEras,1,out _),what);
				X835 x835=twoEras.Load(1,out List<Etrans835Attach> listAttaches);
				Assert.AreEqual(isRead ? isMatchedWhenRead : true,
					x835.ListClaimsPaid[0].IsProcessedByItsRows(Hx835_ShortClaimProc.RefreshForClaims(new List<long> { twoEras.Claim.ClaimNum }),listAttaches),what);
			}
		}

		///<summary>The line's own row begins at 0. What the claim's payment has beyond the other lines is in the Total Payment row, as when a line fits no procedure, but not when the line is for a claim
		///that was split off.</summary>
		[TestMethod]
		[DataRow(true,"","total Received 30, first Received 40, second Received 0")]
		[DataRow(false,"","first Received 40, second Received 0")]
		[DataRow(true,"split off","first Received 40 | Z0220 40 0 OnSplitOffClaim")]
		[DataRow(false,"split off","first Received 40 | Z0220 40 0 OnSplitOffClaim")]
		[DataRow(true,"received","first Received 40, second Received 25 | Z0220 40 0 Received")]
		[DataRow(true,"no procedure","total Received 30, first Received 40, second Received 0 | Z0220 40 0 NoProcedure")]
		[DataRow(false,"no procedure","total Received 0, first Received 40, second Received 0 | Z0220 40 0 NoProcedure")]//its amount goes into the total row
		public void Window_BeginsWith0_ForAnAmountThatCannotBeRead(bool isClaimRead,string second,string rows) {
			TwoEras twoEras=CreateNotRead(isClaimRead);
			if(second=="split off") {
				Attach(twoEras,SplitOff(twoEras,1).ClaimNum,0);
			}
			if(second=="received") {
				TypeFirstOrSecond(twoEras,1,25);
			}
			if(second=="no procedure") {
				string file=GetFile(twoEras);
				SetFile(twoEras,"'"+POut.String(file.Replace("REF*6R*p"+twoEras.ListProcs[1].ProcNum,"REF*6R*p999999999"))+"'");
				DataCore.NonQ("UPDATE claimproc SET CodeSent='Z0999' WHERE ProcNum="+POut.Long(twoEras.ListProcs[1].ProcNum));
			}
			Assert.AreEqual(rows,GetWindowRows(twoEras,out List<ClaimProc> listClaimProcs));
			//The allowed amount is worked out from the paid one: there is none for the line, and none is left over for the total row.
			foreach(ClaimProc claimProc in listClaimProcs.FindAll(x => x.ProcNum==0 || (x.ProcNum==twoEras.ListProcs[1].ProcNum && second==""))) {
				Assert.AreEqual(-1,claimProc.AllowedOverride,GetRows(twoEras));
			}
		}

		///<summary>A deductible, a write-off or the patient's part that can't be read: its cell is blank, the allowed amount is none where it is one of its parts, and what is left over is in no row.</summary>
		[TestMethod]
		[DataRow("CAS*CO*45*10","CAS*CO*45*1O","WriteOff",30.0)]
		[DataRow("CAS*CO*45*10","CAS*CO*45*10~CAS*PR*1*5O","AllowedOverride, DedApplied",-1.0)]
		[DataRow("CAS*CO*45*10","CAS*CO*45*10~CAS*PR*2*5O","AllowedOverride",-1.0)]
		[DataRow("*1*100*70*0*","*1*100*70*O*","",30.0)]
		public void Window_LeavesBlank_WhatCannotBeRead(string text,string textNotRead,string names,double allowed) {
			TwoEras twoEras=EraSameTimeDbTests.Create(false,true,40,30);
			string file=GetFile(twoEras);
			StringAssert.Contains(file,text);
			SetFile(twoEras,"'"+POut.String(file.Replace(text,textNotRead))+"'");
			X835 x835=twoEras.Load(1,out _);
			List<ClaimProc> listClaimProcs=ClaimProcs.RefreshForClaim(twoEras.Claim.ClaimNum);
			EraRowsNotRead eraRowsNotRead=new EraRowsNotRead();
			Etranss.TryImportEraClaimData(x835,x835.ListClaimsPaid[0],Claims.GetClaim(twoEras.Claim.ClaimNum),twoEras.Patient,false,listClaimProcs,0,eraRowsNotRead:eraRowsNotRead);
			Assert.AreEqual(2,listClaimProcs.Count,"No total row.");
			ClaimProc claimProc=listClaimProcs.Single(x => x.ProcNum==twoEras.ListProcs[1].ProcNum);
			Assert.AreEqual(names,string.Join(", ",new[] { "AllowedOverride","DedApplied","InsPayAmt","WriteOff" }.Where(x => eraRowsNotRead.GetAmountText(claimProc,x,0)=="")));
			Assert.AreEqual(allowed,claimProc.AllowedOverride,0.001);
			Assert.AreEqual(30,claimProc.InsPayAmt,0.001);
			StringAssert.Contains(eraRowsNotRead.GetTexts(),"can't be read");
		}

		///<summary>The second procedure has no line in the ERA, whose second line fits no procedure: the procedure's allowed amount is none, and the total row has the line's own. Saved like this, the ERA
		///counts as entered, also when nothing but the amounts shows it.</summary>
		[TestMethod]
		public void Window_ProcedureWithoutALine_HasNoAllowedAmount_AndTheEraIsEntered() {
			TwoEras twoEras=EraSameTimeDbTests.Create(false,true,40,30);
			DataCore.NonQ("DELETE FROM etrans835attach WHERE EtransNum="+POut.Long(twoEras.ArrayEtransNums[0]));//the only ERA of the claim, as in CreateTyped
			SetFile(twoEras,"'"+POut.String(GetFile(twoEras).Replace("REF*6R*p"+twoEras.ListProcs[1].ProcNum,"REF*6R*p999999999"))+"'");
			DataCore.NonQ("UPDATE claimproc SET CodeSent='Z0999' WHERE ProcNum="+POut.Long(twoEras.ListProcs[1].ProcNum));
			X835 x835=twoEras.Load(1,out _);
			Claim claim=Claims.GetClaim(twoEras.Claim.ClaimNum);
			List<ClaimProc> listClaimProcs=ClaimProcs.RefreshForClaim(claim.ClaimNum);
			Etranss.TryImportEraClaimData(x835,x835.ListClaimsPaid[0],claim,twoEras.Patient,false,listClaimProcs,0);
			ClaimProc claimProcWithout=listClaimProcs.Single(x => x.ProcNum==twoEras.ListProcs[1].ProcNum);
			Assert.AreEqual("-1, 0, 0, 0",claimProcWithout.AllowedOverride+", "+claimProcWithout.InsPayAmt+", "+claimProcWithout.WriteOff+", "+claimProcWithout.DedApplied);
			Assert.AreEqual(x835.ListClaimsPaid[0].ListProcs[1].AllowedAmt,(decimal)listClaimProcs.Single(x => x.ProcNum==0).AllowedOverride);
			Assert.AreEqual(x835.ListClaimsPaid[0].ListProcs[0].AllowedAmt,(decimal)listClaimProcs.Single(x => x.ProcNum==twoEras.ListProcs[0].ProcNum).AllowedOverride);
			Etranss.ReceiveEraPayment(claim,x835.ListClaimsPaid[0],listClaimProcs,true,false);
			Assert.IsTrue(IsEntered(twoEras,1,out _));
			DataCore.NonQ("UPDATE claimproc SET Etrans835AttachNum=0 WHERE ClaimNum="+POut.Long(claim.ClaimNum));
			Assert.IsTrue(IsEntered(twoEras,1,out _),GetRows(twoEras));
		}

		///<summary>5.00 of a total payment was spread to the first procedure. Another amount is typed into the transfer's row, which goes with the save: the claim's totals are those of the rows that stay.</summary>
		[TestMethod]
		[DataRow(5.0,0.0,0.0)]
		[DataRow(6.0,0.0,0.0)]
		[DataRow(6.0,2.0,3.0)]
		public void Window_AnotherAmountInATransfersRow_IsNotInTheClaimsTotals(double paid,double writeOff,double deductible) {
			TwoEras twoEras=EraSameTimeDbTests.Create(false,true,40,30);
			AddRow(twoEras,ClaimProcStatus.Received,-1,5);
			AddRow(twoEras,ClaimProcStatus.Supplemental,-1,-5);
			AddRow(twoEras,ClaimProcStatus.Supplemental,0,5);
			string claimNum=POut.Long(twoEras.Claim.ClaimNum);
			DataCore.NonQ("UPDATE claimproc SET IsTransfer=1 WHERE ClaimNum="+claimNum+" AND Status="+POut.Enum(ClaimProcStatus.Supplemental));
			X835 x835=twoEras.Load(1,out _);
			Claim claim=Claims.GetClaim(twoEras.Claim.ClaimNum);
			List<ClaimProc> listClaimProcs=ClaimProcs.RefreshForClaim(claim.ClaimNum);
			Etranss.TryImportEraClaimData(x835,x835.ListClaimsPaid[0],claim,twoEras.Patient,false,listClaimProcs,0);
			ClaimProc claimProcTransfer=listClaimProcs.Single(x => x.IsTransfer && x.ProcNum!=0);
			claimProcTransfer.InsPayAmt=paid;
			claimProcTransfer.WriteOff=writeOff;
			claimProcTransfer.DedApplied=deductible;
			Etranss.ReceiveEraPayment(claim,x835.ListClaimsPaid[0],listClaimProcs,true,false);
			string sums="CONCAT_WS(' ',ROUND(SUM(InsPayAmt),2),ROUND(SUM(WriteOff),2),ROUND(SUM(DedApplied),2))";
			Assert.AreEqual("0",DataCore.GetScalar("SELECT COUNT(*) FROM claimproc WHERE IsTransfer=1 AND ClaimNum="+claimNum));
			string sumsOfRows=DataCore.GetScalar("SELECT "+sums+" FROM claimproc WHERE ClaimNum="+claimNum);
			StringAssert.StartsWith(sumsOfRows,"75.00 ");
			Assert.AreEqual(sumsOfRows,DataCore.GetScalar("SELECT "+sums+" FROM claim WHERE ClaimNum="+claimNum));
		}

		///<summary>What the ERA tells as 0.00, for a procedure that it denies, is the allowed amount.</summary>
		[TestMethod]
		public void Window_ProcedureThatIsDenied_HasTheAllowedAmountOf0() {
			TwoEras twoEras=EraSameTimeDbTests.Create(false,true,40,0);
			X835 x835=twoEras.Load(1,out _);
			Assert.AreEqual(0,x835.ListClaimsPaid[0].ListProcs[1].AllowedAmt);
			List<ClaimProc> listClaimProcs=ClaimProcs.RefreshForClaim(twoEras.Claim.ClaimNum);
			Etranss.TryImportEraClaimData(x835,x835.ListClaimsPaid[0],Claims.GetClaim(twoEras.Claim.ClaimNum),twoEras.Patient,false,listClaimProcs,0);
			Assert.AreEqual(0,listClaimProcs.Single(x => x.ProcNum==twoEras.ListProcs[1].ProcNum).AllowedOverride,0.001);
		}

		///<summary>The payer split the claim into two parts of 48.00 and 20.00, and the line's amount can't be read in either. The window has one total row, which begins with the sum of what is left of the
		///parts; a part whose line is for a claim that was split off leaves nothing.</summary>
		[TestMethod]
		[DataRow(-1,"total Received 68, first Received 0, second Received 0")]
		[DataRow(1,"total Received 48, first Received 0 | Z0220 40 0 OnSplitOffClaim")]
		[DataRow(0,"total Received 20, second Received 0 | Z0120 60 0 OnSplitOffClaim")]
		public void Window_ClaimInTwoLoops_HasTheSumOfWhatIsLeftOfTheParts(int splitOff,string rows) {
			TwoEras twoEras=CreateTwoLoops(true,48,20);
			SetFile(twoEras,"'"+POut.String(GetFile(twoEras).Replace("AD:Z0120*60*48*","AD:Z0120*60*4S*").Replace("AD:Z0220*40*20*","AD:Z0220*40*2O*"))+"'");
			Attach(twoEras,twoEras.Claim.ClaimNum,0);
			Attach(twoEras,twoEras.Claim.ClaimNum,1);
			if(splitOff>=0) {
				Attach(twoEras,SplitOff(twoEras,splitOff).ClaimNum,splitOff);
			}
			Assert.AreEqual("48 4S, 20 2O",string.Join(", ",twoEras.Load(1,out _).ListClaimsPaid.Select(x => x.InsPaid.ToString("0")+" "+x.ListProcs.Single().InsPaidNotRead)));
			Assert.AreEqual(rows,GetWindowRows(twoEras,out _));
		}

		///<summary>Entered from the window; the line's procedure is on the claim that was split off. Automatic processing posts nothing of it.</summary>
		[TestMethod]
		[DataRow(true)]
		[DataRow(false)]
		public void PartOfAnEra_WithAnAmountThatCannotBeRead_IsEnteredWithTheRow(bool isClaimRead) {
			TwoEras twoEras=CreateNotRead(isClaimRead);
			Claim claimSplit=SplitOff(twoEras,1);
			Attach(twoEras,claimSplit.ClaimNum,0);
			EnterLoop(twoEras,0);
			X835 x835=twoEras.Load(1,out _);
			x835.RefreshAttachesAndClaimProcsFromDb(out List<Etrans835Attach> listAttaches,out List<Hx835_ShortClaimProc> listClaimProcs);
			EraMissing eraMissing=EraAmountMissing.Get(x835.ListClaimsPaid[0],listClaimProcs,listAttaches);
			Assert.AreEqual(isClaimRead ? "30 False" : "0 True",eraMissing.Amount.ToString("0")+" "+eraMissing.IsNotRead);
			StringAssert.StartsWith(EraAmountMissing.GetText(eraMissing),isClaimRead ? 30.ToString("C")+" of this payment isn't entered yet" : "An amount of this payment can't be read and isn't entered yet.");
			Assert.AreEqual("missing",SayLoops(twoEras));
			Assert.AreEqual(X835Status.Unprocessed,x835.GetStatus());
			string before=GetRows(twoEras);
			Assert.AreEqual(0,AutoProcess(twoEras,isFullyAutomatic:false).CountClaimsProcessed);
			Assert.AreEqual(before,GetRows(twoEras));
			ReceiveClaim(claimSplit,isClaimRead ? 30 : 0);
			Assert.AreEqual("entered",SayLoops(twoEras));
		}
	}
}
