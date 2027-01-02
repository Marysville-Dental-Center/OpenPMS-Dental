// A payment that staff typed from the payer's paper before its ERA came (docs/specs/era-typed-before.md): what the ERA's claim does then, in the program's own windows. The amounts are those of a trial with
// made-up claims. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;
using BERATests;
using CodeBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using UnitTestsCore;
using Claim=OpenPmsDentalBusiness.Claim;

namespace ODOPTSTests {
	[TestClass]
	public class EraTypedBeforeTests {
		///<summary>The folder for the pictures of the ERA window: Gallery.</summary>
		private const string VARIABLE_FOLDER="OPMS_ERA_TYPED_GALLERY";
		private static readonly DateTime _dateService=new DateTime(2026,9,1);
		private Patient _patient=new Patient();
		private Claim _claim=new Claim();
		private List<Procedure> _listProcedures=new List<Procedure>();
		private X835? _x835;
		private Etrans _etrans=new Etrans();
		private string _text="";

		[TestInitialize]
		public void TestInitialize() {
			ScratchDb.Begin();
			Security.CurUser=AccessRig.NewUser("Synthetic-ERA",null,AccessRig.NewGroup(EnumPermType.InsPayCreate,EnumPermType.InsPayEdit,EnumPermType.InsWriteOffEdit));
		}

		private static double[] ToAmounts(string text) {
			return text.Split(' ').Select(x => x=="-" ? -1 : double.Parse(x,CultureInfo.InvariantCulture)).ToArray();
		}

		///<summary>A claim, each text with one amount for each procedure. typed: "-" for a procedure that still waits. check: "" for none, "ERA" for the ERA's own number, else another one. The write-offs typed are the ERA's.
		///total: typed "By Total": an amount on a row without a procedure, beside the received procedures; 0 for none.</summary>
		private void Create(string fees,string eraPaid,string writeOffs,string typed,string check="",double total=0) {
			double[] arrayFees=ToAmounts(fees);
			double[] arrayPaid=ToAmounts(eraPaid);
			double[] arrayWriteOffs=ToAmounts(writeOffs);
			double[] arrayTyped=ToAmounts(typed);
			string[] arrayCodes={ "D0120","D1110","D1206" };
			string unique=Guid.NewGuid().ToString("N").Substring(0,8);
			_patient=PatientT.CreatePatient(suffix:unique,lName:"Sample",fName:"Jane");
			InsuranceInfo insuranceInfo=InsuranceT.AddInsurance(_patient,"Example Mutual "+unique);
			_listProcedures=Enumerable.Range(0,arrayFees.Length).Select(x => ProcedureT.CreateProcedure(_patient,arrayCodes[x],ProcStat.C,"",arrayFees[x],_dateService)).ToList();
			_claim=ClaimT.CreateClaim(_listProcedures,insuranceInfo,"P","ERAT"+unique);
			string text=Era835Builder.Build(_claim.ClaimIdentifier,_patient.LName,_patient.FName,_dateService,Enumerable.Range(0,arrayFees.Length).Select(x =>
				new Era835Line(arrayCodes[x],(decimal)arrayFees[x],(decimal)arrayPaid[x],_listProcedures[x].ProcNum,("CO","45",(decimal)arrayWriteOffs[x]),("PR","2",(decimal)arrayFees[x]-(decimal)arrayPaid[x]-(decimal)arrayWriteOffs[x]))).ToList());
			string checkNum="SYNCHK"+_claim.ClaimIdentifier;
			bool isWriteOffTyped=!check.Contains("no write-off");
			check=check.Replace("no write-off","").Trim();
			if(check.Contains("empty")) {//begun and never filled: no claim is on it
				ClaimPayments.Insert(new ClaimPayment { CheckNum=checkNum,CheckAmt=0,CheckDate=DateTime.Today });
				check=check.Replace("empty","").Trim();
			}
			long claimPaymentNum=check=="" ? 0 : ClaimPayments.Insert(new ClaimPayment { CheckNum=check=="ERA" ? checkNum : check,CheckAmt=arrayTyped.Where(x => x>0).Sum()+total,CheckDate=DateTime.Today });
			foreach(ClaimProc claimProc in ClaimProcs.RefreshForClaim(_claim.ClaimNum)) {
				int i=_listProcedures.FindIndex(x => x.ProcNum==claimProc.ProcNum);
				claimProc.FeeBilled=arrayFees[i];
				claimProc.Status=ClaimProcStatus.NotReceived;
				if(arrayTyped[i]>=0) {//as Edit Claim's By Procedure saves it: no ERA is named
					claimProc.Status=ClaimProcStatus.Received;
					claimProc.InsPayAmt=arrayTyped[i];
					claimProc.WriteOff=isWriteOffTyped ? arrayWriteOffs[i] : 0;
					claimProc.DateCP=DateTime.Today;
					claimProc.ClaimPaymentNum=claimPaymentNum;
				}
				ClaimProcs.Update(claimProc);
			}
			if(total!=0) {
				ClaimProcs.Insert(new ClaimProc { ClaimNum=_claim.ClaimNum,PatNum=_claim.PatNum,PlanNum=_claim.PlanNum,InsSubNum=_claim.InsSubNum,ProvNum=_claim.ProvTreat,Status=ClaimProcStatus.Received,InsPayAmt=total,AllowedOverride=-1,
					ProcDate=_dateService,DateCP=DateTime.Today,ClaimPaymentNum=claimPaymentNum });
			}
			_claim.ClaimFee=arrayFees.Sum();
			_claim.ClaimStatus=arrayTyped.Any(x => x>=0) ? "R" : "S";
			_claim.InsPayAmt=arrayTyped.Where(x => x>0).Sum()+total;
			Claims.Update(_claim);
			Etrans etrans=EtransT.Insert835Etrans(text,DateTime.Today);
			(_etrans,_text)=(etrans,text);
			_x835=EtransT.Construct835(etrans,text,new List<ODTuple<Patient,long>> { new ODTuple<Patient,long>(_patient,_claim.ClaimNum) },out List<Etrans835Attach> _);
			Assert.AreEqual(checkNum,_x835.TransRefNum);
			_claim=Claims.GetClaim(_claim.ClaimNum);
		}

