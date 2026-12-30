// READS-PAYMENTS, piece P5 (docs/port-notes/READS-PAYMENTS.md): the window of dynamic payment plans, read from a scratch database and from the stand-in of the OpenPMS API over the same rows. The charges to come and the
// charges due are the API's both ways: with the database a second stand-in answers for them. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Windows.Forms;
using BPROCTests;
using GroupNoteTests;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Ledger;
using OpenPmsDentalBusiness.Api.Rows;
using B=OpenPmsDentalBusiness;
using Crud=OpenPmsDentalBusiness.Crud;

namespace OpenPmsApi.Tests {
	public partial class PayPlanReadTests {
		///<summary>With a completed and a planned procedure and an adjustment, one charge, and a payment on it.</summary>
		private static long _payPlanNumDynamic;
		private static long _adjNumDynamic;

		private static void FillDynamic(long provNum) {
			_payPlanNumDynamic=Crud.PayPlanCrud.Insert(new B.PayPlan { PatNum=_patient.PatNum,Guarantor=_patient.Guarantor,PayPlanDate=_date,IsDynamic=true,DatePayPlanStart=_date.AddDays(6),PayAmt=30,APR=0,
				ChargeFrequency=B.PayPlanFrequency.Monthly,DynamicPayPlanTPOption=B.DynamicPayPlanTPOptions.AwaitComplete,Note="Sample terms",Signature="" });
			_adjNumDynamic=Crud.AdjustmentCrud.Insert(new B.Adjustment { PatNum=_patient.PatNum,AdjDate=_date,AdjAmt=25,ProvNum=provNum,AdjType=B.Defs.GetDefsForCategory(B.DefCat.AdjTypes,true).First(x => x.ItemValue=="+").DefNum });
			Crud.AdjustmentCrud.Insert(new B.Adjustment { PatNum=_patient.PatNum,AdjDate=_date.AddDays(1),AdjAmt=12.5,ProvNum=provNum,AdjType=B.Defs.GetDefsForCategory(B.DefCat.AdjTypes,true).First(x => x.ItemValue=="+").DefNum });
			long procNumPlanned=AddProcedure(110,5,B.ProcStat.TP,"19");
			foreach((B.PayPlanLinkType payPlanLinkType,long fKey,double amountOverride) in new[] { (B.PayPlanLinkType.Procedure,_procNumDynamic,80.0),(B.PayPlanLinkType.Procedure,procNumPlanned,0),(B.PayPlanLinkType.Adjustment,_adjNumDynamic,0) }) {
				Crud.PayPlanLinkCrud.Insert(new B.PayPlanLink { PayPlanNum=_payPlanNumDynamic,LinkType=payPlanLinkType,FKey=fKey,AmountOverride=amountOverride });
			}
			long payPlanChargeNum=Crud.PayPlanChargeCrud.Insert(new B.PayPlanCharge { PayPlanNum=_payPlanNumDynamic,PatNum=_patient.PatNum,Guarantor=_patient.Guarantor,ChargeDate=_date.AddDays(6),Principal=30,
				ChargeType=B.PayPlanChargeType.Debit,LinkType=B.PayPlanLinkType.Procedure,FKey=_procNumDynamic,ProvNum=provNum });
			long payNum=Crud.PaymentCrud.Insert(new B.Payment { PatNum=_patient.PatNum,PayDate=_date.AddDays(8),PayAmt=12,DateEntry=_date,CheckNum="1010",PayType=B.Defs.GetDefsForCategory(B.DefCat.PaymentTypes,true)[0].DefNum });
			Crud.PaySplitCrud.Insert(new B.PaySplit { PatNum=_patient.PatNum,PayNum=payNum,SplitAmt=12,PayPlanNum=_payPlanNumDynamic,PayPlanChargeNum=payPlanChargeNum,DatePay=_date.AddDays(8),ProvNum=provNum });
		}

		///<summary>The charges to come, by the rule that the API has too.</summary>
		private static List<ApiPayPlanCharge> MakeProjected(B.PayPlan payPlan) {
			List<B.PayPlanLink> listPayPlanLinks=B.PayPlanLinks.GetListForPayplan(payPlan.PayPlanNum);
			return B.PayPlanEdit.GetListExpectedCharges(B.PayPlanCharges.GetForPayPlan(payPlan.PayPlanNum),B.PayPlanEdit.GetPayPlanTerms(payPlan,listPayPlanLinks),B.Patients.GetFamily(payPlan.PatNum),listPayPlanLinks,payPlan,false)
				.Select(x => new ApiPayPlanCharge { PayPlanNum=payPlan.PayPlanNum,PatNum=x.PatNum,Guarantor=x.Guarantor,ChargeDate=DateOnly.FromDateTime(x.ChargeDate),Principal=(decimal)x.Principal,Interest=(decimal)x.Interest,
					Note="",ProvNum=x.ProvNum,LinkType=x.LinkType.ToString(),FKey=x.FKey,ChargeType="Debit" }).ToList();
		}

