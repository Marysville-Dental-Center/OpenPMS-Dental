// READS-PAYMENTS, piece P5 (docs/port-notes/READS-PAYMENTS.md): the window of dynamic payment plans and Select Production, read once from the scratch database and once from the stand-in of the API: the same
// window, also for terms that are not saved, for which the program works out the schedule itself from what the answer had. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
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
using OpenPmsDentalBusiness.Api.Workflow;
using AccountEntry=OpenPmsDentalBusiness.AccountEntry;
using Crud=OpenPmsDentalBusiness.Crud;
using PayPlan=OpenPmsDentalBusiness.PayPlan;
using PayPlanCharge=OpenPmsDentalBusiness.PayPlanCharge;
using PayPlanLink=OpenPmsDentalBusiness.PayPlanLink;

namespace OpenPmsApi.Tests {
	public partial class LedgerListsTests {
		#region The plan
		private sealed partial class Owed {
			///<summary>Monthly 30 since 20 days ago, for ProcedureOld, ProcedurePlanned (150 of it) and the free adjustment: its first charge is made and has a payment of 12, and the charge of the next period but
			///one was deleted.</summary>
			public PayPlan AddDynamicPlan(DynamicPayPlanTPOptions dynamicPayPlanTPOptions=DynamicPayPlanTPOptions.TreatAsComplete) {
				PayPlan payPlan=AddPlan(new PayPlan { IsDynamic=true,DatePayPlanStart=DateTime.Today.AddDays(-20),ChargeFrequency=PayPlanFrequency.Monthly,PayAmt=30,DynamicPayPlanTPOption=dynamicPayPlanTPOptions,
					Note="A dynamic plan" },new[] {
						new PayPlanCharge { ChargeType=PayPlanChargeType.Debit,Principal=28,Interest=2,ChargeDate=DateTime.Today.AddDays(-20),LinkType=PayPlanLinkType.Procedure,FKey=ProcedureOld.ProcNum },
						new PayPlanCharge { ChargeType=PayPlanChargeType.Debit,Principal=5,ChargeDate=PayPlanEdit.CalcNextPeriodDate(DateTime.Today.AddDays(-20),2,PayPlanFrequency.Monthly),LinkType=PayPlanLinkType.Procedure,
							FKey=ProcedureOld.ProcNum } },
					new PayPlanLink { LinkType=PayPlanLinkType.Procedure,FKey=ProcedureOld.ProcNum },new PayPlanLink { LinkType=PayPlanLinkType.Procedure,FKey=ProcedurePlanned.ProcNum,AmountOverride=150 },
					new PayPlanLink { LinkType=PayPlanLinkType.Adjustment,FKey=AdjNumFree });
				List<PayPlanCharge> listPayPlanCharges=PayPlanCharges.GetForPayPlan(payPlan.PayPlanNum);
				PayPlanCharge payPlanChargeDeleted=listPayPlanCharges.Find(x => x.Principal==5)!;
				Add(payPlan.PayPlanNum,x => PayPlanPeriodsSkipped.DeleteForPayPlan(x));
				PayPlanPeriodsSkipped.MarkForCharges(new List<long> { payPlanChargeDeleted.PayPlanChargeNum });
				Crud.PayPlanChargeCrud.Delete(payPlanChargeDeleted.PayPlanChargeNum);
				PaySplit paySplit=AddSplit(AddPayment(12,payType:1),12,0,_provNum);
				paySplit.PayPlanNum=payPlan.PayPlanNum;
				paySplit.PayPlanChargeNum=listPayPlanCharges.Find(x => x.Principal==28)!.PayPlanChargeNum;
				paySplit.PayPlanDebitType=PayPlanDebitTypes.Principal;
				Crud.PaySplitCrud.Update(paySplit);
				return payPlan;
			}
		}