		private List<string> InWindow(Action<Form> action,DialogResult[]? arrayAnswers=null) {
			return AccessRig.Run(() => EtransL.ImportEraClaimData(_x835!,_x835!.ListClaimsPaid[0],_claim,_patient,ClaimProcs.RefreshForClaim(_claim.ClaimNum)),arrayAnswers,action);
		}

		private static string Text(double amount) {
			return amount.ToString("0.00",CultureInfo.InvariantCulture);
		}

		private string SayRow(ClaimProc claimProc) {
			return (claimProc.ProcNum==0 ? "total" : (_listProcedures.FindIndex(x => x.ProcNum==claimProc.ProcNum)+1).ToString(CultureInfo.InvariantCulture))+" "+claimProc.Status+" "+Text(claimProc.InsPayAmt);
		}

		private string SayClaim() {
			return Text(Claims.GetClaim(_claim.ClaimNum).InsPayAmt)+": "+string.Join(", ",ClaimProcs.RefreshForClaim(_claim.ClaimNum).OrderBy(x => x.ClaimProcNum).Select(SayRow));
		}

		private string SayEra() {
			_x835!.RefreshAttachesAndClaimProcsFromDb(out List<Etrans835Attach> listAttaches,out List<Hx835_ShortClaimProc> listClaimProcs);
			return _x835.GetStatus()+(_x835.ListClaimsPaid[0].IsProcessed(listClaimProcs,listAttaches) ? ", entered" : ", not entered");
		}

