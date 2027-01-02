// READS-PAYMENTS, piece P5 (docs/port-notes/READS-PAYMENTS.md): the windows of payment plans, read once from the scratch database and once from the stand-in of the API: the same window; what each asks; what a later
// answer leaves alone; and a save with the version that the window read. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Data;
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
using Claim=OpenPmsDentalBusiness.Claim;
using ClaimPayment=OpenPmsDentalBusiness.ClaimPayment;
using ClaimProc=OpenPmsDentalBusiness.ClaimProc;
using Crud=OpenPmsDentalBusiness.Crud;
using PayPlan=OpenPmsDentalBusiness.PayPlan;
using PayPlanCharge=OpenPmsDentalBusiness.PayPlanCharge;
using PayPlanLink=OpenPmsDentalBusiness.PayPlanLink;

namespace OpenPmsApi.Tests {
	public partial class LedgerListsTests {
		#region The plans
		private sealed partial class Owed {
			///<summary>A plan with its charges and links. What they leave out is the patient's own.</summary>
			public PayPlan AddPlan(PayPlan payPlan,PayPlanCharge[] arrayCharges,params PayPlanLink[] arrayLinks) {
				payPlan.PatNum=PatientCur.PatNum;
				payPlan.Guarantor=PatientCur.PatNum;
				payPlan.PayPlanDate=DateTime.Today.AddDays(-30);
				payPlan.PayPlanNum=Crud.PayPlanCrud.Insert(payPlan);
				Add(payPlan.PayPlanNum,x => Crud.PayPlanCrud.Delete(x));
				foreach(PayPlanCharge payPlanCharge in arrayCharges) {
					payPlanCharge.PayPlanNum=payPlan.PayPlanNum;
					payPlanCharge.PatNum=payPlanCharge.Guarantor=PatientCur.PatNum;
					payPlanCharge.ProvNum=_provNum;
					Add(Crud.PayPlanChargeCrud.Insert(payPlanCharge),x => Crud.PayPlanChargeCrud.Delete(x));
				}
				foreach(PayPlanLink payPlanLink in arrayLinks) {
					payPlanLink.PayPlanNum=payPlan.PayPlanNum;
					Add(Crud.PayPlanLinkCrud.Insert(payPlanLink),x => Crud.PayPlanLinkCrud.Delete(x));
				}
				return PayPlans.GetOne(payPlan.PayPlanNum);
			}

			///<summary>20 of ProcedureNew in two charges, one of them due; 6 of a payment of 9 are on it.</summary>
			public PayPlan AddOlderPlan() {
				PayPlan payPlan=AddPlan(new PayPlan { NumberOfPayments=2,APR=12,Note="A plan",CompletedAmt=20 },new[] {
					new PayPlanCharge { ChargeType=PayPlanChargeType.Credit,Principal=20,ProcNum=ProcedureNew.ProcNum,ChargeDate=DateTime.Today.AddDays(-30) },
					new PayPlanCharge { ChargeType=PayPlanChargeType.Debit,Principal=10,Interest=1.5,ChargeDate=DateTime.Today.AddDays(-20) },
					new PayPlanCharge { ChargeType=PayPlanChargeType.Debit,Principal=10,Interest=0.5,ChargeDate=DateTime.Today.AddDays(10) } });
				PaySplit paySplit=AddSplit(AddPayment(9,payType:1),6,0,_provNum);
				paySplit.PayPlanNum=payPlan.PayPlanNum;
				Crud.PaySplitCrud.Update(paySplit);
				return payPlan;
			}

