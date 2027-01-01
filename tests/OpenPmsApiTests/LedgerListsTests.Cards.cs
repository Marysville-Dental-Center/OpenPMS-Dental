// READS-PAYMENTS, piece P3 (docs/port-notes/READS-PAYMENTS.md): Credit Card Manage and Edit Credit Card, read once from the scratch database and once from the stand-in of the API: the same rows and boxes; what
// each asks; which card is selected after a save; and that a card's token is read only for the card company. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using System.Windows.Forms;
using GroupNoteTests;
using BPROCTests;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Ledger;
using Crud=OpenPmsDentalBusiness.Crud;
using PayPlan=OpenPmsDentalBusiness.PayPlan;

namespace OpenPmsApi.Tests {
	public partial class LedgerListsTests {
		private const string CARDS="/api/v1/creditcards";
		private const string TOKEN="sample-token-1";
		///<summary>While there are Cards.</summary>
		private static List<PayPlan> _listPayPlans=new List<PayPlan>();

		#region The cards
		///<summary>Dora's cards, a plan of Eli's that Dora pays and one that is closed, and the card companies: until it is disposed.</summary>
		private sealed class Cards:IDisposable {
			private static readonly ProgramName[] _arrayProgramNames=new[] { ProgramName.Xcharge,ProgramName.PayConnect };
			///<summary>The first in the window first; the last is of the portal's web page and not in the window.</summary>
			public readonly List<CreditCard> ListCreditCards=new List<CreditCard>();
			public readonly long PayPlanNumOpen;
			public readonly long PayPlanNumClosed;

			public Cards() {
				ScratchDb.Connect(_dbName);
				SetEnabled(true);
				PayPlanNumOpen=AddPayPlan(isClosed:false);
				PayPlanNumClosed=AddPayPlan(isClosed:true);
				_listPayPlans=new[] { PayPlanNumOpen,PayPlanNumClosed }.Select(x => PayPlans.GetOne(x)).ToList();
				Add(new CreditCard { CCSource=CreditCardSource.XServer,XChargeToken=TOKEN,CCNumberMasked="XXXXXXXXXXXX1111",ChargeAmt=25.5,DateStart=DateTime.Today.AddMonths(-2),ChargeFrequency="0|1, 15",
					Procedures=CODE,PayPlanNum=PayPlanNumOpen,Note="Sample note",Zip="00000",Address="1 Example St",IsRecurringActive=true });
				Add(new CreditCard { CCSource=CreditCardSource.PayConnect,PayConnectToken="sample-token-2",CCNumberMasked="XXXXXXXXXXXX2222" });
				Add(new CreditCard { CCSource=CreditCardSource.None,CCNumberMasked="XXXXXXXXXXXX3333" });
				Add(new CreditCard { CCSource=CreditCardSource.XWebPortalLogin,XChargeToken="sample-token-3",CCNumberMasked="XXXXXXXXXXXX4444" });
			}

			private static void SetEnabled(bool isEnabled) {
				foreach(ProgramName programName in _arrayProgramNames) {
					OpenPmsDentalBusiness.Program program=Programs.GetCur(programName);
					program.Enabled=isEnabled;
					Crud.ProgramCrud.Update(program);
				}
				Cache.Refresh(InvalidType.Programs);
			}

			private static long AddPayPlan(bool isClosed) {
				long payPlanNum=Crud.PayPlanCrud.Insert(new PayPlan { PatNum=_patientEli.PatNum,Guarantor=_patientDora.PatNum,PayPlanDate=DateTime.Today.AddMonths(-3),IsClosed=isClosed });
				for(int i=0;i<2;i++) {
					Crud.PayPlanChargeCrud.Insert(new PayPlanCharge { PayPlanNum=payPlanNum,PatNum=_patientEli.PatNum,Guarantor=_patientDora.PatNum,ChargeDate=DateTime.Today.AddMonths(i),Principal=60,ProvNum=_provNum,
						ChargeType=PayPlanChargeType.Debit });
				}
				return payPlanNum;
			}

			private void Add(CreditCard creditCard) {
				creditCard.PatNum=_patientDora.PatNum;
				creditCard.CCExpiration=new DateTime(DateTime.Today.Year+3,5,1);
				creditCard.ItemOrder=3-ListCreditCards.Count;
				creditCard.CreditCardNum=Crud.CreditCardCrud.Insert(creditCard);
				ListCreditCards.Add(Crud.CreditCardCrud.SelectOne(creditCard.CreditCardNum));
			}