		///<summary>The sum is the ERA's, on a check with another number: staff look, and until then nothing is posted, nor the ERA deleted.</summary>
		[TestMethod]
		[DataRow("16 20 28","PAPER")]
		[DataRow("16 20 28","PAPER no write-off")]
		public void OnACheckWithAnotherNumber_ItMayBeThisPayment(string writeOffs,string check) {
			Create("64 80 112","38.4 48 67.2",writeOffs,"51.2 51.2 51.2",check);
			Assert.AreEqual("Unprocessed, not entered",SayEra());
			_x835!.RefreshAttachesAndClaimProcsFromDb(out List<Etrans835Attach> listAttaches,out List<Hx835_ShortClaimProc> listClaimProcs);
			Assert.IsTrue(_x835.ListClaimsPaid[0].MayBeProcessed(listClaimProcs,listAttaches));
			Assert.AreEqual("1 claim is still to enter. Finalize the payment anyway?",EraTypedBefore.GetQuestionFinalize(_x835,ClaimProcs.RefreshForClaim(_claim.ClaimNum),x => x.IsProcessed(listClaimProcs,listAttaches),listAttaches));
		}

		private decimal GetOnNoClaim() {
			_x835!.RefreshAttachesAndClaimProcsFromDb(out List<Etrans835Attach> listAttaches,out _);
			return EraTypedBefore.ReadOnNoClaim(_x835,_x835.ListClaimsPaid,listAttaches).Values.SingleOrDefault();
		}

