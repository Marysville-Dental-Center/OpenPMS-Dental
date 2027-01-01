// READS-PAYMENTS, piece P6 (docs/port-notes/READS-PAYMENTS.md, sections 4 and 5): the window of a payment and of one of its splits, read once from the scratch database and once from the stand-in of the API: the same
// charges, the same suggested splits and the same income transfer; and a save that needs no read. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using System.Windows.Forms;
using BPROCTests;
using GroupNoteTests;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Ledger;
using OpenPmsDentalBusiness.Api.Rows;
using AccountEntry=OpenPmsDentalBusiness.AccountEntry;
using Payment=OpenPmsDentalBusiness.Payment;
using PayPlan=OpenPmsDentalBusiness.PayPlan;
using PaySplit=OpenPmsDentalBusiness.PaySplit;

namespace OpenPmsApi.Tests {
	public partial class LedgerListsTests {
		#region The answers for the payment
		private static string AskedPayment(Patient patient,long payNum,string more="") {
			return "/payments/"+(payNum==0 ? "NewEdit" : payNum+"/Edit")+"?PatNum="+patient.PatNum+more;
		}

		///<summary>The payment as it is in the scratch database, with its saves, and its window; and what the window of a split can ask.</summary>
		private static void ServePayment(Rig rig,Owed owed,long payNum) {
			Patient patient=owed.PatientCur;
			ServeCharges(rig,patient);
			ServeProcedures(rig,owed);
			rig.Kit!.ServePayments();
			if(payNum>0) {
				ListsPractice.FromDatabase(() => rig.Kit.StorePayment(Payments.GetPayment(payNum),PaySplits.GetForPayment(payNum).ToArray()));
				rig.Practice.DictLists["/api/v1/payments/"+payNum+"/Edit"]=dictQuery => MakePaymentWindow(rig,patient,payNum,dictQuery);
			}
			rig.Practice.DictLists["/api/v1/payments/NewEdit"]=dictQuery => MakePaymentWindow(rig,patient,0,dictQuery);
			List<PayPlan> listPayPlans=ListsPractice.FromDatabase(() => PayPlans.GetForPatNum(patient.PatNum));
			rig.Practice.DictLists["/api/v1/payplans"]=dictQuery => ListsPractice.MakePage(dictQuery,listPayPlans.Select(x => ApiRowValues.ToJson(ApiRowTables.Get<PayPlan>(),x)).ToList());
			ListsPractice.FromDatabase(() => listPayPlans.ForEach(x => rig.Kit.StorePayPlan(x,PayPlanCharges.GetForPayPlan(x.PayPlanNum),PayPlanLinks.GetListForPayplan(x.PayPlanNum))));
		}

		private static JsonObject MakePaymentWindow(Rig rig,Patient patient,long payNum,Dictionary<string,string> dictQuery) {
			Dictionary<string,string> dictQueryCharges=new Dictionary<string,string> { ["Scope"]="Family",["ExceptPayNum"]=payNum.ToString() };
			if(payNum>0 ? Payments.GetPayment(payNum).PayType==0 : dictQuery["IsTransfer"]=="true") {
				dictQueryCharges["Transfer"]="true";
			}
			JsonObject jsonObject=ScreenPractice.ToNode(new PaymentEditWindow { PatNum=patient.PatNum,Patients=new List<AccountPerson> { ToPerson(patient) },Covers=new Covers { PatNums=new List<long> { patient.PatNum } },
				PayPlans=PayPlans.GetForPatNum(patient.PatNum).ConvertAll(x => new AccountPayPlan { PayPlanNum=x.PayPlanNum,PatNum=x.PatNum,Guarantor=x.Guarantor,Date=ToDay(x.PayPlanDate),IsClosed=x.IsClosed,Type="Patient" }) });
			jsonObject["AccountCharges"]=MakeCharges(patient,dictQueryCharges);
			if(payNum>0) {
				JsonObject jsonObjectWhole=rig.Kit!.GetWhole("payments",payNum);
				foreach(string name in new[] { "Payment","Splits" }) {
					jsonObject[name]=jsonObjectWhole[name]!.DeepClone();
				}
				jsonObject["WholeETag"]=FakeSetupListsApi.ETagOf(jsonObjectWhole);
			}
			return jsonObject;
		}
		#endregion The answers for the payment