			///<summary>As getCreditCard and listCreditCards have them: no tokens.</summary>
			public void Store(LedgerApiKit ledgerApiKit) {
				foreach(CreditCard creditCard in ListCreditCards) {
					ledgerApiKit.StoreCard(creditCard);
					JsonObject jsonObject=ledgerApiKit.Api.Documents["/creditcards/"+creditCard.CreditCardNum];
					jsonObject["HasToken"]=creditCard.CCSource!=CreditCardSource.None;
					jsonObject["TokensFor"]=creditCard.CCSource==CreditCardSource.None ? new JsonArray() : new JsonArray(creditCard.PayConnectToken!="" ? "PayConnect" : creditCard.CCSource==CreditCardSource.XServer ? "XCharge"
						: "XWeb");
				}
			}

			public void Dispose() {
				ScratchDb.Connect(_dbName);
				ListCreditCards.ForEach(x => Crud.CreditCardCrud.Delete(x.CreditCardNum));
				foreach(long payPlanNum in new[] { PayPlanNumOpen,PayPlanNumClosed }) {
					PayPlanCharges.GetForPayPlan(payPlanNum).ForEach(x => Crud.PayPlanChargeCrud.Delete(x.PayPlanChargeNum));
					Crud.PayPlanCrud.Delete(payPlanNum);
				}
				_listPayPlans=new List<PayPlan>();
				SetEnabled(false);
			}
		}

		///<summary>The plans: the open one always, the closed one while a card pays it.</summary>
		private static JsonObject MakeCards(LedgerApiKit ledgerApiKit,Dictionary<string,string> dictQuery) {
			List<JsonObject> listCards=ledgerApiKit.Api.Documents.Where(x => x.Key.StartsWith("/creditcards/")).Select(x => x.Value.DeepClone().AsObject()).Where(x => x["PatNum"]!.ToJsonString()==dictQuery["PatNum"])
				.OrderByDescending(x => (int)x["ItemOrder"]!).ToList();
			HashSet<long> hashSetPayPlanNums=listCards.Select(x => (long?)x["PayPlanNum"]??0).ToHashSet();
			List<PayPlan> listPayPlans=_listPayPlans.FindAll(x => !x.IsClosed || hashSetPayPlanNums.Contains(x.PayPlanNum));
			return new JsonObject { ["Items"]=ScreenPractice.ToArray(listCards),["Patients"]=ScreenPractice.ToArray(new[] { ScreenPractice.ToNode(GetNames(_patientEli.PatNum)) }),
				["PayPlans"]=ScreenPractice.ToArray(listPayPlans.Select(x => ScreenPractice.ToNode(new AccountPayPlan { PayPlanNum=x.PayPlanNum,PatNum=x.PatNum,Guarantor=x.Guarantor,IsClosed=x.IsClosed,TotalCost=120,Type="Patient" }))),
				["Covers"]=new JsonObject { ["PatNums"]=new JsonArray(_patientDora.PatNum,_patientEli.PatNum) } };
		}

		private static string AskedForCards() {
			return "/creditcards?PatNum="+_patientDora.PatNum+"&WithPayPlans=true";
		}

		private static FormCreditCardEdit MakeEdit(CreditCard creditCard,bool isApi) {
			CreditCard creditCardShown=creditCard.Copy();
			if(isApi) {//as a list of the API gives it
				creditCardShown.XChargeToken="";
				creditCardShown.PayConnectToken="";
			}
			return new FormCreditCardEdit(_patientDora) { CreditCardCur=creditCardShown };
		}

		private static void WaitForCard(Form form) {
			WaitUntil(() => WindowRig.Get<ApiDialog<ApiListQuestion,SavedCards>>(form,"_apiDialog").IsFilled,"the window");
		}

		private static string ReadBoxes(Form form) {
			OpenPmsDental.UI.ComboBox comboPaymentPlans=WindowRig.Get<OpenPmsDental.UI.ComboBox>(form,"comboPaymentPlans");
			return string.Join("|",new[] { "textCardNumber","textAddress","textZip","textExpDate","textChargeAmt","textDateStart","textDateStop","textNote","textDayOfMonth" }.Select(x => WindowRig.Get<Control>(form,x).Text))
				+"|"+string.Join(",",Enumerable.Range(0,comboPaymentPlans.Items.Count).Select(x => comboPaymentPlans.Items.GetTextShowingAt(x)))+"|"+comboPaymentPlans.SelectedIndex;
		}
		#endregion The cards