		///<summary>era: its status, and whether its claim counts as entered. onNoClaim: the money that the line of the claim names. sums: the amounts of the sentence before the question, "" for none; the payment window is not reached
		///when the claim counts as entered ("-"). after: the claim's payment when staff say Yes and save what is proposed.</summary>
		[TestMethod]
		[DataRow("the same amounts, its number","64 112","38.4 67.2","16 28","38.4 67.2","ERA","Finalized, entered","0","-","")]
		[DataRow("the same amounts, no check","64 112","51.2 89.6","0 0","51.2 89.6","","NotFinalized, entered","0","-","")]
		//Two checks are two payments on paper: staff look, whatever the amounts.
		[DataRow("the same amount, another number","196","156.8","0","156.8","PAPER","Unprocessed, not entered","0","156.80 313.60 156.80","313.60")]
		[DataRow("the same sum, divided otherwise, no write-off, another number","64 80 112","38.4 48 67.2","16 20 28","51.2 51.2 51.2","PAPER no write-off","Unprocessed, not entered","0","153.60 307.20 153.60","307.20")]
		[DataRow("the same sum, divided otherwise","64 80 112","38.4 48 67.2","16 20 28","51.2 51.2 51.2","","NotFinalized, entered","0","-","")]
		//Each of these stayed open for want of a write-off, and after one Yes the payment was on the claim twice.
		[DataRow("the same sum, divided otherwise, no write-off","64 80 112","38.4 48 67.2","16 20 28","51.2 51.2 51.2","no write-off","NotFinalized, entered","0","-","")]
		[DataRow("the same sum, divided otherwise, no write-off, its number","64 80 112","38.4 48 67.2","16 20 28","51.2 51.2 51.2","ERA no write-off","Finalized, entered","0","-","")]
		[DataRow("the same sum on the first procedure alone","64 81 44","36 44.8 24","19 25 14","104.8 - -","no write-off","NotFinalized, entered","0","-","")]
		[DataRow("more, divided otherwise, no write-off, its number","100 100","40 40","10 10","50 45","ERA no write-off","Finalized, entered","0","-","")]
		[DataRow("nothing was typed","64 81 44","51.2 64.8 35.2","0 0 0","- - -","","Unprocessed, not entered","0","","151.20")]
		[DataRow("less, no check","206 347","123.2 208.8","52 86","100 100","","Unprocessed, not entered","0","200.00 532.00 332.00","532.00")]
		[DataRow("only the first procedure","64 81 44","36 44.8 24","19 25 14","36 - -","","Unprocessed, not entered","0","36.00 140.80 104.80","140.80")]
		//Each of these counted as entered, and the ERA as finalized: nobody was told of the rest.
		[DataRow("less, its number","64 81 44","38.4 48.8 26.4","16 20 11","30 30 20","ERA","Unprocessed, not entered","33.60","80.00 193.60 113.60","193.60")]
		[DataRow("less, its number, all on one","64 81 44","38.4 48.8 26.4","16 20 11","80 0 0","ERA","Unprocessed, not entered","33.60","80.00 193.60 113.60","193.60")]
		[DataRow("less, its number, more on one","100 100","40 40","10 10","60 0","ERA","Unprocessed, not entered","20.00","60.00 140.00 80.00","140.00")]
		[DataRow("less, its number, an empty payment beside it","64 81 44","38.4 48.8 26.4","16 20 11","30 30 20","ERA empty","Unprocessed, not entered","33.60","80.00 193.60 113.60","193.60")]
		[DataRow("less, its number, no write-off typed","64 81 44","38.4 48.8 26.4","16 20 11","30 30 20","ERA no write-off","Unprocessed, not entered","33.60","80.00 193.60 113.60","193.60")]
		[DataRow("less, another number","64 81 44","38.4 48.8 26.4","16 20 11","30 30 20","PAPER","Unprocessed, not entered","0","80.00 193.60 113.60","193.60")]
		[DataRow("more, its number","100 100","40 40","10 10","50 40","ERA","Finalized, entered","0","-","")]
		public void APaymentTypedBeforeItsEra(string name,string fees,string eraPaid,string writeOffs,string typed,string check,string era,string onNoClaim,string sums,string after) {
			Create(fees,eraPaid,writeOffs,typed,check);
			Assert.AreEqual(era,SayEra(),name);
			Assert.AreEqual(decimal.Parse(onNoClaim,CultureInfo.InvariantCulture),GetOnNoClaim(),name);
			if(sums=="-") {
				return;
			}
			string before=SayClaim();
			string[] arraySums=sums.Split(' ');
			string sentence=sums=="" ? "" : arraySums[0]+" stands on this claim already, and Open PMS doesn't know from which ERA. With this payment it has "+arraySums[1]+"; the payer's message says "+arraySums[2]+".\r\n";
			if(sentence!="") {
				List<string> listMessagesNo=InWindow(form => Assert.Fail("The answer was No."),new[] { DialogResult.No });
				Assert.AreEqual(sentence+"You are about to post supplemental payments to this claim.\r\nContinue?",listMessagesNo.Single(),name);
				Assert.AreEqual(before,SayClaim(),name+": nothing is entered.");
			}
			List<string> listMessages=InWindow(form => AccessRig.Call(form,"butSave_Click"));
			Assert.AreEqual(sentence!="",listMessages.Any(x => x.Contains("You are about to post supplemental payments")),name);
			StringAssert.StartsWith(SayClaim(),after+":",name);
		}