		#region Both ways
		private static ApiDialog<PaymentEditQuestion,PaymentEditData> GetDialog(FormPayment form) {
			return WindowRig.Get<ApiDialog<PaymentEditQuestion,PaymentEditData>>(form,"_apiDialog");
		}

		private static FormPayment MakePayment(Owed owed,long payNum,double amount=0) {
			Payment payment=payNum>0 ? ListsPractice.FromDatabase(() => Payments.GetPayment(payNum)) : new Payment { PatNum=owed.PatientCur.PatNum,PayAmt=amount,PayDate=DateTime.Today,DateEntry=DateTime.Today,
				PayType=Defs.GetDefsForCategory(DefCat.PaymentTypes,true)[0].DefNum,ProcessStatus=ProcessStat.OfficeProcessed };
			return new FormPayment(owed.PatientCur,Patients.GetFamily(owed.PatientCur.PatNum),payment,false) { IsNew=payNum==0 };
		}

		///<summary>Opens the window both ways, does what is asked in it, and compares all it shows before and after.</summary>
		private static List<string> ComparePayment(Owed owed,Func<FormPayment> funcMake,Action<FormPayment,Action>? action,params string[] arrayAsked) {
			List<string>[] arrayLines=new List<string>[2];
			for(int i=0;i<2;i++) {
				using Rig rig=new Rig(isApi:i==1);
				List<string> listMessages=InWindow(() => {
					FormPayment form=funcMake();
					if(i==1) {
						ServePayment(rig,owed,WindowRig.Get<Payment>(form,"_payment").PayNum);
					}
					return form;
				},"FormPayment_Load",form => {
					void WaitForCharges() {
						if(i==1) {
							WaitUntil(() => GetDialog(form).IsFilled && WindowRig.Get<PaymentEdit.LoadData>(form,"_loadData").ChargeRows!=null,"the charges");
							Pump();
						}
					}
					WaitForCharges();
					arrayLines[i]=AdjustmentEditTests.Describe(form);
					if(action!=null) {
						action(form,WaitForCharges);
						arrayLines[i].AddRange(AdjustmentEditTests.Describe(form).Select(x => "then "+x));
					}
					if(i==1) {
						Assert.AreEqual(string.Join("\n",arrayAsked),rig.TakeAsked());
					}
				});
				Assert.AreEqual("",string.Join("\n",listMessages));
			}
			AdjustmentEditTests.AssertSame(arrayLines);
			return arrayLines[1];
		}

		private static void Click(FormPayment form,string nameBox,string nameHandler) {
			OpenPmsDental.UI.CheckBox checkBox=WindowRig.Get<OpenPmsDental.UI.CheckBox>(form,nameBox);
			checkBox.Checked=!checkBox.Checked;
			WindowRig.Call(form,nameHandler);
		}

		private static void AssertHas(List<string> listLines,string start) {
			Assert.IsTrue(listLines.Exists(x => x.StartsWith(start)),start+"\n"+string.Join("\n",listLines));
		}
		#endregion Both ways

		#region Edit Payment
		///<summary>Who is of the super family and who only of a plan is in the answer.</summary>
		[TestMethod]
		public void TheMembersOfTheSuperFamily_AreInTheAnswer() {
			using Rig rig=new Rig(isApi:true);
			AccountPerson Make(Patient patient,Action<AccountPerson> action) {
				AccountPerson accountPerson=ToPerson(patient);
				action(accountPerson);
				return accountPerson;
			}
			foreach(bool isSuperFamily in new[] { true,false }) {
				PaymentEditWindow paymentEditWindow=new PaymentEditWindow { PatNum=_patientDora.PatNum,Covers=new Covers { PatNums=new List<long> { _patientDora.PatNum } },
					Patients=new List<AccountPerson> { Make(_patientEli,x => { x.IsInFamily=false;x.IsInSuperFamily=true; }),Make(_patientDora,x => x.IsInSuperFamily=true),
						new AccountPerson { PatNum=900001,PatStatus="Patient" },new AccountPerson { PatNum=900002,PatStatus="Deleted",IsInSuperFamily=true } },
					AccountCharges=new AccountCharges { PatNum=_patientDora.PatNum,Scope=isSuperFamily ? "SuperFamily" : "Family",Covers=new Covers { PatNums=new List<long> { _patientDora.PatNum } } } };
				PaymentEditData paymentEditData=new PaymentEditData(new PaymentEditQuestion(0,_patientDora.PatNum,isSuperFamily,false),ScreenPractice.ToNode(paymentEditWindow));
				CollectionAssert.AreEqual(isSuperFamily ? new[] { _patientDora.PatNum,_patientEli.PatNum } : new long[0],paymentEditData.ListPatientsSuperFamily.Select(x => x.PatNum).ToArray());
			}
			Assert.AreEqual("",rig.TakeAsked());
		}