			///<summary>Of a carrier with a long name; 8 of a check of 11 were paid on it.</summary>
			public PayPlan AddInsurancePlan() {
				long carrierNum=Crud.CarrierCrud.Insert(new Carrier { CarrierName="Sample Dental Insurance Company" });
				_listActionsDelete.Add(() => {
					Crud.CarrierCrud.Delete(carrierNum);
					Cache.Refresh(InvalidType.Carriers);
				});
				Cache.Refresh(InvalidType.Carriers);
				InsPlan insPlan=new InsPlan { CarrierNum=carrierNum };
				insPlan.PlanNum=Crud.InsPlanCrud.Insert(insPlan);
				Add(insPlan.PlanNum,x => Crud.InsPlanCrud.Delete(x));
				long insSubNum=Crud.InsSubCrud.Insert(new InsSub { PlanNum=insPlan.PlanNum,Subscriber=PatientCur.PatNum });
				Add(insSubNum,x => Crud.InsSubCrud.Delete(x));
				PayPlan payPlan=AddPlan(new PayPlan { PlanNum=insPlan.PlanNum,InsSubNum=insSubNum,CompletedAmt=30,PayAmt=15,Note="" },new[] {
					new PayPlanCharge { ChargeType=PayPlanChargeType.Credit,Principal=30,ChargeDate=DateTime.Today.AddDays(-30) },
					new PayPlanCharge { ChargeType=PayPlanChargeType.Debit,Principal=30,ChargeDate=DateTime.Today.AddDays(-9) } });
				long claimNum=Crud.ClaimCrud.Insert(new Claim { PatNum=PatientCur.PatNum,PlanNum=insPlan.PlanNum,InsSubNum=insSubNum,DateService=DateTime.Today.AddDays(-10) });
				Add(claimNum,x => Crud.ClaimCrud.Delete(x));
				long claimPaymentNum=Crud.ClaimPaymentCrud.Insert(new ClaimPayment { CheckAmt=11,CheckNum="C77",CheckDate=DateTime.Today.AddDays(-7),CarrierName="Sample" });
				Add(claimPaymentNum,x => Crud.ClaimPaymentCrud.Delete(x));
				Add(Crud.ClaimProcCrud.Insert(new ClaimProc { PatNum=PatientCur.PatNum,ProcNum=ProcedureNew.ProcNum,ClaimNum=claimNum,ClaimPaymentNum=claimPaymentNum,PlanNum=insPlan.PlanNum,InsSubNum=insSubNum,
					PayPlanNum=payPlan.PayPlanNum,ProvNum=_provNum,Status=ClaimProcStatus.Received,InsPayAmt=8,DateCP=DateTime.Today.AddDays(-7),ProcDate=ProcedureNew.ProcDate }),x => Crud.ClaimProcCrud.Delete(x));
				return payPlan;
			}
		}
		#endregion The plans

		#region The answers for the plans
		private static string PathPlan(long payPlanNum) {
			return "/api/v1/payplans/"+payPlanNum+"/Edit";
		}

		private static string WholePlan(long payPlanNum) {
			return "/payplans/"+payPlanNum+"/Whole";
		}

		private static AccountPerson ToPerson(Patient patient) {
			return new AccountPerson { PatNum=patient.PatNum,LName=patient.LName,FName=patient.FName,Preferred=patient.Preferred,MiddleI=patient.MiddleI,Guarantor=patient.Guarantor,PriProv=patient.PriProv,PatStatus="Patient",
				IsInFamily=true };
		}

		///<summary>Stores the plan as it is in the scratch database, with its saves, and serves its window.</summary>
		private static void ServePlan(Rig rig,Patient patient,PayPlan payPlan) {
			if(payPlan.PayPlanNum!=0) {
				ListsPractice.FromDatabase(() => {
					List<PayPlanCharge> listPayPlanCharges=PayPlanCharges.GetForPayPlan(payPlan.PayPlanNum).OrderBy(x => x.ChargeDate).ThenBy(x => x.PayPlanChargeNum).ToList();
					rig.Kit!.StorePayPlan(PayPlans.GetOne(payPlan.PayPlanNum),listPayPlanCharges,PayPlanLinks.GetListForPayplan(payPlan.PayPlanNum));
				});
			}
			rig.Kit!.ServePayPlans();
			rig.Practice.PathInSaves=PathPlan(payPlan.PayPlanNum);
			rig.Practice.DictLists[PathPlan(payPlan.PayPlanNum)]=dictQuery => MakePlanWindow(rig,patient,payPlan.PayPlanNum);
			rig.Practice.DictLists["/api/v1/payplans/NewEdit"]=dictQuery => MakePlanWindow(rig,patient,0);
		}