		private sealed partial class PayPlanPractice {
			///<summary>The status of the production and of the credits, the periods without a charge, and the kind of each plan: an API of before leaves them out.</summary>
			public volatile bool IsNewer;

			private readonly Dictionary<long,string> _dictStatuses=Crud.ProcedureCrud.SelectMany("SELECT * FROM procedurelog").ToDictionary(x => x.ProcNum,x => x.ProcStatus.ToString());

			private JsonObject AddNewer(JsonObject jsonObject,B.PayPlan? payPlan) {
				foreach(JsonNode? jsonNode in jsonObject["Production"]!.AsArray()) {
					jsonNode!["ProcStatus"]=(string?)jsonNode["LinkType"]=="Procedure" ? _dictStatuses[(long)jsonNode["FKey"]!] : null;
				}
				jsonObject["PeriodsSkipped"]=new JsonArray();
				jsonObject["CreditedProcedures"]=payPlan==null || payPlan.IsDynamic ? new JsonArray() : ToArray(_listPayPlanCharges.Where(x => x.PayPlanNum==payPlan.PayPlanNum && x.ChargeType==B.PayPlanChargeType.Credit && x.ProcNum!=0)
					.Select(x => new JsonObject { ["ProcNum"]=x.ProcNum,["ProcStatus"]=_dictStatuses[x.ProcNum] }));
				return jsonObject;
			}

			private static JsonObject MakeDynamicParts(B.PayPlan payPlan) {
				List<B.PayPlanLink> listPayPlanLinks=B.PayPlanLinks.GetListForPayplan(payPlan.PayPlanNum);
				List<B.PayPlanProductionEntry> listEntries=B.PayPlanProductionEntry.GetProductionForLinks(listPayPlanLinks);
				listEntries.Sort(B.PayPlanEdit.OrderDynamicPayPlanProductionEntries);
				return new JsonObject { ["Links"]=ToRows(listPayPlanLinks),["Projected"]=ToArray(MakeProjected(payPlan).Select(ToNode)),
					["Figures"]=ToNode(new AccountPayPlan { Type="Dynamic",PayPlanNum=payPlan.PayPlanNum,PatNum=payPlan.PatNum,IsOvercharged=false }),
					["Production"]=ToArray(listEntries.Select(x => new JsonObject { ["PayPlanLinkNum"]=x.LinkedCredit.PayPlanLinkNum,["LinkType"]=x.LinkType.ToString(),["FKey"]=x.PriKey,["PatNum"]=x.PatNum,
						["DateProduction"]=ToDate(x.ProductionDate),["DateCredit"]=ToDate(x.CreditDate),["CodeNum"]=ToKey((x.ProductionTag as B.Procedure)?.CodeNum??0),["ToothNum"]=(x.ProductionTag as B.Procedure)?.ToothNum??"",
						["Descript"]=x.ProductionTag is B.Procedure procedure ? B.Procedures.GetDescription(procedure) : "",["AdjType"]=ToKey((x.ProductionTag as B.Adjustment)?.AdjType??0),["ProvNum"]=ToKey(x.ProvNum),
						["ClinicNum"]=null,["Amount"]=x.AmountOriginal,["AmountOverride"]=x.AmountOverride==0 ? null : (JsonNode)x.AmountOverride,["Charged"]=0,["Paid"]=0 })) };
			}