		private static void AddDynamicParts(JsonObject jsonObject,PayPlan payPlan) {
			DynamicPaymentPlanModuleData dynamicPaymentPlanModuleData=PayPlanEdit.GetDynamicPaymentPlanModuleData(payPlan);
			jsonObject["Production"]=ScreenPractice.ToArray(dynamicPaymentPlanModuleData.ListPayPlanProductionEntries.Select(x => ScreenPractice.ToNode(new PayPlanProduction { PayPlanLinkNum=x.LinkedCredit.PayPlanLinkNum,
				LinkType=x.LinkType.ToString(),FKey=x.PriKey,PatNum=x.PatNum,DateCredit=ToDay(x.CreditDate),DateProduction=ToDay(x.ProductionDate),ProvNum=x.ProvNum,ClinicNum=x.ClinicNum,
				CodeNum=(x.ProductionTag as Procedure)?.CodeNum,ToothNum=(x.ProductionTag as Procedure)?.ToothNum??"",AdjType=(x.ProductionTag as Adjustment)?.AdjType,Amount=x.AmountOriginal,
				AmountOverride=x.AmountOverride==0 ? (decimal?)null : x.AmountOverride })));
			jsonObject["Projected"]=ScreenPractice.ToArray(GetToCome(dynamicPaymentPlanModuleData).Select(x => ScreenPractice.ToNode(new ApiPayPlanCharge { PayPlanNum=payPlan.PayPlanNum,ChargeType="Debit",
				ChargeDate=ToDay(x.ChargeDate),Principal=(decimal)x.Principal,Interest=(decimal)x.Interest,ProvNum=x.ProvNum,ClinicNum=x.ClinicNum,FKey=x.FKey,LinkType=x.LinkType.ToString() })));
		}

		private static List<PayPlanCharge> GetToCome(DynamicPaymentPlanModuleData dynamicPaymentPlanModuleData) {
			return dynamicPaymentPlanModuleData.ListPayPlanChargesExpected.FindAll(x => x.PayPlanChargeNum==0);
		}

		private static void ServeProcedures(Rig rig,Owed owed) {
			rig.Kit!.Api.Documents["/procedurelogs"]=new JsonObject { ["Items"]=ScreenPractice.ToArray(new[] { owed.ProcedureOld,owed.ProcedureNew,owed.ProcedurePlanned }
				.Select(x => ApiRowValues.ToJson(ApiRowTables.Get<Procedure>(),x))),["Next"]=null };
		}
		#endregion The plan

		#region Both ways
		private static object? Invoke(object window,string name,params object[] arrayArguments) {
			return window.GetType().GetMethod(name,BindingFlags.Instance|BindingFlags.NonPublic)!.Invoke(window,arrayArguments);
		}

		private static ApiDialog<PayPlanEditQuestion,PayPlanEditData> GetDialog(FormPayPlanDynamic form) {
			return WindowRig.Get<ApiDialog<PayPlanEditQuestion,PayPlanEditData>>(form,"_apiDialog");
		}

		private static DynamicPaymentPlanModuleData GetModule(FormPayPlanDynamic form) {
			return WindowRig.Get<DynamicPaymentPlanModuleData>(form,"_dynamicPaymentPlanData");
		}

		///<summary>The charges to come of a stored plan are the API's in both ways: without it the window that reads the database is given what the database's calculation says.</summary>
		private static void GiveProjection(FormPayPlanDynamic form) {
			DynamicPaymentPlanModuleData dynamicPaymentPlanModuleData=GetModule(form);
			if(dynamicPaymentPlanModuleData.PayPlan.IsNew) {
				return;
			}
			WindowRig.Set(form,"_payPlanProjection",PayPlanProjection.MakeRead(GetToCome(PayPlanEdit.GetDynamicPaymentPlanModuleData(dynamicPaymentPlanModuleData.PayPlan))));
			Invoke(form,"FillCharges",true,false);
			Invoke(form,"FillProduction");
		}

		private static void OpenDynamic(Rig rig,bool isApi,FormPayPlanDynamic form) {
			if(!isApi) {
				GiveProjection(form);
				return;
			}
			WaitUntil(() => GetDialog(form).IsFilled,"the window");
			Pump();
		}