		///<summary>Null: a save has deleted the plan.</summary>
		private static JsonObject MakePlanWindow(Rig rig,Patient patient,long payPlanNum) {
			if(payPlanNum!=0 && !rig.Kit!.Api.Documents.ContainsKey(WholePlan(payPlanNum))) {
				return null!;
			}
			List<PaySplit> listPaySplits=PaySplits.GetForPayPlans(new List<long> { payPlanNum }).OrderBy(x => x.DatePay).ThenBy(x => x.SplitNum).ToList();
			PayPlan? payPlan=PayPlans.GetOne(payPlanNum);
			InsPlan? insPlan=payPlan==null || payPlan.PlanNum==0 ? null : InsPlans.GetPlan(payPlan.PlanNum,new List<InsPlan>());
			JsonObject jsonObject=ScreenPractice.ToNode(new PayPlanEditWindow { PatNum=patient.PatNum,Type=payPlan==null ? null : payPlan.IsDynamic ? "Dynamic" : insPlan==null ? "Patient" : "Insurance",
				Payments=listPaySplits.Select(x => x.PayNum).Distinct().Select(x => Payments.GetPayment(x)).Select(x => new PayPlanEditWindowPaymentsItem { PayNum=x.PayNum,PayType=x.PayType,CheckNum=x.CheckNum,
					PayAmt=(decimal)x.PayAmt }).ToList(),
				InsurancePayments=ClaimProcs.GetBundlesForPayPlan(payPlanNum).Rows.Cast<DataRow>().Select(x => new PayPlanEditWindowInsurancePaymentsItem { ClaimNum=Convert.ToInt64(x["ClaimNum"]),
					ClaimPaymentNum=Convert.ToInt64(x["ClaimPaymentNum"]),DateCP=ToDay((DateTime)x["DateCP"]),ProvNum=Convert.ToInt64(x["ProvNum"]),InsPayAmt=Convert.ToDecimal(x["InsPayAmt"]),
					PayType=Convert.ToInt64(x["PayType"]),CheckNum=x["CheckNum"].ToString(),CheckAmt=Convert.ToDecimal(x["CheckAmt"]) }).ToList(),
				InsurancePlan=insPlan==null ? null : new PayPlanEditWindowInsurancePlan { PlanNum=insPlan.PlanNum,InsSubNum=payPlan!.InsSubNum,CarrierNum=insPlan.CarrierNum,CarrierName=Carriers.GetName(insPlan.CarrierNum),
					Subscriber=patient.PatNum,IsOfFamily=true },
				Patients=new List<AccountPerson> { ToPerson(patient) },Covers=new Covers { PatNums=new List<long> { patient.PatNum } } });
			jsonObject["Splits"]=ScreenPractice.ToArray(listPaySplits.Select(x => ApiRowValues.ToJson(ApiRowTables.Get<PaySplit>(),x)));
			if(payPlan!=null) {
				JsonObject jsonObjectWhole=rig.Kit!.Api.Documents[WholePlan(payPlanNum)];
				foreach(string name in new[] { "PayPlan","Charges","Links" }) {
					jsonObject[name]=jsonObjectWhole[name]!.DeepClone();
				}
				jsonObject["WholeETag"]=FakeSetupListsApi.ETagOf(jsonObjectWhole);
				if(payPlan.IsDynamic) {
					AddDynamicParts(jsonObject,payPlan);
				}
			}
			return jsonObject;
		}
		#endregion The answers for the plans

		#region An older plan and one of insurance
		private static bool IsFilled(FormPayPlan form) {
			return WindowRig.Get<ApiDialog<PayPlanEditQuestion,PayPlanEditData>>(form,"_apiDialog").IsFilled;
		}

		///<summary>Opens the window both ways, compares all it shows, and returns that.</summary>
		private static List<string> ComparePlan(Owed owed,PayPlan payPlan,Func<FormPayPlan> funcMake,string asked) {
			List<string>[] arrayLines=new List<string>[2];
			for(int i=0;i<2;i++) {
				using Rig rig=new Rig(isApi:i==1);
				if(i==1) {
					ServePlan(rig,owed.PatientCur,payPlan);
				}
				List<string> listMessages=InWindow(funcMake,"FormPayPlan_Load",form => {
					if(i==1) {
						WaitUntil(() => IsFilled(form),"the window");
					}
					Pump();
					arrayLines[i]=AdjustmentEditTests.Describe(form);
					if(i==1) {
						Assert.AreEqual(asked,rig.TakeAsked());
					}
				});
				Assert.AreEqual("",string.Join("\n",listMessages));
			}
			AdjustmentEditTests.AssertSame(arrayLines);
			return arrayLines[1];
		}