			private static JsonArray MakeUnattached() {
				B.DynamicPaymentPlanModuleData dynamicPaymentPlanModuleData=new B.DynamicPaymentPlanModuleData { PayPlan=new B.PayPlan { PatNum=_patient.PatNum },Patient=_patient,Family=B.Patients.GetFamily(_patient.PatNum) };
				return ToArray(B.PayPlanEdit.GetAccountEntriesUnattachedToDynamicPaymentPlan(dynamicPaymentPlanModuleData).Select(x => {
					B.Procedure? procedure=x.Tag as B.Procedure;
					return new JsonObject { ["Type"]=procedure==null ? "Adjustment" : "Procedure",["ProcNum"]=ToKey(x.ProcNum),["AdjNum"]=ToKey(x.AdjNum),["AdjType"]=ToKey((x.Tag as B.Adjustment)?.AdjType??0),["Date"]=ToDate(x.Date),
						["PatNum"]=x.PatNum,["ProvNum"]=ToKey(x.ProvNum),["ClinicNum"]=null,["AmountOriginal"]=x.AmountOriginal,["AmountAvailable"]=x.AmountAvailable,["LeftAttached"]=x.AmountEnd,["Left"]=null,
						["Splits"]=new JsonArray(),["OnPlans"]=new JsonArray(),["Procedure"]=procedure==null ? null : new JsonObject { ["ProcStatus"]=procedure.ProcStatus.ToString(),["CodeNum"]=procedure.CodeNum,
							["ToothNum"]=procedure.ToothNum,["Surf"]=procedure.Surf,["Descript"]="",["Fee"]=(decimal)procedure.ProcFeeTotal,["Tax"]=0,["WriteOff"]=0,["WriteOffEst"]=0,["InsPaid"]=0,["InsEst"]=0,["Adjusted"]=0,
							["PatientPaid"]=0,["IsOrthoLinked"]=false } };
				}));
			}

			///<summary>Somebody else takes the production that is not on a plan yet: nothing is left to choose.</summary>
			public void TakeUnattached() {
				lock(_lockFacts) {
					_jsonArrayUnattached.Clear();
				}
				Change();
			}
		}

		///<summary>With the database: a service for the charges to come and those that are due, as every practice has it today.</summary>
		private sealed class BillingService:IDisposable {
			private static readonly FieldInfo _fieldInfoAddress=typeof(ApiConnection).GetField("_apiAddress",BindingFlags.Static|BindingFlags.NonPublic)!;
			private readonly FakeApiServer _fakeApiServer=ApiTestKit.StartServer();
			private readonly ApiTransport _apiTransport;
			private readonly object? _addressWas;

			public BillingService() {
				FakeBillingChargesApi fakeBillingChargesApi=new FakeBillingChargesApi();
				foreach(B.PayPlan payPlan in Crud.PayPlanCrud.SelectMany("SELECT * FROM payplan WHERE IsDynamic=1")) {
					fakeBillingChargesApi.PayPlanNumsOpenDynamic.Add(payPlan.PayPlanNum);
					fakeBillingChargesApi.ProjectedCharges[payPlan.PayPlanNum]=MakeProjected(payPlan);
				}
				_fakeApiServer.Billing=fakeBillingChargesApi;
				_apiTransport=ApiTestKit.CreateTransport(_fakeApiServer.Address,new List<string>());
				ApiConnection.GetAddress();//it reads the file only once
				_addressWas=_fieldInfoAddress.GetValue(null);
				_fieldInfoAddress.SetValue(null,_apiTransport.Address);
				ApiConnection.TransportOverride=_apiTransport;
			}

			public void Dispose() {
				ApiConnection.EndSession();
				ApiConnection.TransportOverride=null;
				_fieldInfoAddress.SetValue(null,_addressWas);
				_apiTransport.Dispose();
				_fakeApiServer.Dispose();
			}
		}

		private sealed partial class Rig {
			public FormPayPlanDynamic Dynamic => (FormPayPlanDynamic)WindowShown!;
			public B.DynamicPaymentPlanModuleData Data => WindowRig.Get<B.DynamicPaymentPlanModuleData>(WindowShown!,"_dynamicPaymentPlanData");

			///<param name="payPlanNum">0: a new one.</param>
			public void ShowDynamic(long payPlanNum) {
				using BillingService? billingService=IsApi ? null : new BillingService();
				ShowAway(new FormPayPlanDynamic(payPlanNum==0 ? new B.PayPlan { PatNum=_patient.PatNum,Guarantor=_patient.Guarantor,PayPlanDate=DateTime.Today,IsDynamic=true,IsNew=true,ChargeFrequency=B.PayPlanFrequency.Monthly }
					: IsApi ? new B.PayPlan { PayPlanNum=payPlanNum,PatNum=_patient.PatNum,IsDynamic=true } : B.PayPlans.GetOne(payPlanNum)));
				WaitFilled();
			}