		///<summary>Typed "By Total": the procedures are received with 0.00 and the plan's own write-offs, and the amount stands on a row without a procedure. It counts like the others: with the ERA's check number the ERA counted as finalized
		///by those write-offs, whatever the amount was.</summary>
		[TestMethod]
		[DataRow(105.6,"ERA","31 39","Unprocessed, not entered","84.00","105.60 295.20 189.60")]
		[DataRow(105.6,"ERA","0 0","Unprocessed, not entered","84.00","105.60 295.20 189.60")]
		[DataRow(94.6,"","31 39","Unprocessed, not entered","0","94.60 284.20 189.60")]
		[DataRow(189.6,"ERA","31 39","Finalized, entered","0","-")]
		[DataRow(189.6,"","31 39","NotFinalized, entered","0","-")]
		[DataRow(189.6,"","0 0","NotFinalized, entered","0","-")]
		[DataRow(189.6,"ERA","0 0","Finalized, entered","0","-")]
		public void TypedByTotal_CountsToo(double total,string check,string writeOffs,string era,string onNoClaim,string sums) {
			Create("112 160","72 117.6",writeOffs,"0 0",check,total);
			Assert.AreEqual(era,SayEra());
			Assert.AreEqual(decimal.Parse(onNoClaim,CultureInfo.InvariantCulture),GetOnNoClaim());
			if(sums=="-") {
				return;
			}
			string before=SayClaim();
			string[] arraySums=sums.Split(' ');
			string messageNo=InWindow(form => Assert.Fail("The answer was No."),new[] { DialogResult.No }).Single();
			StringAssert.StartsWith(messageNo,arraySums[0]+" stands on this claim already, and Open PMS doesn't know from which ERA. With this payment it has "+arraySums[1]+"; the payer's message says "+arraySums[2]+".\r\n");
			Assert.AreEqual(before,SayClaim());
			InEra(form => Assert.AreEqual(onNoClaim=="0" ? arraySums[0]+" was entered on this claim already, this payment isn't." : onNoClaim+" not on this claim.",
				AccessRig.Get<GridOD>(form,"gridClaimDetails").ListGridRows.Single().Note??""));
		}

		///<summary>A real supplemental payment, after one that was entered from an ERA. When it is this ERA itself, only what stands on the claim is said.</summary>
		[TestMethod]
		public void AfterAnotherEra_TheSentenceSaysSo() {
			Create("100 100","40 40","10 10","- -");
			InWindow(form => AccessRig.Call(form,"butSave_Click"));
			_claim=Claims.GetClaim(_claim.ClaimNum);
			List<ClaimProc> listClaimProcs=ClaimProcs.RefreshForClaim(_claim.ClaimNum);
			Assert.AreEqual("80.00 stands on this claim already, from another ERA. With this payment it has 160.00; the payer's message says 80.00.",EraTypedBefore.GetTextOfSums(_x835!.ListClaimsPaid[0],listClaimProcs));
			ClaimProc claimProcTyped=listClaimProcs[0].Copy();
			(claimProcTyped.Etrans835AttachNum,claimProcTyped.InsPayAmt)=(0,30);
			Assert.AreEqual("110.00 stands on this claim already, 80.00 of it from another ERA, and of 30.00 Open PMS doesn't know from which ERA. With this payment it has 190.00; the payer's message says 80.00.",
				EraTypedBefore.GetTextOfSums(_x835!.ListClaimsPaid[0],listClaimProcs.Append(claimProcTyped).ToList()));
			List<string> listMessages=InWindow(form => Assert.Fail("The answer was No."),new[] { DialogResult.No });
			StringAssert.StartsWith(listMessages.Single(),"80.00 stands on this claim already.\r\nPayment from this ERA claim was already entered on this claim.");
		}

		///<summary>The rest is entered in the claim, in the same insurance payment or in none yet: then nothing is missing.</summary>
		[TestMethod]
		[DataRow(true)]
		[DataRow(false)]
		public void TheRestEnteredInTheClaim_ClosesTheEra(bool isInPayment) {
			Create("64 81 44","38.4 48.8 26.4","16 20 11","30 30 20","ERA");
			ClaimProc claimProc=ClaimProcs.RefreshForClaim(_claim.ClaimNum).First().Copy();
			claimProc.ClaimProcNum=0;
			claimProc.Status=ClaimProcStatus.Supplemental;
			claimProc.InsPayAmt=33.6;
			claimProc.WriteOff=0;
			if(!isInPayment) {
				claimProc.ClaimPaymentNum=0;
			}
			ClaimProcs.Insert(claimProc);
			StringAssert.EndsWith(SayEra(),", entered");
			Assert.AreEqual(0,GetOnNoClaim());
		}