		[TestMethod]
		public void AnOlderPlan_IsTheSameWindow_InOneCall() {
			using Owed owed=new Owed();
			PayPlan payPlan=owed.AddOlderPlan();
			List<string> listLines=ComparePlan(owed,payPlan,() => new FormPayPlan(payPlan),"/payplans/"+payPlan.PayPlanNum+"/Edit");
			foreach(string line in new[] { "textAmtPaid=6.00","textTotalCost=22.00","textNote=A plan","textPatient=Sampleton, Fay","textAccumulatedDue=11.50" }) {
				Assert.IsTrue(listLines.Any(x => x.StartsWith(line)),line+"\n"+string.Join("\n",listLines));
			}
			Assert.AreEqual(3,listLines.Count(x => x.StartsWith("gridCharges[")),"Two charges and a payment.");
		}

		///<summary>The guarantor of an old plan can have no chart any more. The window opens with an empty name, as from the database, and the plan can be seen to.</summary>
		[TestMethod]
		public void APlanWhoseGuarantorHasNoChart_Opens_WithoutAName() {
			using Owed owed=new Owed();
			PayPlan payPlan=owed.AddOlderPlan();
			payPlan.Guarantor=owed.PatientCur.PatNum+1000000;
			ListsPractice.FromDatabase(() => Crud.PayPlanCrud.Update(payPlan));
			foreach(bool isApi in new[] { false,true }) {
				using Rig rig=new Rig(isApi:isApi);
				if(isApi) {
					ServePlan(rig,owed.PatientCur,payPlan);
				}
				List<string> listMessages=InWindow(() => new FormPayPlan(payPlan),"FormPayPlan_Load",form => {
					if(isApi) {
						WaitUntil(() => IsFilled(form),"the window");
					}
					Pump();
					List<string> listLines=AdjustmentEditTests.Describe(form);
					foreach(string line in new[] { "textPatient=Sampleton, Fay","textNote=A plan" }) {
						Assert.IsTrue(listLines.Any(x => x.StartsWith(line)),isApi+" "+line+"\n"+string.Join("\n",listLines));
					}
				});
				Assert.AreEqual("",string.Join("\n",listMessages),isApi.ToString());
			}
		}

		///<summary>Signed as the old program and the service sign it: with the key of the plan's terms and both names (PayPlans.GetKeyDataForSignature).</summary>
		private static string SignPlan(PayPlan payPlan) {
			using SignatureBox signatureBox=new SignatureBox();
			signatureBox.SetAutoKeyData(ListsPractice.FromDatabase(() => PayPlans.GetKeyDataForSignature(payPlan)));
			signatureBox.SetPointList(new List<System.Drawing.PointF> { new System.Drawing.PointF(10,10),new System.Drawing.PointF(40,30),new System.Drawing.PointF(0,0),new System.Drawing.PointF(80,15) });
			return signatureBox.GetSigString();
		}

		private static bool IsSignatureValid(Form form) {
			SignatureBoxWrapper signatureBoxWrapper=WindowRig.Get<SignatureBoxWrapper>(form,"signatureBoxWrapper");
			return signatureBoxWrapper.IsValid && !signatureBoxWrapper.SigIsBlank;
		}