		///<summary>The window both ways, after what is done in it.</summary>
		private static List<string> CompareDynamic(Owed owed,Func<PayPlan> funcGetPlan,Action<FormPayPlanDynamic>? action,params string[] arrayAsked) {
			List<string>[] arrayLines=new List<string>[2];
			List<string> listMessagesDatabase=new List<string>();
			for(int i=0;i<2;i++) {
				using Rig rig=new Rig(isApi:i==1);
				PayPlan payPlan=ListsPractice.FromDatabase(funcGetPlan);
				if(i==1) {
					ServePlan(rig,owed.PatientCur,payPlan);
					ServeProcedures(rig,owed);
					ServeCharges(rig,owed.PatientCur);
				}
				List<string> listMessages=InWindow(() => new FormPayPlanDynamic(payPlan),"FormPayPlanDynamic_Load",form => {
					OpenDynamic(rig,i==1,form);
					arrayLines[i]=AdjustmentEditTests.Describe(form);
					WindowRig.Get<OpenPmsDental.UI.CheckBox>(form,"checkUngrouped").Checked=true;
					WindowRig.Get<OpenPmsDental.UI.CheckBox>(form,"checkShowAttachedPnI").Checked=true;
					Invoke(form,"FillCharges",true,false);
					Invoke(form,"FillProduction");
					arrayLines[i].AddRange(AdjustmentEditTests.Describe(form).Select(x => "ungrouped "+x));
					if(action!=null) {
						action(form);
						arrayLines[i].AddRange(AdjustmentEditTests.Describe(form).Select(x => "then "+x));
					}
					if(i==1) {
						Assert.AreEqual(string.Join("\n",arrayAsked),rig.TakeAsked());
					}
				});
				if(i==0) {
					listMessagesDatabase=listMessages;//also that the charges due cannot be issued without the API
				}
				else {
					Assert.AreEqual("",string.Join("\n",listMessages.Except(listMessagesDatabase)));
				}
			}
			AdjustmentEditTests.AssertSame(arrayLines);
			return arrayLines[1];
		}

		private static string[] GetAsked(Owed owed,PayPlan payPlan) {
			return new[] { "/payplans/"+payPlan.PayPlanNum+"/Edit","/procedurelogs?ProcNums="+string.Join(",",new[] { owed.ProcedureOld.ProcNum,owed.ProcedurePlanned.ProcNum })+"&Limit=1000" };
		}

		private static List<PayPlanCharge> GetCharges(FormPayPlanDynamic form) {
			return GetModule(form).ListPayPlanChargesExpected;
		}

		private static string DescribeCharges(FormPayPlanDynamic form) {
			return string.Join("\n",GetCharges(form).Select(x => x.ChargeDate.ToString("yyyy-MM-dd")+" "+x.Principal.ToString("n2")+" "+x.Interest.ToString("n2")));
		}

		[TestMethod]
		public void ADynamicPlan_IsTheSameWindow() {
			using Owed owed=new Owed();
			PayPlan payPlan=owed.AddDynamicPlan();
			DateTime dateSkipped=PayPlanPeriodsSkipped.GetDates(payPlan.PayPlanNum).Single();
			List<string> listLines=CompareDynamic(owed,() => PayPlans.GetOne(payPlan.PayPlanNum),form => {
				Assert.IsFalse(GetCharges(form).Exists(x => x.ChargeDate==dateSkipped),"No charge for the period whose charge was deleted.");
			},GetAsked(owed,payPlan));
			Assert.IsTrue(listLines.Contains("textAmtPaid=12.00") || listLines.Exists(x => x.StartsWith("textAmtPaid=12.00")),string.Join("\n",listLines));
			Assert.IsTrue(listLines.Exists(x => x.Contains("Procedure Status: TP")),"Whether it is completed comes with the procedures.");
		}

		///<summary>For a schedule that is made without the plan's window, such as that of a sheet: from the answer for the window, as they have no list of their own.</summary>
		[TestMethod]
		public void ThePeriodsSkipped_AreInThePlansAnswer() {
			using Owed owed=new Owed();
			PayPlan payPlan=owed.AddDynamicPlan();
			List<DateTime> listDates=PayPlanPeriodsSkipped.GetDates(payPlan.PayPlanNum);
			Assert.AreEqual(1,listDates.Count);
			using Rig rig=new Rig(isApi:true);
			ListsPractice.FromDatabase(() => ServePlan(rig,owed.PatientCur,payPlan));
			ServeProcedures(rig,owed);
			CollectionAssert.AreEqual(listDates,PayPlanPeriodsSkipped.GetDates(payPlan.PayPlanNum));
			StringAssert.StartsWith(rig.TakeAsked(),"/payplans/"+payPlan.PayPlanNum+"/Edit");
		}