		#region Credit Card Manage
		[TestMethod]
		public void CreditCardManage_IsTheSame_InOneCall() {
			using Cards cards=new Cards();
			List<string>[] arrayRows=new List<string>[2];
			for(int i=0;i<2;i++) {
				using Rig rig=new Rig(isApi:i==1);
				if(i==1) {
					cards.Store(rig.Kit!);
				}
				InWindow(() => new FormCreditCardManage(_patientDora),"FormCreditCardManage_Load",form => {
					GridOD grid=WindowRig.Get<GridOD>(form,"gridMain");
					if(i==1) {
						WaitUntil(() => grid.ListGridRows.Count>0,"the cards");
						Assert.AreEqual(AskedForCards(),rig.TakeAsked());
					}
					arrayRows[i]=GetRows(grid);
				});
			}
			CollectionAssert.AreEqual(arrayRows[0],arrayRows[1],"Database:\n"+string.Join("\n",arrayRows[0])+"\nAPI:\n"+string.Join("\n",arrayRows[1]));
			Assert.AreEqual(3,arrayRows[1].Count,"Without the portal's.");
			Assert.AreEqual(1,arrayRows[1].Count(x => x.StartsWith("XXXXXXXXXXXX2222") && x.Contains('X',StringComparison.Ordinal) && x.Split('|').Skip(1).Contains("X")),"The token's column.");
			Assert.IsFalse(arrayRows[1][2].Split('|').Skip(1).SkipLast(1).Contains("X"),"No token: "+arrayRows[1][2]);//the last column: Recurring Active
		}

		///<summary>One save with every card, the portal's after the others; its answer brings the list, with the same card selected.</summary>
		[TestMethod]
		public void CreditCardManage_Down_IsOneCall_AndKeepsTheCard() {
			using Cards cards=new Cards();
			using Rig rig=new Rig(isApi:true);
			cards.Store(rig.Kit!);
			rig.Kit!.Api.Serve(ApiOperations.SetCreditCardOrder,call => {
				List<long> listNums=call.Body["CreditCardNums"]!.AsArray().Select(x => (long)x!).ToList();
				listNums.ForEach(x => rig.Kit.Api.Documents["/creditcards/"+x]["ItemOrder"]=listNums.Count-1-listNums.IndexOf(x));
				rig.Practice.Change();
				return new JsonObject { ["Items"]=new JsonArray() };
			});
			InWindow(() => new FormCreditCardManage(_patientDora),"FormCreditCardManage_Load",form => {
				GridOD grid=WindowRig.Get<GridOD>(form,"gridMain");
				WaitUntil(() => grid.ListGridRows.Count==3,"the cards");
				rig.TakeAsked();
				grid.SetSelected(0,true);
				WindowRig.Call(form,"butDown_Click");
				WaitUntil(() => grid.GetSelectedIndex()==1,"the new order");
				CollectionAssert.AreEqual(new[] { 1,0,2,3 }.Select(x => cards.ListCreditCards[x].CreditCardNum).ToArray(),
					rig.Kit.GetBody()["CreditCardNums"]!.AsArray().Select(x => (long)x!).ToArray());
				StringAssert.StartsWith(GetRows(grid)[1],"XXXXXXXXXXXX1111");
				Assert.AreEqual("POST /creditcards/Order",rig.TakeAsked());
			});
		}

		///<summary>After a card was opened or added: the new one, the same one, or the first when it was deleted.</summary>
		[TestMethod]
		public void CreditCardManage_SelectsTheNewCard_OrTheFirst() {
			using Cards cards=new Cards();
			using Rig rig=new Rig(isApi:true);
			cards.Store(rig.Kit!);
			InWindow(() => new FormCreditCardManage(_patientDora),"FormCreditCardManage_Load",form => {
				GridOD grid=WindowRig.Get<GridOD>(form,"gridMain");
				WaitUntil(() => grid.ListGridRows.Count==3,"the cards");
				ApiListWindow<SavedCards> apiListWindow=WindowRig.Get<ApiListWindow<SavedCards>>(form,"_apiList");
				string SelectedAfter(int index,Action action) {
					grid.SetAll(false);
					grid.SetSelected(index,true);
					WindowRig.Set(form,"_hashSetNumsBefore",grid.ListGridRows.Select(x => ((CreditCard)x.Tag).CreditCardNum).ToHashSet());
					List<GridRow> listRowsBefore=grid.ListGridRows.ToList();
					using(apiListWindow.Saves()) {
						action();
					}
					WaitUntil(() => grid.ListGridRows.Count>0 && !ReferenceEquals(grid.ListGridRows[0],listRowsBefore[0]),"the list after the save");
					return string.Join(",",grid.SelectedTags<CreditCard>().Select(x => x.CCNumberMasked.Substring(12)));
				}
				CreditCard creditCardNew=new CreditCard { PatNum=_patientDora.PatNum,CCNumberMasked="XXXXXXXXXXXX5555",ChargeFrequency="",Procedures="" };
				Assert.AreEqual("5555",SelectedAfter(1,() => CreditCardSaves.Create(creditCardNew,null,Array.Empty<string>(),null)));
				CreditCard creditCardChanged=cards.ListCreditCards[1].Copy();
				creditCardChanged.Zip="00001";
				Assert.AreEqual("2222",SelectedAfter(1,() => CreditCardSaves.Update(creditCardChanged,cards.ListCreditCards[1],Array.Empty<string>(),null)));
				Assert.AreEqual("1111",SelectedAfter(1,() => CreditCardSaves.Delete(cards.ListCreditCards[1].Copy())));
			});
		}
		#endregion Credit Card Manage