		///<summary>The numbers that a void can go by, of what was run on a card company's page: in the answer, so the companies' rows are not read.</summary>
		[TestMethod]
		public void TheNumbersThatCanBeVoided_AreInTheAnswer() {
			using Owed owed=new Owed();
			using Rig rig=new Rig(isApi:true);
			long payNum=owed.PaySplitStored.PayNum;
			InWindow(() => {
				FormPayment form=MakePayment(owed,payNum);
				ServePayment(rig,owed,payNum);
				string path="/api/v1/payments/"+payNum+"/Edit";
				Func<Dictionary<string,string>,JsonObject> funcAnswer=rig.Practice.DictLists[path];
				rig.Practice.DictLists[path]=dictQuery => {
					JsonObject jsonObject=funcAnswer(dictQuery);
					jsonObject["NumbersToVoid"]=new JsonArray("800001","800002");
					return jsonObject;
				};
				return form;
			},"FormPayment_Load",form => {
				WaitUntil(() => GetDialog(form).IsFilled,"the payment");
				CollectionAssert.AreEqual(new[] { "800001","800002" },(List<string>)Invoke(form,"Reads_GetNumbersToVoid")!);
			});
		}

		///<summary>What was paid on a card company's page: the answer has what its void or refund goes by, so its row is not read.</summary>
		[TestMethod]
		public void AnOnlineTransaction_IsEnoughForItsVoid() {
			using Rig rig=new Rig(isApi:true);
			PaymentEdit.LoadData Read(string processor,string transType) {
				PaymentEditWindow paymentEditWindow=new PaymentEditWindow { PatNum=_patientDora.PatNum,Covers=new Covers { PatNums=new List<long> { _patientDora.PatNum } },Patients=new List<AccountPerson> { ToPerson(_patientDora) },
					AccountCharges=new AccountCharges { PatNum=_patientDora.PatNum,Scope="Family",Covers=new Covers { PatNums=new List<long> { _patientDora.PatNum } } },
					OnlineTransaction=new PaymentOnlineTransaction { Processor=processor,Number=77,TransType=transType,Amount=12.5m,ReferenceNumber="REF-1",ClinicNum=5 } };
				return new PaymentEditData(new PaymentEditQuestion(0,_patientDora.PatNum,false,false),ScreenPractice.ToNode(paymentEditWindow)).ToLoadData(_patientDora,Patients.GetFamily(_patientDora.PatNum),
					new Payment { PayNum=61,PatNum=_patientDora.PatNum },new List<PaySplit>());
			}
			OpenPmsDentalBusiness.XWebResponse xWebResponse=Read("XWeb","CreditReturnTransaction").XWebResponse;
			Assert.AreEqual("77 61 "+_patientDora.PatNum+" 5 REF-1 CreditReturnTransaction 12.5",xWebResponse.XWebResponseNum+" "+xWebResponse.PaymentNum+" "+xWebResponse.PatNum+" "+xWebResponse.ClinicNum+" "
				+xWebResponse.TransactionID+" "+xWebResponse.XTransactionType+" "+xWebResponse.Amount.ToString("0.0"));
			CareCreditWebResponse careCreditWebResponse=Read("CareCredit","Purchase").CareCreditWebResponse;
			Assert.AreEqual("77 "+_patientDora.PatNum+" 5",careCreditWebResponse.CareCreditWebResponseNum+" "+careCreditWebResponse.PatNum+" "+careCreditWebResponse.ClinicNum);
			Assert.AreEqual("",rig.TakeAsked());
		}