		///<summary>Terms that are typed and not saved: the program's own schedule, without the period that was skipped.</summary>
		[TestMethod]
		public void OtherTermsOfADynamicPlan_GiveTheSameSchedule_WithNothingMoreAsked() {
			using Owed owed=new Owed();
			foreach(DynamicPayPlanTPOptions dynamicPayPlanTPOptions in new[] { DynamicPayPlanTPOptions.TreatAsComplete,DynamicPayPlanTPOptions.AwaitComplete }) {
				PayPlan payPlan=owed.AddDynamicPlan(dynamicPayPlanTPOptions);
				DateTime dateSkipped=PayPlanPeriodsSkipped.GetDates(payPlan.PayPlanNum).Single();
				string chargesBefore="";
				CompareDynamic(owed,() => PayPlans.GetOne(payPlan.PayPlanNum),form => {
					chargesBefore=DescribeCharges(form);
					WindowRig.Get<Control>(form,"textPeriodPayment").Text="17.00";
					Invoke(form,"FillCharges",true,false);
					Invoke(form,"FillProduction");
					Assert.AreNotEqual(chargesBefore,DescribeCharges(form));
					Assert.IsFalse(GetCharges(form).Exists(x => x.ChargeDate==dateSkipped));
				},GetAsked(owed,payPlan));
				Crud.PayPlanLinkCrud.DeleteMany(PayPlanLinks.GetListForPayplan(payPlan.PayPlanNum).Select(x => x.PayPlanLinkNum).ToList());
			}
		}

		///<summary>A new plan with a down payment, for what Select Production offers.</summary>
		[TestMethod]
		public void ANewDynamicPlan_WithProductionThatIsOnNoPlan_GivesTheSameSchedule() {
			using Owed owed=new Owed();
			List<string>[] arrayProduction=new List<string>[2];
			int count=0;
			List<string> listLines=CompareDynamic(owed,() => new PayPlan { IsNew=true,IsDynamic=true,PatNum=owed.PatientCur.PatNum,Guarantor=owed.PatientCur.PatNum,PayPlanDate=DateTime.Today,Note="" },form => {
				bool isApi=count==1;
				List<AccountEntry> listAccountEntries=new List<AccountEntry>();
				using(FormProdSelect formProdSelect=new FormProdSelect(GetModule(form))) {
					Assert.AreNotEqual(IntPtr.Zero,formProdSelect.Handle);
					WindowRig.Call(formProdSelect,"FormProdSelect_Load");
					GridOD grid=WindowRig.Get<GridOD>(formProdSelect,"gridProduction");
					WaitUntil(() => grid.ListGridRows.Count>0,"the production");
					arrayProduction[count]=AdjustmentEditTests.Describe(formProdSelect);
					grid.SetAll(true);
					listAccountEntries=grid.SelectedTags<AccountEntry>();
				}
				count++;
				Invoke(form,"AddProcedures",listAccountEntries);
				WindowRig.Get<Control>(form,"textPeriodPayment").Text="40.00";
				WindowRig.Get<Control>(form,"textDownPayment").Text="25.00";
				Invoke(form,"FillCharges",true,false);
				Invoke(form,"FillProduction");
				Assert.IsTrue(GetCharges(form).Exists(x => x.IsDownPayment) && GetCharges(form).Exists(x => !x.IsDownPayment));
			},"/payplans/NewEdit?PatNum="+owed.PatientCur.PatNum,"/accountmodules/"+owed.PatientCur.PatNum+"/Charges?Transfer=true&Planned=true&Offsetting=false&Unattached=true");
			AdjustmentEditTests.AssertSame(arrayProduction);
			Assert.AreEqual(4,arrayProduction[1].Count(x => x.StartsWith("gridProduction[")),string.Join("\n",arrayProduction[1]));
			Assert.AreNotEqual(0,listLines.Count);
		}
		#endregion Both ways

		#region Saves and later answers
		private static void InDynamic(Owed owed,PayPlan payPlan,Rig rig,Action<FormPayPlanDynamic> action) {
			InDynamicSaying(owed,payPlan,rig,action);
		}

		///<summary>Returns the messages.</summary>
		private static List<string> InDynamicSaying(Owed owed,PayPlan payPlan,Rig rig,Action<FormPayPlanDynamic> action) {
			ServePlan(rig,owed.PatientCur,payPlan);
			ServeProcedures(rig,owed);
			return InWindow(() => new FormPayPlanDynamic(ListsPractice.FromDatabase(() => PayPlans.GetOne(payPlan.PayPlanNum))),"FormPayPlanDynamic_Load",form => {
				OpenDynamic(rig,isApi:true,form);
				rig.TakeAsked();
				action(form);
			});
		}