		#region Edit Credit Card
		[TestMethod]
		public void EditCreditCard_IsTheSame_InOneCall() {
			using Cards cards=new Cards();
			string[] arrayBoxes=new string[2];
			for(int i=0;i<2;i++) {
				using Rig rig=new Rig(isApi:i==1);
				if(i==1) {
					cards.Store(rig.Kit!);
				}
				InWindow(() => MakeEdit(cards.ListCreditCards[0],isApi:i==1),"FormCreditCardEdit_Load",form => {
					if(i==1) {
						WaitForCard(form);
						Assert.AreEqual(AskedForCards(),rig.TakeAsked());
					}
					arrayBoxes[i]=ReadBoxes(form);
				});
			}
			Assert.AreEqual(arrayBoxes[0],arrayBoxes[1]);
			StringAssert.EndsWith(arrayBoxes[1],"|1, 15|None,120.00  Eli Sampleton|1");
		}

		///<summary>The card has come, and the definitions that its filling needs do not: the window closes, and Save cannot be reached.</summary>
		[TestMethod]
		public void EditCreditCard_WhoseFillingGetsNoAnswer_IsNotFilled_AndCloses() {
			using Cards cards=new Cards();
			using Rig rig=new Rig(isApi:true);
			cards.Store(rig.Kit!);
			using System.Threading.ManualResetEventSlim holdReads=new System.Threading.ManualResetEventSlim();
			rig.Practice.HoldReads=holdReads;
			List<Exception> listSaid=new List<Exception>();
			InWindow(() => MakeEdit(cards.ListCreditCards[0],isApi:true),"FormCreditCardEdit_Load",form => {
				Application.ThreadException+=(sender,e) => listSaid.Add(e.Exception);//of this thread, which ends with the test
				using ListsAway listsAway=new ListsAway(InvalidType.Defs,nameof(Defs));
				holdReads.Set();
				WaitUntil(() => form.DialogResult==DialogResult.Cancel,"the end of the window");
				Assert.IsFalse(WindowRig.Get<ApiDialog<ApiListQuestion,SavedCards>>(form,"_apiDialog").IsFilled);
				Assert.IsFalse(WindowRig.Get<Control>(form,"butSave").Enabled);
			});
			Assert.AreEqual(503,((ApiException)listSaid.Single()).Status);
		}

		///<summary>From the list the window asks nothing: it has the list's answer. A plan that the card pays stays in the box after it was closed; it was missing, and Save took it off the card.</summary>
		[TestMethod]
		public void EditCreditCard_FromTheList_AsksNothing_AndHasAClosedPlan() {
			using Cards cards=new Cards();
			using Rig rig=new Rig(isApi:true);
			cards.ListCreditCards[0].PayPlanNum=cards.PayPlanNumClosed;
			cards.Store(rig.Kit!);
			ApiListQuestion apiListQuestion=SavedCards.Ask(_patientDora.PatNum);
			SavedCards savedCards=SavedCards.Read(apiListQuestion,MakeCards(rig.Kit!,ScreenPractice.ReadQuery(AskedForCards().Split('?')[1])));
			rig.TakeAsked();
			InWindow(() => new FormCreditCardEdit(_patientDora) { CreditCardCur=savedCards.ListCreditCards[0].Copy(),SavedCardsRead=savedCards },"FormCreditCardEdit_Load",form => {
				OpenPmsDental.UI.ComboBox comboPaymentPlans=WindowRig.Get<OpenPmsDental.UI.ComboBox>(form,"comboPaymentPlans");
				Assert.AreEqual(3,comboPaymentPlans.Items.Count);
				Assert.AreEqual(savedCards.ListPayPlans.FindIndex(x => x.payPlanNum==cards.PayPlanNumClosed)+1,comboPaymentPlans.SelectedIndex);
				Assert.AreEqual("",rig.TakeAsked());
			});
		}