		private void InEra(Action<Form> action,DialogResult[]? arrayAnswers=null,List<string>? listMessages=null) {
			List<string> listSaid=AccessRig.Run(() => {
				using FormEtrans835Edit formEtrans835Edit=new FormEtrans835Edit { EtransCur=_etrans,MessageText835=_text,TranSetId835=_etrans.TranSetId835 };
				formEtrans835Edit.ShowDialog();
			},arrayAnswers,action);
			listMessages?.AddRange(listSaid);
		}

		///<summary>The line of the claim in the ERA window says it, in a note under the line: its cells stay as they are. Finalize Payment is closed, with the reason, when everything is on an insurance payment.</summary>
		[TestMethod]
		[DataRow("30 30 20","ERA","33.60 not on this claim.",false)]
		[DataRow("30 30 20","PAPER","80.00 was entered on this claim already, this payment isn't.",false)]
		[DataRow("30 30 20","","80.00 was entered on this claim already, this payment isn't.",true)]
		[DataRow("38.4 48.8 26.4","ERA","",false)]
		[DataRow("38.4 48.8 26.4","","",true)]
		[DataRow("38.4 48.8 26.4","PAPER","113.60 stands on this claim already, as much as this payment.",false)]
		[DataRow("- - -","","",true)]
		public void TheErasWindow_SaysWhatIsOnTheClaim(string typed,string check,string note,bool canFinalize) {
			Create("64 81 44","38.4 48.8 26.4","16 20 11",typed,check);
			InEra(form => {
				Assert.AreEqual(note,AccessRig.Get<GridOD>(form,"gridClaimDetails").ListGridRows.Single().Note??"");
				Control butBatch=AccessRig.Get<Control>(form,"butBatch");
				Assert.AreEqual(canFinalize,butBatch.Enabled);
				Control[] arrayLabels=form.Controls.Find("labelNothingToFinalize",true);
				Assert.AreEqual(canFinalize ? 0 : 1,arrayLabels.Length);
				if(canFinalize) {
					return;
				}
				Control label=arrayLabels[0];
				Assert.AreEqual("What was entered is on a payment already; there is nothing to finalize.",label.Text);
				Assert.IsTrue(label.Visible && label.Bottom<=butBatch.Top,label.Bounds+" "+butBatch.Bounds);
				Assert.IsFalse(label.Parent!.Controls.Cast<Control>().Any(x => x!=label && x.Visible && x.Bounds.IntersectsWith(label.Bounds)),"Something is where the reason stands.");
				System.Drawing.Size size=TextRenderer.MeasureText(label.Text,label.Font,new System.Drawing.Size(label.Width,int.MaxValue),TextFormatFlags.WordBreak);
				Assert.IsTrue(size.Height<=label.Height,"The text fits: "+size+" "+label.Size);
			});
		}

		///<summary>An insurance payment of the ERA's number was made of what was typed, and the rest was on no claim. Now staff are asked, and with No nothing is made.</summary>
		[TestMethod]
		[DataRow("36 30 20","1 claim is still to enter: 27.60 not on this claim. The payer's message says 113.60, the claim has 86.00. Finalize the payment anyway?")]
		[DataRow("38.4 48.8 26.4","")]
		[DataRow("60 48.8 26.4","")]//more than the ERA pays: another amount, so the claim is still to enter
		public void FinalizePayment_AsksWhatIsMissing(string typed,string question) {
			Create("64 81 44","38.4 48.8 26.4","16 20 11",typed);
			_x835!.RefreshAttachesAndClaimProcsFromDb(out List<Etrans835Attach> listAttaches,out List<Hx835_ShortClaimProc> listClaimProcs);
			if(typed.StartsWith("60",StringComparison.Ordinal)) {
				question="1 claim is still to enter. Finalize the payment anyway?";
			}
			Assert.AreEqual(question,EraTypedBefore.GetQuestionFinalize(_x835,ClaimProcs.RefreshForClaim(_claim.ClaimNum),x => x.IsProcessed(listClaimProcs,listAttaches),listAttaches));
			if(question=="") {
				//Also of an API that counts the claim as not entered: what stands on it comes to the ERA's payment.
				List<ClaimProc> listClaimProcsNow=ClaimProcs.RefreshForClaim(_claim.ClaimNum);
				Assert.AreEqual("",EraTypedBefore.GetQuestionFinalize(_x835,listClaimProcsNow,x => false));
				Assert.AreEqual("113.60 stands on this claim already, as much as this payment.",EraTypedBefore.Read(_x835,x => false,listAttaches).DictionaryNotes.Values.Single());
				return;
			}
			List<string> listMessages=new List<string>();
			InEra(form => AccessRig.Call(form,"butBatch_Click"),new[] { DialogResult.No },listMessages);
			Assert.AreEqual(question,listMessages.Single());
			Assert.IsTrue(ClaimProcs.RefreshForClaim(_claim.ClaimNum).All(x => x.ClaimPaymentNum==0),"No insurance payment was made.");
		}