		///<summary>Save asks nothing before and nothing after: the window closes.</summary>
		[TestMethod]
		public void ADynamicPlansSave_AndDelete_AreOneRequest() {
			using Owed owed=new Owed();
			PayPlan payPlan=owed.AddDynamicPlan();
			foreach(string method in new[] { "butSave_Click","butDelete_Click" }) {
				using Rig rig=new Rig(isApi:true);
				InDynamic(owed,payPlan,rig,form => {
					WindowRig.Get<Control>(form,"textNote").Text="Another note";
					WindowRig.Call(form,method);
					Assert.AreEqual(DialogResult.OK,form.DialogResult);
					Pump();
					string asked=rig.TakeAsked();
					Assert.IsFalse(asked.Contains("\n") || asked.StartsWith("/"),"One request, and it is the save: "+asked);
				});
			}
		}

		///<summary>Save of the terms, after which the window stays: it shows what was stored.</summary>
		[TestMethod]
		public void SavedTermsOfADynamicPlan_AreReadAgain() {
			using Owed owed=new Owed();
			PayPlan payPlan=owed.AddDynamicPlan();
			using Rig rig=new Rig(isApi:true);
			InDynamic(owed,payPlan,rig,form => {
				WindowRig.Get<Control>(form,"textNote").Text="Another note";
				WindowRig.Call(form,"ButSaveTerms_Click");
				string[] arrayAsked=rig.TakeAsked().Split('\n');
				Assert.IsFalse(arrayAsked[0].StartsWith("/"),"First the save: "+string.Join("\n",arrayAsked));
				Assert.AreEqual("/payplans/"+payPlan.PayPlanNum+"/Edit",arrayAsked[1]);
				Assert.AreEqual(FakeSetupListsApi.ETagOf(rig.Kit!.Api.Documents[WholePlan(payPlan.PayPlanNum)]),WindowRig.Get<string>(form,"_eTagShown"),"The next save has this version.");
			});
		}

		///<summary>Production is chosen and saved, as by Sign and Print, and the plan cannot be read again: the next Save goes too. It took the window's own production for a colleague's.</summary>
		[TestMethod]
		public void ADynamicPlanSavedTwice_WithoutAnAnswerBetween_KnowsItsOwnProduction() {
			using Owed owed=new Owed();
			PayPlan payPlan=owed.AddDynamicPlan();
			using Rig rig=new Rig(isApi:true);
			List<string> listMessages=InDynamicSaying(owed,payPlan,rig,form => {
				Invoke(form,"AddProcedures",new List<AccountEntry> { new AccountEntry(owed.ProcedureNew) { AmountEnd=20 } });
				foreach(string note in new[] { "The first save","The second save" }) {
					WindowRig.Get<Control>(form,"textNote").Text=note;
					WindowRig.Set(form,"_createdSchedule",true);//else it asks for Create Schedule first
					Assert.IsTrue((bool)Invoke(form,"SaveData",false,true)!,note);//what is read after it does not come
					Assert.IsTrue(GetModule(form).ListPayPlanLinks.TrueForAll(x => x.PayPlanLinkNum!=0));
					Assert.IsTrue(GetModule(form).ListPayPlanProductionEntries.TrueForAll(x => x.LinkedCredit.PayPlanLinkNum!=0));
				}
				Assert.HasCount(4,rig.Kit!.Api.Documents[WholePlan(payPlan.PayPlanNum)]["Links"]!.AsArray());
			});
			Assert.IsFalse(string.Join("\n",listMessages).Contains("changed on another computer"),string.Join("\n",listMessages));
		}

		///<summary>While production is chosen that is not saved, a later answer brings what was paid, and leaves the production.</summary>
		[TestMethod]
		public void ALaterPaymentOnADynamicPlan_LeavesProductionThatIsNotSaved() {
			using Owed owed=new Owed();
			PayPlan payPlan=owed.AddDynamicPlan();
			using Rig rig=new Rig(isApi:true);
			InDynamic(owed,payPlan,rig,form => {
				Invoke(form,"AddProcedures",new List<AccountEntry> { new AccountEntry(owed.ProcedureNew) { AmountEnd=20 } });
				PaySplit paySplit=owed.AddSplit(owed.AddPayment(4,payType:1),4,0,_provNum);
				paySplit.PayPlanNum=payPlan.PayPlanNum;
				Crud.PaySplitCrud.Update(paySplit);
				GetDialog(form).Ask(PayPlanEditQuestion.For(payPlan),isAnew:true);
				WaitUntil(() => WindowRig.Get<Control>(form,"textAmtPaid").Text=="16.00","the payment");
				Assert.AreEqual(4,GetModule(form).ListPayPlanProductionEntries.Count);
				Assert.AreEqual(4,GetModule(form).ListPayPlanLinks.Count);
			});
		}