		///<summary>A signature is valid for the names that the plan had when it was signed. One from before the guarantor's chart went stays as it was shown: valid while the chart is there. One from after it went was
		///shown as invalid.</summary>
		[TestMethod]
		[DataRow(false,false,true,DisplayName="Signed and shown with the guarantor's chart: valid")]
		[DataRow(false,true,false,DisplayName="Signed with the chart, which went since: not valid, as before")]
		[DataRow(true,true,true,DisplayName="Signed after the chart went: valid")]
		public void ThePlansSignature_IsAsFromTheDatabase(bool isGoneWhenSigned,bool isGoneNow,bool isValid) {
			using Owed owed=new Owed();
			foreach(bool isDynamic in new[] { false,true }) {
				PayPlan payPlan=isDynamic ? owed.AddDynamicPlan() : owed.AddOlderPlan();
				long patNumGone=owed.PatientCur.PatNum+1000000;
				payPlan.Guarantor=isGoneWhenSigned ? patNumGone : owed.PatientCur.PatNum;
				payPlan.Signature=SignPlan(payPlan);
				payPlan.Guarantor=isGoneNow ? patNumGone : owed.PatientCur.PatNum;
				ListsPractice.FromDatabase(() => Crud.PayPlanCrud.Update(payPlan));
				foreach(bool isApi in new[] { false,true }) {
					using Rig rig=new Rig(isApi:isApi);
					if(isApi) {
						ServePlan(rig,owed.PatientCur,payPlan);
						ServeProcedures(rig,owed);
						ServeCharges(rig,owed.PatientCur);
					}
					string where=(isDynamic ? "dynamic " : "older ")+(isApi ? "API" : "database");
					if(isDynamic) {
						InWindow(() => new FormPayPlanDynamic(ListsPractice.FromDatabase(() => PayPlans.GetOne(payPlan.PayPlanNum))),"FormPayPlanDynamic_Load",form => {
							OpenDynamic(rig,isApi,form);
							Assert.AreEqual(isValid,IsSignatureValid(form),where);
						});
						continue;
					}
					InWindow(() => new FormPayPlan(payPlan),"FormPayPlan_Load",form => {
						if(isApi) {
							WaitUntil(() => IsFilled(form),"the window");
						}
						Pump();
						Assert.AreEqual(isValid,IsSignatureValid(form),where);
					});
				}
			}
		}

		[TestMethod]
		public void AnInsurancePlan_IsTheSameWindow_InOneCall() {
			using Owed owed=new Owed();
			PayPlan payPlan=owed.AddInsurancePlan();
			List<string> listLines=ComparePlan(owed,payPlan,() => new FormPayPlan(payPlan),"/payplans/"+payPlan.PayPlanNum+"/Edit");
			foreach(string line in new[] { "title=Insurance Payment Plan","textAmtPaid=8.00","textInsPlan=Sample Dental Insura... (Fay Sampleton)" }) {
				Assert.IsTrue(listLines.Any(x => x.StartsWith(line)),line+"\n"+string.Join("\n",listLines));
			}
		}

		[TestMethod]
		public void ANewPlan_IsTheSameWindow_InOneCall() {
			using Owed owed=new Owed();
			PayPlan payPlan=owed.AddOlderPlan();
			ComparePlan(owed,payPlan,() => new FormPayPlan(new PayPlan { PatNum=owed.PatientCur.PatNum,Guarantor=owed.PatientCur.PatNum,PayPlanDate=DateTime.Today }) { IsNew=true,TotalAmt=75 },
				"/payplans/NewEdit?PatNum="+owed.PatientCur.PatNum);
		}

		///<summary>A payment that somebody enters meanwhile comes into the grid. The charges, and what is typed, are the window's own.</summary>
		[TestMethod]
		public void ALaterPayment_ComesIn_BesideWhatIsTyped() {
			using Owed owed=new Owed();
			PayPlan payPlan=owed.AddOlderPlan();
			using Rig rig=new Rig(isApi:true);
			ServePlan(rig,owed.PatientCur,payPlan);
			InWindow(() => new FormPayPlan(payPlan),"FormPayPlan_Load",form => {
				WaitUntil(() => IsFilled(form),"the window");
				WindowRig.Get<Control>(form,"textAmount").Text="33";
				WindowRig.Get<Control>(form,"textNote").Text="Typed meanwhile";
				PaySplit paySplit=owed.AddSplit(owed.AddPayment(4,payType:1),4,0,_provNum);
				paySplit.PayPlanNum=payPlan.PayPlanNum;
				Crud.PaySplitCrud.Update(paySplit);
				WindowRig.Get<ApiDialog<PayPlanEditQuestion,PayPlanEditData>>(form,"_apiDialog").Ask(PayPlanEditQuestion.For(payPlan),isAnew:true);
				WaitUntil(() => WindowRig.Get<Control>(form,"textAmtPaid").Text=="10.00","the payment");
				Assert.AreEqual(4,WindowRig.Get<GridOD>(form,"gridCharges").ListGridRows.Count);
				Assert.AreEqual("33",WindowRig.Get<Control>(form,"textAmount").Text);
				Assert.AreEqual("Typed meanwhile",WindowRig.Get<Control>(form,"textNote").Text);
			});
		}