			///<summary>What can be put on the plan, as the window of Add lists it.</summary>
			public List<B.AccountEntry> GetUnattached() {
				using FormProdSelect formProdSelect=new FormProdSelect(Data) { StartPosition=FormStartPosition.Manual,Location=new System.Drawing.Point(-6000,0),ShowInTaskbar=false };
				formProdSelect.Show();
				GridOD gridOD=WindowRig.Get<GridOD>(formProdSelect,"gridProduction");
				if(IsApi) {
					WaitUntil(() => WindowRig.Get<ApiListWindow<AccountChargeRows>>(formProdSelect,"_apiListWindow").State==CodeBase.ScreenLoadState.Shown,"what can be put on it");
				}
				return gridOD.ListGridRows.Select(x => (B.AccountEntry)x.Tag).ToList();
			}

			public void AddProduction(params int[] arrayIndices) {
				List<B.AccountEntry> listAccountEntries=GetUnattached().OrderBy(x => x.Tag is B.Procedure).ThenBy(x => x.PriKey).ToList();
				typeof(FormPayPlanDynamic).GetMethod("AddProcedures",BindingFlags.Instance|BindingFlags.NonPublic)!.Invoke(WindowShown,new object[] { arrayIndices.Select(x => listAccountEntries[x]).ToList() });
			}

			///<summary>Other terms, shown as Create Schedule shows them.</summary>
			public void SetTerms(string payment,string apr) {
				WindowRig.Call(WindowShown!,"UnlockTerms");
				Get<Control>("textPeriodPayment").Text=payment;
				Get<Control>("textAPR").Text=apr;
				typeof(FormPayPlanDynamic).GetMethod("FillCharges",BindingFlags.Instance|BindingFlags.NonPublic)!.Invoke(WindowShown,new object[] { true,false });
			}
		}

		[TestMethod]
		[Timeout(300000)]
		public void ADynamicPlan_LooksTheSame() {
			WindowRig.Run(() => {
				AssertSame(x => x.ShowDynamic(_payPlanNumDynamic),"stored","textAmtPaid: 12.00","Procedure Status: TP","Adjustment - ","80.00","Sampleton, Anna");
				AssertSame(x => { x.ShowDynamic(_payPlanNumDynamic); x.Get<OpenPmsDental.UI.CheckBox>("checkUngrouped").Checked=true; },"each charge");
				AssertSame(x => { x.ShowDynamic(_payPlanNumDynamic); x.Get<OpenPmsDental.UI.CheckBox>("checkShowAttachedPnI").Checked=true; },"with what is attached");
				AssertSame(x => x.ShowDynamic(0),"a new one");
			});
		}

		///<summary>What is not saved yet is worked out here: other terms, production put on it, an amount of its own, the planned procedure counted, and a new plan with a down payment.</summary>
		[TestMethod]
		[Timeout(300000)]
		public void WhatIsNotSaved_LooksTheSame() {
			WindowRig.Run(() => {
				AssertSame(x => { x.ShowDynamic(_payPlanNumDynamic); x.SetTerms("20","0"); },"another payment");
				AssertSame(x => { x.ShowDynamic(_payPlanNumDynamic); x.SetTerms("20","6"); },"with interest");
				AssertSame(x => { x.ShowDynamic(_payPlanNumDynamic); x.AddProduction(0,1); x.SetTerms("35","0"); },"more on it");
				AssertSame(x => {
					x.ShowDynamic(_payPlanNumDynamic);
					x.Get<System.Windows.Forms.RadioButton>("radioTpTreatAsComplete").Checked=true;
					typeof(FormPayPlanDynamic).GetMethod("SetOverride",BindingFlags.Instance|BindingFlags.NonPublic)!.Invoke(x.WindowShown,new object[] { x.Data.ListPayPlanProductionEntries[0],15m });
				},"the planned one counts, and an amount of its own");
				AssertSame(x => { x.ShowDynamic(0); x.AddProduction(0,1,2); x.Get<Control>("textDownPayment").Text="18"; x.SetTerms("30","0"); },"a new one with a down payment");
			});
		}

		[TestMethod]
		[Timeout(180000)]
		public void WhatCanBePutOnAPlan_LooksTheSame() {
			WindowRig.Run(() => AssertSame(x => {
				x.ShowDynamic(_payPlanNumDynamic);
				Form form=x.WindowShown!;
				x.ShowOther(new FormProdSelect(x.Data));
				form.Dispose();
				if(x.Practice!=null) {
					x.WaitUntil(() => x.Get<GridOD>("gridProduction").ListGridRows.Count>0,"what can be put on it");
				}
			},"what can be put on it","Adjustment","Completed"));
		}