		///<summary>A later answer waits while an amount is typed into the production: it would draw the list anew, and what is typed would be gone.</summary>
		[TestMethod]
		public void ALaterAnswer_WaitsForTheAmountThatIsTyped() {
			using Owed owed=new Owed();
			PayPlan payPlan=owed.AddDynamicPlan();
			using Rig rig=new Rig(isApi:true);
			InDynamic(owed,payPlan,rig,form => {
				GridOD grid=WindowRig.Get<GridOD>(form,"gridLinkedProduction");
				int row=grid.ListGridRows.FindIndex(x => x.Tag is PayPlanProductionEntry payPlanProductionEntry && payPlanProductionEntry.PriKey==owed.ProcedurePlanned.ProcNum);
				int col=grid.Columns.Count-1;
				void Raise(string name) {
					object? handler=typeof(GridOD).GetField(name,BindingFlags.Instance|BindingFlags.NonPublic)!.GetValue(grid);
					Assert.IsNotNull(handler,name);
					((Delegate)handler!).DynamicInvoke(grid,new ODGridClickEventArgs(col,row,MouseButtons.None));
				}
				Raise("CellEnter");
				grid.ListGridRows[row].Cells[col].Text="140.00";
				PaySplit paySplit=owed.AddSplit(owed.AddPayment(4,payType:1),4,0,_provNum);
				paySplit.PayPlanNum=payPlan.PayPlanNum;
				Crud.PaySplitCrud.Update(paySplit);
				rig.TakeAsked();
				GetDialog(form).Ask(PayPlanEditQuestion.For(payPlan),isAnew:true);
				string asked="";
				WaitUntil(() => (asked+=rig.TakeAsked()).Contains("/procedurelogs?"),"the answer");
				Pump();
				Assert.AreEqual("12.00",WindowRig.Get<Control>(form,"textAmtPaid").Text);
				Assert.AreEqual("140.00",grid.ListGridRows[row].Cells[col].Text);
				Raise("CellLeave");
				WaitUntil(() => WindowRig.Get<Control>(form,"textAmtPaid").Text=="16.00","the payment");
				Assert.AreEqual(140m,GetModule(form).ListPayPlanProductionEntries.Single(x => x.PriKey==owed.ProcedurePlanned.ProcNum).AmountOverride);
			});
		}

		///<summary>An override that a colleague changes comes into the window while none is typed here. With one typed here it stays, and Save says it instead of writing over the colleague's.</summary>
		[TestMethod]
		public void AnOverrideThatSomebodyElseChanges_IsShown_OrSaidAtTheSave() {
			using Owed owed=new Owed();
			PayPlan payPlan=owed.AddDynamicPlan();
			using Rig rig=new Rig(isApi:true);
			List<string> listMessages=InDynamicSaying(owed,payPlan,rig,form => {
				GridOD grid=WindowRig.Get<GridOD>(form,"gridLinkedProduction");
				decimal GetOverride() => GetModule(form).ListPayPlanProductionEntries.Single(x => x.PriKey==owed.ProcedurePlanned.ProcNum).AmountOverride;
				void SomebodySets(double amountOverride) {
					PayPlanLink payPlanLink=ListsPractice.FromDatabase(() => PayPlanLinks.GetListForPayplan(payPlan.PayPlanNum)).Single(x => x.FKey==owed.ProcedurePlanned.ProcNum);
					payPlanLink.AmountOverride=amountOverride;
					Crud.PayPlanLinkCrud.Update(payPlanLink);
					ServePlan(rig,owed.PatientCur,payPlan);
					GetDialog(form).Ask(PayPlanEditQuestion.For(payPlan),isAnew:true);
				}
				SomebodySets(140);
				WaitUntil(() => GetOverride()==140m,"the colleague's amount");
				int row=grid.ListGridRows.FindIndex(x => x.Tag is PayPlanProductionEntry payPlanProductionEntry && payPlanProductionEntry.PriKey==owed.ProcedurePlanned.ProcNum);
				int col=grid.Columns.Count-1;
				grid.ListGridRows[row].Cells[col].Text="130.00";
				Invoke(form,"gridLinkedProduction_CellLeave",grid,new ODGridClickEventArgs(col,row,MouseButtons.None));
				PayPlanEditData payPlanEditData=GetDialog(form).Data!;
				SomebodySets(120);
				WaitUntil(() => GetDialog(form).Data!=payPlanEditData,"the next answer");
				Pump();
				Assert.AreEqual(130m,GetOverride(),"What is typed stays.");
				WindowRig.Set(form,"_createdSchedule",true);//else it asks for Create Schedule first
				WindowRig.Call(form,"butSave_Click");
				Assert.AreEqual(DialogResult.None,form.DialogResult);
				JsonNode? jsonNodeLink=rig.Kit!.Api.Documents[WholePlan(payPlan.PayPlanNum)]["Links"]!.AsArray().Single(x => owed.ProcedurePlanned.ProcNum==(long)x!["FKey"]!);
				Assert.AreEqual(120d,double.Parse(jsonNodeLink!["AmountOverride"]!.ToJsonString(),System.Globalization.CultureInfo.InvariantCulture));
			});
			StringAssert.Contains(string.Join("\n",listMessages),"Amount Override: 120.00 now, 130.00 in this window");
		}