		///<summary>Its own splits, one attached and one on nothing, are put on the charges by the window.</summary>
		[TestMethod]
		public void APayment_IsTheSameWindow_InOneCall() {
			using Owed owed=new Owed();
			owed.AddPlan();
			long payNum=owed.AddPayment(45,payType:Defs.GetDefsForCategory(DefCat.PaymentTypes,true)[0].DefNum);
			owed.AddSplit(payNum,25,owed.ProcedureOld.ProcNum,_provNum);
			owed.AddSplit(payNum,20,0,_provNum);
			List<string> listLines=ComparePayment(owed,() => MakePayment(owed,payNum),null,AskedPayment(owed.PatientCur,payNum));
			AssertHas(listLines,"gridSplits[1]");
			AssertHas(listLines,"gridCharges[0]");
		}

		///<summary>The money goes to the same charges, the oldest first.</summary>
		[TestMethod]
		public void ANewPayment_SuggestsTheSameSplits() {
			using Owed owed=new Owed();
			owed.AddPlan();
			foreach(double amount in new[] { 0,25,50.5,500 }) {
				List<string> listLines=ComparePayment(owed,() => MakePayment(owed,0,amount),null,AskedPayment(owed.PatientCur,0,"&IsTransfer=false"));
				Assert.AreEqual(amount>0,listLines.Exists(x => x.StartsWith("gridSplits[0]")));
			}
		}

		[TestMethod]
		public void ANewPayment_ForWhatWasSelected_PaysThatFirst() {
			using Owed owed=new Owed();
			ComparePayment(owed,() => {
				FormPayment form=MakePayment(owed,0,15);
				form.ListAccountEntriesPayFirst=new List<AccountEntry> { new AccountEntry(owed.ProcedureNew) };
				return form;
			},null,AskedPayment(owed.PatientCur,0,"&IsTransfer=false"));
		}

		[TestMethod]
		public void SplitsTakenAwayAndMadeAgain_GiveTheSameCharges_WithNothingMoreAsked() {
			using Owed owed=new Owed();
			long payNum=owed.AddPayment(45,payType:Defs.GetDefsForCategory(DefCat.PaymentTypes,true)[0].DefNum);
			owed.AddSplit(payNum,25,owed.ProcedureOld.ProcNum,_provNum);
			owed.AddSplit(payNum,20,0,_provNum);
			ComparePayment(owed,() => MakePayment(owed,payNum),(form,actionWait) => {
				WindowRig.Call(form,"butDeleteAllSplits_Click");
				Assert.AreEqual(0,WindowRig.Get<GridOD>(form,"gridSplits").ListGridRows.Count);
				GridOD gridCharges=WindowRig.Get<GridOD>(form,"gridCharges");
				gridCharges.SetSelected(0,true);
				WindowRig.Call(form,"butPay_Click");
				Assert.AreEqual(1,WindowRig.Get<GridOD>(form,"gridSplits").ListGridRows.Count);
				Click(form,"checkIncludeExplicitCreditsOnly","CheckIncludeExplicitCreditsOnly_Click");
				Click(form,"checkShowAll","checkShowAll_Clicked");
			},AskedPayment(owed.PatientCur,payNum));
		}

		///<summary>The type None asks for the account as a transfer sees it; Transfer moves the same money.</summary>
		[TestMethod]
		public void AnIncomeTransfer_MovesTheSameMoney() {
			using Owed owed=new Owed();
			owed.AddSplit(owed.AddPayment(50,payType:1),50,0,owed.AddProvider("DocT"));
			int countSplits=0;
			ComparePayment(owed,() => MakePayment(owed,0),(form,actionWait) => {
				Click(form,"checkPayTypeNone","checkPayTypeNone_Click");
				actionWait();
				WindowRig.Call(form,"butPay_Click");
				countSplits=WindowRig.Get<GridOD>(form,"gridSplits").ListGridRows.Count;
			},AskedPayment(owed.PatientCur,0,"&IsTransfer=false"),AskedPayment(owed.PatientCur,0,"&IsTransfer=true"));
			Assert.IsTrue(countSplits>=2,"Taken from one and given to another: "+countSplits);
		}