		///<summary>The ERA is finalized, and a payment was added to its claim afterwards, which is on no insurance payment yet: staff are asked before another insurance payment is made, beginning at No. A new one would be for a payment
		///that may be there already.</summary>
		[TestMethod]
		public void FinalizePayment_OfAFinalizedEra_Asks() {
			Create("64 81 44","38.4 48.8 26.4","16 20 11","38.4 48.8 26.4","ERA");
			ClaimProc claimProc=ClaimProcs.RefreshForClaim(_claim.ClaimNum).First().Copy();
			(claimProc.ClaimProcNum,claimProc.Status,claimProc.InsPayAmt,claimProc.WriteOff,claimProc.ClaimPaymentNum)=(0,ClaimProcStatus.Supplemental,5,0,0);
			ClaimProcs.Insert(claimProc);
			Assert.AreEqual("Finalized, entered",SayEra());
			const string counts="This ERA counts as finalized, and an insurance payment for it may be there already. A new one takes what is on none yet.";
			List<string> listMessages=new List<string>();
			InEra(form => {
				Assert.IsTrue(AccessRig.Get<Control>(form,"butBatch").Enabled);
				AccessRig.Call(form,"butBatch_Click");
			},new[] { DialogResult.No },listMessages);
			Assert.AreEqual(counts+" Finalize the payment anyway?",listMessages.Single());
			Assert.AreEqual(0L,ClaimProcs.RefreshForClaim(_claim.ClaimNum).Single(x => x.InsPayAmt==5).ClaimPaymentNum,"No insurance payment was made.");
			//An API that counts it as finalized although a claim of it is still to enter: both are said, in one question.
			Assert.AreEqual(counts+" 1 claim is still to enter. Finalize the payment anyway?",
				EraTypedBefore.GetQuestionFinalize(_x835!,ClaimProcs.RefreshForClaim(_claim.ClaimNum),x => false,isFinalized:true));
		}

		///<summary>A claim that the payer denied is on no insurance payment yet, and its 0.00 is finalized with the ERA. Not by the amount.</summary>
		[TestMethod]
		public void FinalizePayment_OfADeniedClaim_IsOpen() {
			Create("100 100","0 0","0 0","- -");
			InWindow(form => AccessRig.Call(form,"butSave_Click"));
			List<ClaimProc> listClaimProcs=ClaimProcs.RefreshForClaim(_claim.ClaimNum);
			Assert.IsTrue(listClaimProcs.All(x => x.Status==ClaimProcStatus.Received && x.InsPayAmt==0));
			Assert.IsFalse(Etranss.IsFinalizedAlready(listClaimProcs));
			listClaimProcs.ForEach(x => x.ClaimPaymentNum=1);
			Assert.IsTrue(Etranss.IsFinalizedAlready(listClaimProcs));
			Assert.IsTrue(Etranss.IsFinalizedAlready(listClaimProcs.Append(new ClaimProc { Status=ClaimProcStatus.NotReceived }).ToList()),"What was entered is on a payment.");
		}