		///<summary>One request: the window has the version already.</summary>
		[TestMethod]
		public void APlansSave_AndDelete_TakeTheVersionThatTheWindowRead() {
			using Owed owed=new Owed();
			PayPlan payPlan=owed.AddOlderPlan();
			using Rig rig=new Rig(isApi:true);
			ServePlan(rig,owed.PatientCur,payPlan);
			foreach(bool isDelete in new[] { false,true }) {
				InWindow(() => new FormPayPlan(payPlan),"FormPayPlan_Load",form => {
					WaitUntil(() => IsFilled(form),"the window");
					rig.TakeAsked();
					WindowRig.Get<Control>(form,"textNote").Text="Another note";
					WindowRig.Call(form,isDelete ? "butDelete_Click" : "butSave_Click");
					Assert.AreEqual(DialogResult.OK,form.DialogResult);
					Pump();
					string asked=rig.TakeAsked();
					Assert.IsFalse(asked.Contains("\n") || asked.StartsWith("/"),"One request, and it is the save: "+asked);
					if(!isDelete) {
						Assert.AreEqual("Another note",(string)rig.Kit!.Api.Documents[WholePlan(payPlan.PayPlanNum)]["PayPlan"]!["Note"]!);
					}
				});
			}
			Assert.IsFalse(rig.Kit!.Api.Documents.ContainsKey(WholePlan(payPlan.PayPlanNum)));
		}

		///<summary>Print saves first, and the window stays: its rows are then the charges that the next save sends, so a charge that is changed there is not lost. What is typed stays.</summary>
		[TestMethod]
		public void APlanThatIsPrinted_ShowsTheChargesThatItSavesNext() {
			using Owed owed=new Owed();
			PayPlan payPlan=owed.AddOlderPlan();
			using Rig rig=new Rig(isApi:true);
			ServePlan(rig,owed.PatientCur,payPlan);
			InWindow(() => new FormPayPlan(payPlan),"FormPayPlan_Load",form => {
				WaitUntil(() => IsFilled(form),"the window");
				string amount=WindowRig.Get<Control>(form,"textAmount").Text;
				string dateFirstPay=WindowRig.Get<Control>(form,"textDateFirstPay").Text;
				Assert.IsTrue((bool)Invoke(form,"SaveData",true,false)!);
				List<PayPlanCharge> listShown=WindowRig.Get<GridOD>(form,"gridCharges").ListGridRows.Select(x => x.Tag).OfType<PayPlanCharge>().ToList();
				List<PayPlanCharge> listToSave=WindowRig.Get<List<PayPlanCharge>>(form,"_listPayPlanCharges");
				Assert.AreEqual(2,listShown.Count);
				Assert.IsTrue(listShown.All(x => listToSave.Any(y => ReferenceEquals(x,y))),"A row is one of the charges that Save sends.");
				Assert.AreEqual(amount,WindowRig.Get<Control>(form,"textAmount").Text);
				Assert.AreEqual(dateFirstPay,WindowRig.Get<Control>(form,"textDateFirstPay").Text);
			});
		}

		[TestMethod]
		public void APlanThatSomebodyElseChanged_IsNotSavedOver() {
			using Owed owed=new Owed();
			PayPlan payPlan=owed.AddOlderPlan();
			using Rig rig=new Rig(isApi:true);
			ServePlan(rig,owed.PatientCur,payPlan);
			List<string> listMessages=InWindow(() => new FormPayPlan(payPlan),"FormPayPlan_Load",form => {
				WaitUntil(() => IsFilled(form),"the window");
				rig.Kit!.Api.Documents[WholePlan(payPlan.PayPlanNum)]["PayPlan"]!["Note"]="Somebody else's";
				WindowRig.Get<Control>(form,"textNote").Text="Another note";
				WindowRig.Call(form,"butSave_Click");
				Assert.AreEqual(DialogResult.None,form.DialogResult);
				Assert.AreEqual("Somebody else's",(string)rig.Kit.Api.Documents[WholePlan(payPlan.PayPlanNum)]["PayPlan"]!["Note"]!);
			});
			StringAssert.Contains(listMessages.Single(),"payment plan");
		}
		#endregion An older plan and one of insurance