		///<summary>Newer charges: what was typed and selected stays, also what is on the screen of the payment.</summary>
		[TestMethod]
		public void NewerCharges_LeaveWhatIsTypedAndSelected() {
			using Owed owed=new Owed();
			using Rig rig=new Rig(isApi:true);
			ServePayment(rig,owed,0);
			Assert.AreEqual("",string.Join("\n",InWindow(() => MakePayment(owed,0),"FormPayment_Load",form => {
				WaitUntil(() => GetDialog(form).IsFilled,"the window");
				GridOD gridCharges=WindowRig.Get<GridOD>(form,"gridCharges");
				int count=gridCharges.ListGridRows.Count;
				gridCharges.SetSelected(count-1,true);
				string row=GetRows(gridCharges)[count-1];
				WindowRig.Get<Control>(form,"textNote").Text="Sample words";
				owed.AddSplit(owed.AddPayment(5,payType:1),5,owed.ProcedureOld.ProcNum,_provNum);
				List<string> listRowsBefore=GetRows(gridCharges);
				GetDialog(form).Ask(GetDialog(form).Question!,isAnew:true);
				WaitUntil(() => !GetRows(gridCharges).SequenceEqual(listRowsBefore),"the newer charges");
				Assert.AreEqual("Sample words",WindowRig.Get<Control>(form,"textNote").Text);
				Assert.AreEqual(row,string.Join("\n",gridCharges.SelectedIndices.Select(x => GetRows(gridCharges)[x])));
			})));
		}

		///<summary>The answer of the window has the version that a save names: nothing is read before it.</summary>
		[TestMethod]
		public void ASaveOfWhatTheWindowShows_NeedsNoRead_AndSomebodyElsesChangeIsTold() {
			using Owed owed=new Owed();
			long payNum=owed.AddPayment(25,payType:Defs.GetDefsForCategory(DefCat.PaymentTypes,true)[0].DefNum);
			owed.AddSplit(payNum,25,owed.ProcedureOld.ProcNum,_provNum);
			foreach(bool isChangedElsewhere in new[] { false,true }) {
				using Rig rig=new Rig(isApi:true);
				ServePayment(rig,owed,payNum);
				List<string> listMessages=InWindow(() => MakePayment(owed,payNum),"FormPayment_Load",form => {
					WaitUntil(() => GetDialog(form).IsFilled,"the window");
					if(isChangedElsewhere) {
						rig.Kit!.GetWhole("payments",payNum)["Payment"]!["PayNote"]="Somebody else's words";
					}
					rig.TakeAsked();
					WindowRig.Get<Control>(form,"textNote").Text="Sample words";
					WindowRig.Call(form,"butSave_Click");
					Assert.AreEqual(isChangedElsewhere ? DialogResult.None : DialogResult.OK,form.DialogResult);
					Assert.AreEqual(isChangedElsewhere ? "POST /payments/Save\n/payments/"+payNum+"/Whole" : "POST /payments/Save",rig.TakeAsked());
				});
				Assert.AreEqual(isChangedElsewhere ? 1 : 0,listMessages.Count,string.Join("\n",listMessages));
			}
		}

		///<summary>A payment that is typed without a split gets its splits from Save. When that save is refused or gets no answer, the same button is pressed again, as the message says: the splits and their total are
		///on the screen then, and it goes through.</summary>
		[TestMethod]
		public void ASaveThatAddedTheSplits_IsPressedAgain_AfterARefusal_AndWithoutAnAnswer() {
			foreach(bool isLost in new[] { false,true }) {
				using Owed owed=new Owed();
				using Rig rig=new Rig(isApi:true);
				ServePayment(rig,owed,0);
				List<string> listMessages=InWindow(() => MakePayment(owed,0,10),"FormPayment_Load",form => {
					WaitUntil(() => GetDialog(form).IsFilled,"the window");
					WindowRig.Get<List<PaySplit>>(form,"_listPaySplits").Clear();
					WindowRig.Call(form,"FillGridSplits");
					WindowRig.Get<PaymentEdit.LoadData>(form,"_loadData").ListProcsForSplits.Clear();//the procedures of the splits are not known here, and cannot be read now
					rig.Practice.DictLists["/api/v1/procedurelogs"]=dictQuery => rig.Kit!.Api.Documents["/procedurelogs"].DeepClone().AsObject();
					rig.Practice.IsDown=true;
					if(isLost) {
						rig.Kit!.Api.CountAnswersToLose=10;
					}
					else {
						WindowRig.Get<Control>(form,"textDate").Text="";//refused after the splits were added
					}
					WindowRig.Call(form,"butSave_Click");
					Assert.AreEqual(DialogResult.None,form.DialogResult);
					Assert.AreEqual("10.00",WindowRig.Get<Control>(form,"textSplitTotal").Text,isLost.ToString());
					Assert.IsTrue(WindowRig.Get<List<PaySplit>>(form,"_listPaySplits").Exists(x => x.ProcNum>0),"A split has a procedure.");
					rig.Kit!.Api.CountAnswersToLose=0;
					rig.Practice.IsDown=false;
					WindowRig.Get<Control>(form,"textDate").Text=DateTime.Today.ToShortDateString();
					WindowRig.Call(form,"butSave_Click");
					Assert.AreEqual(DialogResult.OK,form.DialogResult,isLost.ToString());
				});
				Assert.AreEqual(1,listMessages.Count,"Told once why it was not saved, and nothing of the splits that are shown: "+string.Join("\n",listMessages));
			}
		}