		///<summary>An earlier payment stands on the claim: it may be another ERA's, so no difference is said.</summary>
		[TestMethod]
		public void FinalizePayment_WithAnEarlierPaymentOnTheClaim_SaysNoDifference() {
			Create("64 81 44","38.4 48.8 26.4","16 20 11","30 30 20","PAPER");
			Assert.AreEqual("1 claim is still to enter. Finalize the payment anyway?",EraTypedBefore.GetQuestionFinalize(_x835!,ClaimProcs.RefreshForClaim(_claim.ClaimNum),x => false));
		}

		///<summary>Entered from the ERA with an amount that staff lowered: their decision, and nobody asks.</summary>
		[TestMethod]
		public void FinalizePayment_AfterTheErasOwnEntry_AsksNothing() {
			Create("100 100","40 40","10 10","- -");
			InWindow(form => {
				AccessRig.Get<GridOD>(form,"gridPayments").ListGridRows[0].Cells[9].Text="30.00";
				AccessRig.Call(form,"butSave_Click");
			});
			_x835!.RefreshAttachesAndClaimProcsFromDb(out List<Etrans835Attach> listAttaches,out List<Hx835_ShortClaimProc> listClaimProcs);
			Assert.AreEqual("",EraTypedBefore.GetQuestionFinalize(_x835,ClaimProcs.RefreshForClaim(_claim.ClaimNum),x => x.IsProcessed(listClaimProcs,listAttaches),listAttaches));
		}

		///<summary>The ERA window with what it says now ("after"), and without it ("before"): the notes under the claims, and the closed button with its reason, are all that was added to it.</summary>
		[TestMethod]
		public void Gallery() {
			string folder=Environment.GetEnvironmentVariable(VARIABLE_FOLDER)??"";
			if(folder=="") {
				Assert.Inconclusive("Opt-in: "+VARIABLE_FOLDER+" names the folder for the pictures.");
			}
			System.IO.Directory.CreateDirectory(folder);
			int zoomOld=ComputerPrefs.LocalComputer.Zoom;
			try {
				foreach(int percent in new[] { 100,150 }) {
					ComputerPrefs.LocalComputer.Zoom=percent;
					foreach((string typed,string check,string name) in new[] { ("30 30 20","ERA","1-less-typed-with-its-number"),("30 30 20","","2-less-typed-without-a-check"),("38.4 48.8 26.4","ERA","3-nothing-to-finalize") }) {
						Create("64 81 44","38.4 48.8 26.4","16 20 11",typed,check);
						InEra(form => {
							void Draw(string when) {
								Application.DoEvents();
								Panel panelClient=((FormODBase)form).PanelClient;
								using System.Drawing.Bitmap bitmap=new System.Drawing.Bitmap(panelClient.Width,panelClient.Height);
								panelClient.DrawToBitmap(bitmap,new System.Drawing.Rectangle(System.Drawing.Point.Empty,panelClient.Size));
								bitmap.Save(System.IO.Path.Combine(folder,name+"-"+when+"-"+percent+".png"),System.Drawing.Imaging.ImageFormat.Png);
							}
							Draw("after");
							foreach(Control control in form.Controls.Find("labelNothingToFinalize",true)) {
								control.Visible=false;
							}
							AccessRig.Get<Control>(form,"butBatch").Enabled=true;
							GridOD gridClaimDetails=AccessRig.Get<GridOD>(form,"gridClaimDetails");
							gridClaimDetails.BeginUpdate();
							foreach(GridRow gridRow in gridClaimDetails.ListGridRows) {
								gridRow.Note="";
							}
							gridClaimDetails.EndUpdate();
							Draw("before");
						});
					}
				}
			}
			finally {
				ComputerPrefs.LocalComputer.Zoom=zoomOld;
			}
		}
	}
}