		///<summary>What the window has changed, and nothing else; the token stays out of it.</summary>
		[TestMethod]
		public void EditCreditCard_Save_SendsWhatWasChanged() {
			using Cards cards=new Cards();
			using Rig rig=new Rig(isApi:true);
			cards.Store(rig.Kit!);
			List<string> listMessages=InWindow(() => MakeEdit(cards.ListCreditCards[0],isApi:true),"FormCreditCardEdit_Load",form => {
				WaitForCard(form);
				rig.TakeAsked();
				WindowRig.Get<Control>(form,"textZip").Text="00002";
				WindowRig.Call(form,"butSave_Click");
				Assert.AreEqual(DialogResult.OK,form.DialogResult);
				string path="/creditcards/"+cards.ListCreditCards[0].CreditCardNum;
				Assert.AreEqual("{\"Zip\":\"00002\"}",rig.Kit!.GetBody().ToJsonString());
				Assert.IsFalse(rig.Kit.Server.GetRequests().Any(x => x.Body.Contains(TOKEN)));
				Assert.AreEqual(path+"\nPUT "+path,rig.TakeAsked());
			});
			Assert.AreEqual("",string.Join("\n",listMessages));
		}

		///<summary>With the reads alone through the API the card's own row is read for the card company. A card without a token needs none, and one that is gone is said.</summary>
		[TestMethod]
		public void EditCreditCard_TheTokenIsReadForTheCardCompanyOnly() {
			using Cards cards=new Cards();
			using Rig rig=new Rig(isApi:true);
			cards.Store(rig.Kit!);
			SavedCards savedCards=SavedCards.Read(SavedCards.Ask(_patientDora.PatNum),MakeCards(rig.Kit!,ScreenPractice.ReadQuery(AskedForCards().Split('?')[1])));
			Assert.IsTrue(savedCards.ListAll.TrueForAll(x => string.IsNullOrEmpty(x.XChargeToken) && string.IsNullOrEmpty(x.PayConnectToken) && string.IsNullOrEmpty(x.PaySimpleToken)));
			bool LoadTokens(FormCreditCardEdit formCreditCardEdit) => (bool)typeof(FormCreditCardEdit).GetMethod("Reads_LoadTokens",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic)!
				.Invoke(formCreditCardEdit,null)!;
			List<string> listMessages=WindowRig.Run(() => {
				using FormCreditCardEdit formCreditCardEdit=new FormCreditCardEdit(_patientDora) { CreditCardCur=savedCards.ListAll[0].Copy(),SavedCardsRead=savedCards };
				Assert.IsTrue(LoadTokens(formCreditCardEdit));
				Assert.AreEqual(TOKEN,formCreditCardEdit.CreditCardCur.XChargeToken);
				formCreditCardEdit.CreditCardCur=savedCards.ListAll[2].Copy();
				Crud.CreditCardCrud.Delete(cards.ListCreditCards[2].CreditCardNum);
				Assert.IsTrue(LoadTokens(formCreditCardEdit),"No token, nothing to read.");
				formCreditCardEdit.CreditCardCur=savedCards.ListAll[1].Copy();
				Crud.CreditCardCrud.Delete(cards.ListCreditCards[1].CreditCardNum);
				Assert.IsFalse(LoadTokens(formCreditCardEdit));
			});
			StringAssert.Contains(listMessages.Single(),"no longer exists");
		}

		///<summary>The question before a procedure is put on two cards, answered from the list as from the database.</summary>
		[TestMethod]
		public void AProcedureOnAnotherCard_IsFound() {
			using Cards cards=new Cards();
			using Rig rig=new Rig(isApi:true);
			cards.Store(rig.Kit!);
			SavedCards savedCards=SavedCards.Read(SavedCards.Ask(_patientDora.PatNum),MakeCards(rig.Kit!,ScreenPractice.ReadQuery(AskedForCards().Split('?')[1])));
			foreach((string procCode,int index,bool isExpected) in new[] { (CODE,1,true),(CODE,0,false),("T9999",1,false) }) {
				long creditCardNum=cards.ListCreditCards[index].CreditCardNum;
				Assert.AreEqual(isExpected,CreditCards.ProcLinkedToCard(_patientDora.PatNum,procCode,creditCardNum),procCode+" "+index);
				Assert.AreEqual(isExpected,savedCards.IsProcLinkedToOtherCard(procCode,creditCardNum),procCode+" "+index);
			}
		}
		#endregion Edit Credit Card

		#region The token of a run
		private static SavedCards ReadCards(LedgerApiKit ledgerApiKit) {
			return SavedCards.Read(SavedCards.Ask(_patientDora.PatNum),MakeCards(ledgerApiKit,ScreenPractice.ReadQuery(AskedForCards().Split('?')[1])));
		}

		private static CardRun StartOnCard(CreditCard creditCard,CreditCardSource creditCardSource,string kind) {
			return CardTransactionCalls.Start(new CardStart(kind,creditCardSource,0,25) { PatNum=_patientDora.PatNum,CreditCardNum=creditCard.CreditCardNum },null);
		}