		///<summary>Closed before the answer came: nothing is voided, deleted or asked.</summary>
		[TestMethod]
		public void ClosingBeforeTheAnswer_AsksNothing() {
			using Owed owed=new Owed();
			using Rig rig=new Rig(isApi:true);
			ServePayment(rig,owed,0);
			Assert.AreEqual("",string.Join("\n",InWindow(() => MakePayment(owed,0,10),"FormPayment_Load",form => {
				Assert.IsFalse(GetDialog(form).IsFilled);
				FormClosingEventArgs formClosingEventArgs=new FormClosingEventArgs(CloseReason.UserClosing,false);
				Invoke(form,"FormPayment_FormClosing",form,formClosingEventArgs);
				Assert.IsFalse(formClosingEventArgs.Cancel);
			})));
		}
		#endregion Edit Payment

		#region The payment that may be an approved card
		///<summary>Asked before a card is run: the payment beside the approval by its day and amount, in one call. Without an answer the question is asked all the same.</summary>
		[TestMethod]
		public void ThePaymentThatMayBeTheApproval_IsNamedTheSame() {
			using Owed owed=new Owed();
			long payNum=owed.AddPayment(45,payType:1);
			CardTransaction cardTransaction=new CardTransaction { CardTransactionNum=41,PatNum=owed.PatientCur.PatNum,PossiblePayNum=payNum,AmountApproved=50 };
			string[] arrayTexts=new string[2];
			for(int i=0;i<2;i++) {
				using Rig rig=new Rig(isApi:i==1);
				if(i==1) {
					rig.Practice.DictLists[PAYMENTS]=dictQuery => ListsPractice.MakePage(dictQuery,new List<JsonObject> { ApiRowValues.ToJson(ApiRowTables.Get<Payment>(),Payments.GetPayment(payNum)) });
				}
				arrayTexts[i]=CardApprovalL.GetPossible(cardTransaction);
				if(i==1) {
					Assert.AreEqual("/payments?PayNums="+payNum+"&Limit=1000",rig.TakeAsked());
					rig.Practice.DictLists[PAYMENTS]=_ => throw new InvalidOperationException("Not now");
					Assert.AreEqual("A payment on the account may be this one already.",CardApprovalL.GetPossible(cardTransaction));
				}
			}
			Assert.AreEqual(arrayTexts[0],arrayTexts[1]);
			StringAssert.Contains(arrayTexts[1],"The amounts differ.");
		}
		#endregion The payment that may be an approved card