		///<summary>The plan and its procedures; the charges that are due are only asked for when there are some, and then the plan is read again.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void ADynamicPlan_IsReadInOneGo_AndNoQuestionToTheDatabase() {
			WindowRig.Run(() => {
				using Rig rig=new Rig(isApi:true);
				List<string> listCommands=ClaimWindowRig.Listen(() => {
					rig.ShowDynamic(_payPlanNumDynamic);
					rig.SetTerms("20","0");
					rig.Get<OpenPmsDental.UI.CheckBox>("checkUngrouped").Checked=true;
				});
				Assert.AreEqual("",string.Join("\r\n",listCommands));
				List<string> listCalls=rig.TakeCalls();
				Assert.AreEqual("GET /payplans/"+_payPlanNumDynamic+"/Edit",listCalls[0]);
				Assert.HasCount(2,listCalls,string.Join(" | ",listCalls));
				StringAssert.StartsWith(listCalls[1],"GET /procedurelogs?ProcNums=");
				rig.AddProduction(0);
				CollectionAssert.AreEqual(new[] { "GET /accountmodules/"+_patient.PatNum+"/Charges?Transfer=true&Planned=true&Offsetting=false&Unattached=true" },rig.TakeCalls());
				int count=rig.GetUnattached().Count;
				rig.AddProduction(0);
				Assert.HasCount(count-1,rig.GetUnattached(),"What was added is not offered again.");
			});
		}

		///<summary>With the status of its production in the answer the plan is one call, and the window is the same.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void ADynamicPlan_WithTheStatusInTheAnswer_IsOneCall() {
			WindowRig.Run(() => {
				AssertSame(x => {
					if(x.Practice!=null) {
						x.Practice.IsNewer=true;
					}
					x.ShowDynamic(_payPlanNumDynamic);
					x.SetTerms("20","0");
					if(x.Practice!=null) {
						CollectionAssert.AreEqual(new[] { "GET /payplans/"+_payPlanNumDynamic+"/Edit" },x.TakeCalls());
					}
				},"with the status");
			});
		}

		///<summary>A payment elsewhere shows at once, and what was typed stays. Production added here that is not saved stays too.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void APaymentOnADynamicPlanElsewhere_Shows_AndProductionAddedHereStays() {
			WindowRig.Run(() => {
				using Rig rig=new Rig(isApi:true);
				rig.ShowDynamic(_payPlanNumDynamic);
				rig.Get<Control>("textNote").Text="Typed here";
				rig.Practice!.Pay(_payPlanNumDynamic,5.5);
				rig.AskDialogAnew();
				rig.WaitUntil(() => rig.Get<Control>("textAmtPaid").Text=="17.50","the payment");
				Assert.AreEqual("Typed here",rig.Get<Control>("textNote").Text);
				rig.AddProduction(0);
				int countLinks=rig.Data.ListPayPlanLinks.Count;
				rig.Practice.Pay(_payPlanNumDynamic,1);
				rig.AskDialogAnew();
				rig.WaitUntil(() => rig.Get<Control>("textAmtPaid").Text!="17.50","the next payment");
				rig.Pump(200);
				Assert.HasCount(countLinks,rig.Data.ListPayPlanLinks);
			});
		}

		[TestMethod]
		[Timeout(180000)]
		public void ADynamicPlanThatIsGone_OrNotWhole_IsSaid() {
			List<string> listMessages=WindowRig.Run(() => {
				using(Rig rig=new Rig(isApi:true)) {
					rig.Practice!.Delete(_payPlanNumDynamic);
					Form form=new FormPayPlanDynamic(new B.PayPlan { PayPlanNum=_payPlanNumDynamic,IsDynamic=true });
					rig.ShowOther(form);
					rig.WaitUntil(() => form.IsDisposed || !form.Visible,"closed");
				}
				foreach(string part in new[] { "Links","Production","Projected","ChargesDue" }) {
					using Rig rig=new Rig(isApi:true);
					rig.Practice!.PartMissing=part;
					rig.ShowOther(new FormPayPlanDynamic(new B.PayPlan { PayPlanNum=_payPlanNumDynamic,IsDynamic=true }));
					rig.WaitUntil(() => rig.Notice.Visible && rig.Notice.Text.Contains("The payment plan cannot be shown now."),part);
					Assert.IsFalse(rig.Get<Control>("butSave").Enabled,part);
				}
			});
			Assert.HasCount(1,listMessages);
			StringAssert.StartsWith(listMessages[0].Trim(),"The payment plan has been deleted.");
		}
	}
}