		#region Its credits
		[TestMethod]
		public void TheCreditsOfAPlan_AreTheSame_InOneCall_AndAProcedureOfADynamicPlanIsRefused() {
			using Owed owed=new Owed();
			PayPlan payPlan=owed.AddOlderPlan();
			PayPlan payPlanDynamic=owed.AddPlan(new PayPlan { IsDynamic=true,DynamicPayPlanTPOption=DynamicPayPlanTPOptions.AwaitComplete },new[] {
				new PayPlanCharge { ChargeType=PayPlanChargeType.Debit,Principal=5,ChargeDate=DateTime.Today.AddDays(-3),LinkType=PayPlanLinkType.Procedure,FKey=owed.ProcedureOld.ProcNum } },
				new PayPlanLink { LinkType=PayPlanLinkType.Procedure,FKey=owed.ProcedureOld.ProcNum,AmountOverride=5 });
			List<string>[] arrayLines=new List<string>[2];
			for(int i=0;i<2;i++) {
				using Rig rig=new Rig(isApi:i==1);
				if(i==1) {
					ServeCharges(rig,owed.PatientCur);
					rig.Kit!.Api.Documents["/payplans"]=new JsonObject { ["Items"]=ScreenPractice.ToArray(new[] { payPlan,payPlanDynamic }.Select(x => ApiRowValues.ToJson(ApiRowTables.Get<PayPlan>(),x))),["Next"]=null };
				}
				List<PayPlanCharge> listCredits=ListsPractice.FromDatabase(() => PayPlanCharges.GetForPayPlan(payPlan.PayPlanNum)).FindAll(x => x.ChargeType==PayPlanChargeType.Credit);
				arrayLines[i]=new List<string>();
				List<string> listMessages=InWindow(() => new FormPayPlanCredits(owed.PatientCur,payPlan,_provNum) { ListPayPlanChargesCredit=listCredits },"FormPayPlanCredits_Load",form => {
					GridOD grid=WindowRig.Get<GridOD>(form,"gridMain");
					WaitUntil(() => grid.ListGridRows.Count>0,"the procedures");
					if(i==1) {
						string[] arrayAsked=rig.TakeAsked().Split('\n');
						Assert.AreEqual("/accountmodules/"+owed.PatientCur.PatNum+"/Charges?Scope=Family&Planned=true",arrayAsked[0]);
						StringAssert.StartsWith(arrayAsked[1],"/payplans?");
						Assert.AreEqual(2,arrayAsked.Length);
					}
					foreach(bool isImplicit in new[] { false,true }) {
						WindowRig.Get<OpenPmsDental.UI.CheckBox>(form,"checkShowImplicit").Checked=isImplicit;
						WindowRig.Call(form,"checkShowImplicit_CheckedChanged");
						arrayLines[i].AddRange(AdjustmentEditTests.Describe(form).Select(x => isImplicit+" "+x));
					}
					int index=grid.ListGridRows.FindIndex(x => ((PayPlanEdit.PayPlanEntry)x.Tag).ProcNumOrd==owed.ProcedureOld.ProcNum);
					grid.SetSelected(index,true);
					WindowRig.Call(form,"SetTextBoxes");
					WindowRig.Call(form,"butAddOrUpdate_Click");
					if(i==1) {
						Assert.AreEqual("",rig.TakeAsked(),"Nothing more is asked.");
					}
				});
				StringAssert.Contains(listMessages.Single(),"This procedure is already linked to a payment plan.");
			}
			AdjustmentEditTests.AssertSame(arrayLines);
		}
		#endregion Its credits