		#region Edit one split
		///<summary>The window of a split, from the payment's window both ways: what it is on, what else was paid on that, and the plans it can go to.</summary>
		[TestMethod]
		public void ASplit_IsTheSameWindow() {
			using Owed owed=new Owed();
			owed.AddPlan();
			long payNum=owed.AddPayment(45,payType:Defs.GetDefsForCategory(DefCat.PaymentTypes,true)[0].DefNum);
			PaySplit paySplitOfProcedure=owed.AddSplit(payNum,25,owed.ProcedureNew.ProcNum,_provNum);
			PaySplit paySplitOfAdjustment=owed.AddSplit(payNum,5,0,_provNum);
			paySplitOfAdjustment.AdjNum=owed.AdjNumFree;
			OpenPmsDentalBusiness.Crud.PaySplitCrud.Update(paySplitOfAdjustment);
			PaySplit paySplitFree=owed.AddSplit(payNum,15,0,_provNum);
			PaySplit paySplitOther=owed.AddSplit(owed.AddPayment(3,payType:1),3,0,_provNum);
			paySplitOther.AdjNum=owed.AdjNumFree;
			OpenPmsDentalBusiness.Crud.PaySplitCrud.Update(paySplitOther);
			foreach(long splitNum in new[] { paySplitOfProcedure.SplitNum,paySplitOfAdjustment.SplitNum,paySplitFree.SplitNum }) {
				List<string>[] arrayLines=new List<string>[2];
				for(int i=0;i<2;i++) {
					using Rig rig=new Rig(isApi:i==1);
					List<string> listMessages=InWindow(() => {
						if(i==1) {
							ServePayment(rig,owed,payNum);
						}
						return MakePayment(owed,payNum);
					},"FormPayment_Load",form => {
						if(i==1) {
							WaitUntil(() => GetDialog(form).IsFilled,"the window");
							rig.TakeAsked();
						}
						List<PaySplit> listPaySplits=WindowRig.Get<List<PaySplit>>(form,"_listPaySplits");
						using FormPaySplitEdit formPaySplitEdit=new FormPaySplitEdit(Patients.GetFamily(owed.PatientCur.PatNum)) { ListPaySplits=listPaySplits,PaySplitCur=listPaySplits.Find(x => x.SplitNum==splitNum),
							Facts=(PaySplitEditFacts?)Invoke(form,"Reads_GetSplitFacts") };
						Assert.AreNotEqual(IntPtr.Zero,formPaySplitEdit.Handle);
						WindowRig.Call(formPaySplitEdit,"FormPaySplitEdit_Load");
						arrayLines[i]=AdjustmentEditTests.Describe(formPaySplitEdit);
						if(i==1) {
							Assert.AreEqual("",rig.TakeAsked(),"The payment's window knows it.");
						}
						WindowRig.Get<OpenPmsDental.UI.CheckBox>(formPaySplitEdit,"checkPayPlan").Checked=true;
						WindowRig.Call(formPaySplitEdit,"checkPayPlan_Click");
						arrayLines[i].Add("Plan "+formPaySplitEdit.PaySplitCur.PayPlanNum+", charge "+formPaySplitEdit.PaySplitCur.PayPlanChargeNum);
						arrayLines[i].AddRange(AdjustmentEditTests.Describe(formPaySplitEdit).Select(x => "then "+x));
					});
					Assert.AreEqual("",string.Join("\n",listMessages));
				}
				AdjustmentEditTests.AssertSame(arrayLines);
				Assert.IsTrue(arrayLines[1].Exists(x => x.StartsWith("Plan ") && !x.StartsWith("Plan 0")),"It is on the plan.");
			}
		}