		///<summary>Until its start a card has a mark for each token that there is, so that it is told apart from one without. The start brings the token of the company that is asked; without it the card can't be
		///run, and a void needs none.</summary>
		[TestMethod]
		public void ASavedCard_GetsItsTokenWithTheStart() {
			using Cards cards=new Cards();
			using Rig rig=new Rig(isApi:true);
			cards.Store(rig.Kit!);
			SavedCards savedCards=ReadCards(rig.Kit!);
			List<CreditCard> listMarked=savedCards.ListAll.ConvertAll(x => CardTokens.Mark(x,savedCards));
			CollectionAssert.AreEqual(savedCards.ListAll.ConvertAll(x => cards.ListCreditCards.Find(y => y.CreditCardNum==x.CreditCardNum)!.GetTokenString()),listMarked.ConvertAll(x => x.GetTokenString()));
			CreditCard creditCardXCharge=listMarked.Find(x => x.CreditCardNum==cards.ListCreditCards[0].CreditCardNum)!;
			CreditCard creditCardPayConnect=listMarked.Find(x => x.CreditCardNum==cards.ListCreditCards[1].CreditCardNum)!;
			Assert.AreEqual(CardTokens.ON_FILE,creditCardXCharge.XChargeToken);
			Assert.IsTrue(CardTokens.TryTake(creditCardXCharge.Copy(),StartOnCard(creditCardXCharge,CreditCardSource.XServer,CardKinds.Void)),"A void needs no token.");
			Assert.IsFalse(CardTokens.TryTake(creditCardXCharge,StartOnCard(creditCardXCharge,CreditCardSource.XServer,CardKinds.Refund)),"The answer has no card.");
			Assert.AreEqual("/XCACCOUNTID: ",CardTokens.Fill("/XCACCOUNTID:"+creditCardXCharge.XChargeToken+" ",creditCardXCharge.XChargeToken),"The mark goes to nobody.");
			Assert.AreEqual("",CardTokens.GetForResult(creditCardXCharge));
			CreditCard creditCardPaySimple=new CreditCard { CreditCardNum=creditCardXCharge.CreditCardNum,CCSource=CreditCardSource.PaySimple,PaySimpleToken=CardTokens.ON_FILE };
			Assert.IsFalse(CardTokens.TryTake(creditCardPaySimple,StartOnCard(creditCardPaySimple,CreditCardSource.PaySimple,CardKinds.Authorize)));
			Assert.IsTrue(CardTokens.TryTake(creditCardPaySimple,StartOnCard(creditCardPaySimple,CreditCardSource.PaySimple,CardKinds.Refund)),"PaySimple goes by the number of the payment.");
			Assert.IsTrue(CardTokens.TryTake(creditCardPaySimple,StartOnCard(creditCardPaySimple,CreditCardSource.PaySimpleACH,CardKinds.Authorize)),"The bank account was typed.");
			Assert.AreEqual("",creditCardPaySimple.PaySimpleToken);
			rig.Kit!.CardOfStart=new JsonObject { ["Token"]=TOKEN,["TokenExpiration"]="2030-05-31" };
			Assert.IsTrue(CardTokens.TryTake(creditCardXCharge,StartOnCard(creditCardXCharge,CreditCardSource.XServer,CardKinds.Authorize)));
			Assert.AreEqual("/XCACCOUNTID:"+TOKEN+" ",CardTokens.Fill("/XCACCOUNTID:"+CardTokens.ON_FILE+" ",creditCardXCharge.XChargeToken));
			//A card with the tokens of two companies: only that of the one that is asked
			creditCardPayConnect.XChargeToken=CardTokens.ON_FILE;
			Assert.IsTrue(CardTokens.TryTake(creditCardPayConnect,StartOnCard(creditCardPayConnect,CreditCardSource.PayConnect,CardKinds.Refund)));
			Assert.AreEqual(CardTokens.ON_FILE+" "+TOKEN+" 2030-05-31",creditCardPayConnect.XChargeToken+" "+creditCardPayConnect.PayConnectToken+" "+creditCardPayConnect.PayConnectTokenExp.ToString("yyyy-MM-dd"));
			Assert.AreEqual(TOKEN,CardTokens.GetForResult(creditCardPayConnect));
			Assert.IsTrue(CardTokens.TryTake(savedCards.ListAll.Find(x => x.CreditCardNum==cards.ListCreditCards[2].CreditCardNum)!,StartOnCard(cards.ListCreditCards[2],CreditCardSource.XServer,CardKinds.Sale)),
				"One without a token is typed or read by the company.");
		}