		///<summary>A mistyped override counted as 0, which takes the override away: the total and the charges changed without a word. An empty one still takes it away.</summary>
		[TestMethod]
		public void AMistypedOverride_IsSaid_AndChangesNothing() {
			using Owed owed=new Owed();
			PayPlan payPlan=owed.AddDynamicPlan();
			using Rig rig=new Rig(isApi:true);
			List<string> listMessages=InDynamicSaying(owed,payPlan,rig,form => {
				GridOD grid=WindowRig.Get<GridOD>(form,"gridLinkedProduction");
				int col=grid.Columns.Count-1;
				PayPlanProductionEntry GetEntry() => GetModule(form).ListPayPlanProductionEntries.Single(x => x.PriKey==owed.ProcedurePlanned.ProcNum);
				void Type(string text) {
					int row=grid.ListGridRows.FindIndex(x => x.Tag is PayPlanProductionEntry payPlanProductionEntry && payPlanProductionEntry.PriKey==owed.ProcedurePlanned.ProcNum);
					grid.ListGridRows[row].Cells[col].Text=text;
					Invoke(form,"gridLinkedProduction_CellLeave",grid,new ODGridClickEventArgs(col,row,MouseButtons.None));
					Pump();
				}
				string total=WindowRig.Get<Control>(form,"textTotalPrincipal").Text;
				Assert.AreEqual(150m,GetEntry().AmountOverride);
				Type("2O0");
				Assert.AreEqual(150m,GetEntry().AmountOverride);
				Assert.AreEqual(total,WindowRig.Get<Control>(form,"textTotalPrincipal").Text);
				Assert.IsFalse(grid.ListGridRows.Exists(x => x.Cells[col].Text=="2O0"),"The stored one is shown again.");
				Type("");
				Assert.AreEqual(0m,GetEntry().AmountOverride);
			});
			Assert.AreEqual(1,listMessages.Count(x => x.Contains("The amount override is not a number, so it was not changed.")),string.Join("\n",listMessages));
		}

		///<summary>A charge that was paid since the window read it is not deleted, and the window says so.</summary>
		[TestMethod]
		public void AChargePaidMeanwhile_IsNotDeleted_AndTheWindowSaysSo() {
			using Owed owed=new Owed();
			PayPlan payPlan=owed.AddDynamicPlan();
			long payPlanChargeNum=PayPlanCharges.GetForPayPlan(payPlan.PayPlanNum).Single().PayPlanChargeNum;
			foreach(PaySplit paySplit in PaySplits.GetForPayPlans(new List<long> { payPlan.PayPlanNum })) {//as the window reads it, before the payment is on the charge
				paySplit.PayPlanChargeNum=0;
				Crud.PaySplitCrud.Update(paySplit);
			}
			using Rig rig=new Rig(isApi:true);
			List<string> listMessages=InDynamicSaying(owed,payPlan,rig,form => {
				rig.Kit!.Api.Serve(ApiOperations.DeletePayPlanCharges,call => new JsonObject { ["Deleted"]=new JsonArray(),
					["NotDeleted"]=new JsonArray(new JsonObject { ["PayPlanChargeNum"]=payPlanChargeNum,["Reason"]="HasPayment" }) });
				GridOD grid=WindowRig.Get<GridOD>(form,"gridCharges");
				grid.SetSelected(grid.ListGridRows.FindIndex(x => x.Tag is DynamicPayPlanRowData dynamicPayPlanRowData && dynamicPayPlanRowData.ListPayPlanChargeNums.Contains(payPlanChargeNum)),true);
				WindowRig.Call(form,"gridCharges_RightClickDelete");
				StringAssert.Contains(rig.TakeAsked(),"POST /payplancharges/Delete");
			});
			StringAssert.Contains(string.Join("\n",listMessages),"The selected charge couldn't be deleted.");
		}