		#region Select Payment Plan
		[TestMethod]
		public void SelectPaymentPlan_IsTheSame_InOneCall() {
			using Owed owed=new Owed();
			List<PayPlan> listPayPlans=new List<PayPlan> { owed.AddOlderPlan(),owed.AddPlan(new PayPlan { IsClosed=true },new PayPlanCharge[0]) };
			List<string>[] arrayLines=new List<string>[2];
			for(int i=0;i<2;i++) {
				using Rig rig=new Rig(isApi:i==1);
				if(i==1) {
					rig.Practice.DictLists["/api/v1/payplans/Figures"]=dictQuery => ScreenPractice.ToNode(new PayPlanFigureList { Covers=new Covers { PatNums=new List<long> { owed.PatientCur.PatNum } },
						//by number, and not in the order that was asked for
						Items=listPayPlans.AsEnumerable().Reverse().Select(x => new PayPlanFigures { PayPlanNum=x.PayPlanNum,PatNum=x.PatNum,PatientName=new PatientNames { PatNum=x.PatNum,LName="Sampleton",FName="Fay" },
							PayPlanDate=ToDay(x.PayPlanDate),PlanCategory=null,IsClosed=x.IsClosed,TotalCost=x.IsClosed ? 0 : 22,Balance=x.IsClosed ? 0 : 15.5m,Due=x.IsClosed ? 0 : 5.5m }).ToList() });
				}
				InWindow(() => new FormPayPlanSelect(listPayPlans),"FormPayPlanSelect_Load",form => {
					GridOD grid=WindowRig.Get<GridOD>(form,"gridMain");
					WaitUntil(() => grid.ListGridRows.Count==2 && grid.GetSelectedIndex()==0,"the plans, the first of them chosen");
					arrayLines[i]=AdjustmentEditTests.Describe(form);
					if(i==1) {
						Assert.AreEqual("/payplans/Figures?PayPlanNums="+string.Join(",",listPayPlans.Select(x => x.PayPlanNum)),rig.TakeAsked());
					}
					WindowRig.Get<OpenPmsDental.UI.CheckBox>(form,"checkShowActiveOnly").Checked=true;
					WindowRig.Call(form,"FillGrid");
					Assert.AreEqual(1,grid.ListGridRows.Count);
				});
			}
			AdjustmentEditTests.AssertSame(arrayLines);
		}

		///<summary>PLAN-RECKON: under a plan stands what is paid ahead, from the same answer. Nothing from one that hasn't the feature.</summary>
		[TestMethod]
		public void SelectPaymentPlan_SaysHowEachPlanStands() {
			using Owed owed=new Owed();
			List<PayPlan> listPayPlans=new List<PayPlan> { owed.AddOlderPlan(),owed.AddPlan(new PayPlan(),new PayPlanCharge[0]) };
			foreach(bool isServed in new[] { false,true }) {
				using Rig rig=new Rig(isApi:true);
				rig.Practice.DictLists["/api/v1/payplans/Figures"]=dictQuery => ScreenPractice.ToNode(new PayPlanFigureList { Covers=new Covers { PatNums=new List<long> { owed.PatientCur.PatNum } },
					Items=listPayPlans.Select(x => new PayPlanFigures { PayPlanNum=x.PayPlanNum,PatNum=x.PatNum,PatientName=new PatientNames { PatNum=x.PatNum,LName="Sampleton",FName="Fay" },PayPlanDate=ToDay(x.PayPlanDate),
						TotalCost=1200,Balance=900,Due=x==listPayPlans[0] ? 100 : 0,PaidAhead=!isServed ? (decimal?)null : x==listPayPlans[0] ? 0 : 150 }).ToList() });
				InWindow(() => new FormPayPlanSelect(listPayPlans),"FormPayPlanSelect_Load",form => {
					GridOD grid=WindowRig.Get<GridOD>(form,"gridMain");
					WaitUntil(() => grid.ListGridRows.Count==2 && grid.GetSelectedIndex()==0,"the plans");
					Assert.AreEqual(isServed ? "|Paid ahead: "+150m.ToString("c") : "|",string.Join("|",grid.ListGridRows.Select(x => x.Note)));
				});
			}
		}
		#endregion Select Payment Plan
	}
}