		///<summary>Edit Payment: the chosen card is a copy, so that its token stays out of the list; after the run the cards are read once, and the one that was run or saved is chosen.</summary>
		[TestMethod]
		public void EditPayment_RunsACard_WithoutItsRow() {
			using Cards cards=new Cards();
			using Owed owed=new Owed();
			using Rig rig=new Rig(isApi:true);
			cards.ListCreditCards.ForEach(x => x.PatNum=owed.PatientCur.PatNum);//in the API only: the database has them with Dora
			cards.Store(rig.Kit!);
			rig.Kit!.Api.Documents["/creditcards/"+cards.ListCreditCards[1].CreditCardNum]["IsTokenShared"]=true;
			ServePayment(rig,owed,0);
			Func<Dictionary<string,string>,JsonObject> funcWindow=rig.Practice.DictLists["/api/v1/payments/NewEdit"];
			rig.Practice.DictLists["/api/v1/payments/NewEdit"]=dictQuery => {
				JsonObject jsonObject=funcWindow(dictQuery);
				jsonObject["CreditCards"]=MakeCards(rig.Kit!,dictQuery)["Items"]!.DeepClone();
				return jsonObject;
			};
			InWindow(() => MakePayment(owed,0),"FormPayment_Load",form => {
				WaitUntil(() => GetDialog(form).IsFilled,"the window");
				rig.TakeAsked();
				OpenPmsDental.UI.ComboBox comboCreditCards=WindowRig.Get<OpenPmsDental.UI.ComboBox>(form,"comboCreditCards");
				comboCreditCards.SelectedIndex=0;
				CreditCard creditCard=(CreditCard)Invoke(form,"GetCardToRun")!;
				Assert.AreEqual(cards.ListCreditCards[0].CreditCardNum+" "+CardTokens.ON_FILE,creditCard.CreditCardNum+" "+creditCard.XChargeToken);
				Assert.AreNotSame(comboCreditCards.GetSelected<CreditCard>(),creditCard);
				Assert.IsFalse((bool)Invoke(form,"IsXChargeTokenShared",creditCard)!);
				Assert.IsTrue((bool)Invoke(form,"IsXChargeTokenShared",new CreditCard { CreditCardNum=cards.ListCreditCards[1].CreditCardNum,XChargeToken=CardTokens.ON_FILE })!);
				comboCreditCards.SelectedIndex=comboCreditCards.Items.Count-1;
				Assert.IsNull(Invoke(form,"GetCardToRun"),"New Card");
				Assert.AreEqual("",rig.TakeAsked(),"The window's answer has the cards.");
				Func<CreditCard,bool> funcIsCard=x => throw new InvalidOperationException("No token to compare");
				Invoke(form,"ShowCardsAfterRun",funcIsCard,cards.ListCreditCards[1].CreditCardNum);
				Assert.AreEqual("/creditcards?PatNum="+owed.PatientCur.PatNum+"&WithPayPlans=true",rig.TakeAsked());
				Assert.AreEqual(cards.ListCreditCards[1].CreditCardNum,comboCreditCards.GetSelected<CreditCard>().CreditCardNum);
				rig.Practice.IsDown=true;//the run is over all the same
				Invoke(form,"ShowCardsAfterRun",funcIsCard,cards.ListCreditCards[0].CreditCardNum);
				rig.Practice.IsDown=false;
				Assert.AreEqual(cards.ListCreditCards[1].CreditCardNum,comboCreditCards.GetSelected<CreditCard>().CreditCardNum);
			});
		}