		///<summary>What is due is issued by the API. When it cannot, staff are told, and the plan opens as it is.</summary>
		[TestMethod]
		public void ADynamicPlanWithChargesDue_OpensAlsoWhenTheyCannotBeIssued() {
			using Owed owed=new Owed();
			PayPlan payPlan=owed.AddDynamicPlan();
			using Rig rig=new Rig(isApi:true);
			ServePlan(rig,owed.PatientCur,payPlan);
			ServeProcedures(rig,owed);
			rig.Practice.DictLists[PathPlan(payPlan.PayPlanNum)]=dictQuery => {
				JsonObject jsonObject=MakePlanWindow(rig,owed.PatientCur,payPlan.PayPlanNum);
				jsonObject["ChargesDue"]=true;
				return jsonObject;
			};
			List<string> listMessages=InWindow(() => new FormPayPlanDynamic(ListsPractice.FromDatabase(() => PayPlans.GetOne(payPlan.PayPlanNum))),"FormPayPlanDynamic_Load",form => {
				OpenDynamic(rig,isApi:true,form);
				Assert.AreEqual(3,GetModule(form).ListPayPlanProductionEntries.Count);
			});
			StringAssert.Contains(listMessages.Single(),"The plan opens with the charges it has.");
		}

		///<summary>Add Charge got no answer, and the charge is there: the button does not offer the next one as if it were the same.</summary>
		[TestMethod]
		public void AddCharge_AfterNoAnswer_SaysThatTheChargeIsThere() {
			using Owed owed=new Owed();
			PayPlan payPlan=owed.AddDynamicPlan();
			using Rig rig=new Rig(isApi:true);
			DateTime dateLost=default;
			List<string> listMessages=InDynamicSaying(owed,payPlan,rig,form => {
				PayPlanCharge payPlanCharge=GetCharges(form).OrderBy(x => x.ChargeDate).First(x => x.PayPlanChargeNum==0);
				dateLost=payPlanCharge.ChargeDate;
				rig.Kit!.Api.Serve(ApiOperations.IssueNextPayPlanCharge,call => {
					PayPlanCharge payPlanChargeStored=payPlanCharge.Copy();
					payPlanChargeStored.PayPlanChargeNum=Crud.PayPlanChargeCrud.Insert(payPlanChargeStored);
					ServePlan(rig,owed.PatientCur,payPlan);
					return rig.Kit!.Api.Documents[WholePlan(payPlan.PayPlanNum)].DeepClone();
				},call => WholePlan(payPlan.PayPlanNum));
				rig.Kit!.Api.CountAnswersToLose=10;
				Assert.ThrowsExactly<ApiUnavailableException>(() => PayPlanSaves.IssueNext(payPlan,payPlanCharge,payPlanCharge.Copy(),GetModule(form).ListPayPlanChargesDb));
				rig.Kit!.Api.CountAnswersToLose=0;
				WindowRig.Call(form,"butAddCharge_Click");//what the window shows is older: it reads the plan again, and offers nothing
				WaitUntil(() => GetModule(form).ListPayPlanChargesDb.Exists(x => x.ChargeDate==dateLost),"the charge");
				Assert.AreNotEqual(dateLost,GetCharges(form).OrderBy(x => x.ChargeDate).First(x => x.PayPlanChargeNum==0).ChargeDate);
			});
			StringAssert.Contains(string.Join("\n",listMessages),"The charge of "+dateLost.ToShortDateString()+" got no answer. It is there now.");
		}
		#endregion Saves and later answers
	}
}