		///<summary>The API fails in the middle of a click. What could not be read was taken for none: a split went on its plan without the charge that is due, and off its plan without a word why.</summary>
		[TestMethod]
		public void ASplit_IsNotChangedByHalf_WhenItsPlanCannotBeRead() {
			using Owed owed=new Owed();
			owed.AddPlan();
			long payNum=owed.AddPayment(15,payType:Defs.GetDefsForCategory(DefCat.PaymentTypes,true)[0].DefNum);
			PaySplit paySplitFree=owed.AddSplit(payNum,15,0,_provNum);
			using Rig rig=new Rig(isApi:true);
			string pathDown="";
			List<string> listStates=new List<string>();
			List<string> listMessages=InWindow(() => {
				ServePayment(rig,owed,payNum);
				Func<RecordedRequest,FakeRawAnswer?>? funcRaw=rig.Kit!.Server.FuncRaw;
				rig.Kit.Server.FuncRaw=x => pathDown!="" && x.PathAndQuery.Contains(pathDown,StringComparison.Ordinal)
					? new FakeRawAnswer { Status=503,ContentType="application/problem+json",Body=System.Text.Encoding.UTF8.GetBytes("{\"title\":\"Not now.\",\"status\":503}") } : funcRaw?.Invoke(x);
				return MakePayment(owed,payNum);
			},"FormPayment_Load",form => {
				WaitUntil(() => GetDialog(form).IsFilled,"the window");
				List<PaySplit> listPaySplits=WindowRig.Get<List<PaySplit>>(form,"_listPaySplits");
				using FormPaySplitEdit formPaySplitEdit=new FormPaySplitEdit(Patients.GetFamily(owed.PatientCur.PatNum)) { ListPaySplits=listPaySplits,PaySplitCur=listPaySplits.Find(x => x.SplitNum==paySplitFree.SplitNum),
					Facts=(PaySplitEditFacts?)Invoke(form,"Reads_GetSplitFacts") };
				Assert.AreNotEqual(IntPtr.Zero,formPaySplitEdit.Handle);
				WindowRig.Call(formPaySplitEdit,"FormPaySplitEdit_Load");
				OpenPmsDental.UI.CheckBox checkPayPlan=WindowRig.Get<OpenPmsDental.UI.CheckBox>(formPaySplitEdit,"checkPayPlan");
				OpenPmsDental.UI.ComboBox comboUnearnedTypes=WindowRig.Get<OpenPmsDental.UI.ComboBox>(formPaySplitEdit,"comboUnearnedTypes");
				void Note(string when) {
					PaySplit paySplit=formPaySplitEdit.PaySplitCur;
					listStates.Add(when+": "+(paySplit.PayPlanNum==0 ? "no plan" : "plan")+(paySplit.PayPlanChargeNum==0 ? "" : ", charge")+(checkPayPlan.Checked ? ", checked" : "")
						+(paySplit.UnearnedType==0 && comboUnearnedTypes.SelectedIndex==0 ? "" : ", unearned"));
				}
				void ClickPlan() {
					checkPayPlan.Checked=true;
					WindowRig.Call(formPaySplitEdit,"checkPayPlan_Click");
				}
				pathDown="/payplans/";//the plan with its charges
				ClickPlan();
				Note("charges not read");
				pathDown="";
				ClickPlan();
				Note("read");
				Assert.IsTrue(comboUnearnedTypes.Items.Count>1);
				pathDown="/payplans?";
				comboUnearnedTypes.SelectedIndex=1;
				WindowRig.Call(formPaySplitEdit,"comboUnearnedTypes_SelectionChangeCommitted");
				Note("type chosen, plan not read");
				typeof(FormPaySplitEdit).GetField("_procedure",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic)!.SetValue(formPaySplitEdit,owed.ProcedureNew);
				Invoke(formPaySplitEdit,"KeepOrDetachPayPlanForProduction");
				Note("procedure attached, plan not read");
			});
			Assert.AreEqual("charges not read: no plan | read: plan, charge, checked | type chosen, plan not read: plan, charge, checked | procedure attached, plan not read: no plan",string.Join(" | ",listStates),
				string.Join(" | ",listMessages));
			Assert.AreEqual(4,listMessages.Count,string.Join(" | ",listMessages));
			StringAssert.Contains(listMessages[3],"so it was taken off");
		}

		///<summary>Whatever is chosen in the window is asked for once, for the next split too.</summary>
		[TestMethod]
		public void WhatASplitCanBeOn_IsAskedOnce() {
			using Owed owed=new Owed();
			using Rig rig=new Rig(isApi:true);
			ServePayment(rig,owed,0);
			PaySplitEditFacts paySplitEditFacts=new PaySplitEditFacts(0,new HashSet<long>(),null);
			Assert.AreEqual(100,paySplitEditFacts.GetProcedure(owed.ProcedureOld.ProcNum,owed.PatientCur.PatNum).ProcFeeTotal);
			Assert.AreEqual(12,paySplitEditFacts.GetClaimProcs(owed.ProcedureOld.ProcNum).Sum(x => x.InsPayAmt));
			Assert.AreEqual(-10,paySplitEditFacts.GetAdjustmentsOn(owed.ProcedureOld.ProcNum).Sum(x => x.AdjAmt));
			Assert.AreEqual(30,paySplitEditFacts.GetSplitsOnProcedure(owed.ProcedureOld.ProcNum).Sum(x => x.SplitAmt));
			Assert.AreEqual(20,paySplitEditFacts.GetAdjustment(owed.AdjNumFree,owed.PatientCur.PatNum)!.AdjAmt);
			(List<Adjustment> listAdjustments,List<PaySplit> listPaySplits)=paySplitEditFacts.GetAdjustmentsToSelect(owed.PatientCur.PatNum);
			Assert.IsTrue(listAdjustments.Exists(x => x.AdjNum==owed.AdjNumFree));
			Assert.AreEqual(0,listPaySplits.Sum(x => x.SplitAmt));
			Assert.AreEqual("/accountmodules/"+owed.PatientCur.PatNum+"/Charges?Scope=Patient&Planned=true",rig.TakeAsked());
		}
		#endregion Edit one split
	}
}