		///<summary>The card that a question names as entered since.</summary>
		[TestMethod]
		public void OneSavedCard_IsReadByItsNumber() {
			using Cards cards=new Cards();
			using Rig rig=new Rig(isApi:true);
			cards.Store(rig.Kit!);
			CreditCard creditCard=SavedCards.ReadOne(cards.ListCreditCards[0].CreditCardNum)!;
			Assert.AreEqual("XXXXXXXXXXXX1111 25.5 XServer ",creditCard.CCNumberMasked+" "+creditCard.ChargeAmt.ToString("0.0")+" "+creditCard.CCSource+" "+creditCard.XChargeToken);
			Assert.AreEqual("/creditcards/"+creditCard.CreditCardNum,rig.TakeAsked());
			Assert.IsNull(SavedCards.ReadOne(999999));
		}
		///<summary>The server has the company change and remove the card: nothing here needs its token. What the company says no to stays as it was.</summary>
		[TestMethod]
		public void EditCreditCard_ACardOfGlobalPayments_IsChangedAndRemovedByTheServer() {
			using Cards cards=new Cards();
			using Rig rig=new Rig(isApi:true);
			cards.Store(rig.Kit!);
			string path="/creditcards/"+cards.ListCreditCards[0].CreditCardNum;
			rig.Kit!.Api.Documents[path]["CCSource"]="EdgeExpressCNP";
			rig.Kit.Api.Documents[path]["TokensFor"]=new JsonArray("GlobalPaymentsV1");
			SavedCards savedCards=ReadCards(rig.Kit);
			CreditCardSaves.FuncIsAtProcessorOverride=() => true;
			try {
				FormCreditCardEdit Make() => new FormCreditCardEdit(_patientDora) { CreditCardCur=savedCards.ListAll.Find(x => x.CreditCardNum==cards.ListCreditCards[0].CreditCardNum)!.Copy(),SavedCardsRead=savedCards };
				List<string> listMessages=InWindow(Make,"FormCreditCardEdit_Load",form => {
					rig.TakeAsked();
					WindowRig.Get<Control>(form,"textExpDate").Text="0631";
					WindowRig.Call(form,"butSave_Click");
					Assert.AreEqual(DialogResult.OK,form.DialogResult);
					Assert.AreEqual(path+"\nPUT "+path+"?AtProcessor=true",rig.TakeAsked());
				});
				Assert.AreEqual("",string.Join("\n",listMessages));
				listMessages=InWindow(Make,"FormCreditCardEdit_Load",form => {
					rig.Kit.Api.RefusalNext=ProceduresApiKit.Refused(409,CreditCardSaves.CodeProcessorRefused,"Synthetic words of the company.");
					Invoke(form,"DeleteThroughApi");
					Assert.AreEqual(DialogResult.None,form.DialogResult);
					rig.TakeAsked();
					Invoke(form,"DeleteThroughApi");
					Assert.AreEqual(DialogResult.OK,form.DialogResult);
					Assert.AreEqual(path+"\nDELETE "+path+"?AtProcessor=true",rig.TakeAsked());
				});
				StringAssert.Contains(listMessages.Single(),"Global Payments V1: ");
				StringAssert.Contains(listMessages.Single(),"Synthetic words of the company.");
			}
			finally {
				CreditCardSaves.FuncIsAtProcessorOverride=null;
			}
		}

		///<summary>For one start of X-Charge: its login and the token of this one card are one answer. A card that X-Charge doesn't hold is no reason to stop, any other refusal is.</summary>
		[TestMethod]
		public void EditCreditCard_XChargeIsAskedWithOneAnswerOfTheApi() {
			using Cards cards=new Cards();
			using Rig rig=new Rig(isApi:true);
			cards.Store(rig.Kit!);
			SavedCards savedCards=ReadCards(rig.Kit!);
			JsonObject jsonObjectAnswer=new JsonObject { ["ProgName"]="Xcharge",["ClinicNum"]=0,["UserName"]="shared",["Password"]="alpha-secret",["CardToken"]=TOKEN };
			string code="";
			rig.Kit!.Api.Serve(ApiOperations.ShowProgramLinkCredentials,call => code=="" ? jsonObjectAnswer.DeepClone() : throw new FakeSetupListsApi.Refusal(409,code,"Synthetic refusal."));
			List<string> listTold=new List<string>();
			ProgramLinkCredentialsL.FuncShowOverride=(program,clinicNum) => throw new InvalidOperationException("Not without the card");
			ProgramLinkCredentialsL.ActionMessageOverride=listTold.Add;
			try {
				List<string> listMessages=InWindow(() => new FormCreditCardEdit(_patientDora) { CreditCardCur=savedCards.ListAll.Find(x => x.CreditCardNum==cards.ListCreditCards[0].CreditCardNum)!.Copy(),SavedCardsRead=savedCards },
					"FormCreditCardEdit_Load",form =>
				{
					string Read() {
						object?[] arrayArguments=new object?[] { Programs.GetCur(ProgramName.Xcharge),null,null,null };
						object? isHeld=Invoke(form,"GetXChargeLogin",arrayArguments!);
						return (isHeld??"none")+" "+string.Join(" ",arrayArguments.Skip(1));
					}
					rig.TakeAsked();
					Assert.AreEqual("True shared alpha-secret "+TOKEN,Read());
					Assert.AreEqual("POST /programs/"+Programs.GetCur(ProgramName.Xcharge).ProgramNum+"/Credentials",rig.TakeAsked());
					foreach(string codeNotHeld in new[] { "no_token","other_source" }) {
						code=codeNotHeld;
						Assert.AreEqual("False   ",Read());
					}
					Assert.AreEqual(0,listTold.Count);
					code="link_off";
					Assert.AreEqual("none   ",Read());
					StringAssert.Contains(listTold.Single(),"Synthetic refusal.");
					code="";
					jsonObjectAnswer.Remove("CardToken");
					StringAssert.StartsWith(Read(),"none ","A server that doesn't tell the token yet.");
				});
				StringAssert.Contains(listMessages.Single(),"The card stays as it was.");
			}
			finally {
				ProgramLinkCredentialsL.FuncShowOverride=null;
				ProgramLinkCredentialsL.ActionMessageOverride=null;
			}
		}
		#endregion The token of a run
	}
}
