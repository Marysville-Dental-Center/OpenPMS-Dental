// BUGS-INSURANCE: Save and close of the real Edit Insurance Plan window (loaded, never shown) on the scratch database: bug 1 from end to end, the
// appointments of a subscription that moves to another plan, the "last verified" date of a plan without a verification row (bug 15), and the
// order of FillPlanCurFromForm (bug 24).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;
using ForkMigrationTests;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDentalBusiness;
using static M2INSPLANTests.InsTestData;

namespace M2INSPLANTests {
	[TestClass]
	public class InsPlanSaveWindowTests {
		private const BindingFlags INSTANCE=BindingFlags.Instance|BindingFlags.NonPublic;

		[TestInitialize]
		public void TestInitialize() {
			InsPlanDb.Begin();
		}

		///<summary>Loads the window, lets the test edit, then saves and closes it as the program does. Returns how it ended.</summary>
		private static DialogResult EditAndSave(Covered covered,Action<FormInsPlan> actionEdit) {
			DialogResult dialogResult=DialogResult.None;
			Exception? exception=null;
			Thread thread=new Thread(() => {
				try {
					Thread.CurrentThread.CurrentCulture=new CultureInfo("en-US");
					InsPlan insPlan=InsPlans.GetPlan(covered.InsSub.PlanNum,new List<InsPlan>());
					using FormInsPlan formInsPlan=new FormInsPlan(insPlan,PatPlans.GetByPatPlanNum(covered.PatPlan.PatPlanNum),GetSub(covered.InsSub.InsSubNum));
					typeof(Form).GetMethod("OnLoad",INSTANCE)!.Invoke(formInsPlan,new object[] { EventArgs.Empty });
					actionEdit(formInsPlan);
					typeof(FormInsPlan).GetMethod("butSave_Click",INSTANCE)!.Invoke(formInsPlan,new object[] { formInsPlan,EventArgs.Empty });
					dialogResult=formInsPlan.DialogResult;
					typeof(FormInsPlan).GetMethod("FormInsPlan_Closing",INSTANCE)!.Invoke(formInsPlan,new object[] { formInsPlan,new CancelEventArgs() });
				}
				catch(Exception ex) {
					exception=ex;
				}
			});
			thread.SetApartmentState(ApartmentState.STA);
			thread.Start();
			thread.Join();
			if(exception!=null) {
				throw new Exception("The window failed: "+exception.GetBaseException().Message,exception);
			}
			return dialogResult;
		}

		private static T GetField<T>(FormInsPlan formInsPlan,string name) {
			return (T)typeof(FormInsPlan).GetField(name,INSTANCE)!.GetValue(formInsPlan)!;
		}

		[TestMethod]
		public void OnlyABenefitChanged_CreateNew_MovesTheSubscriptionAndItsAppointments() {
			InsPlan plan=NewPlan(x => x.ClaimFormNum=PrefC.GetLong(PrefName.DefaultClaimForm));
			NewBenefit(plan.PlanNum,1000);
			Covered covered=Cover(plan.PlanNum);
			Covered other=Cover(plan.PlanNum);
			Patient dependent=NewPatient(guarantor:covered.Patient.PatNum);
			NewPatPlan(dependent.PatNum,covered.InsSub.InsSubNum);
			long aptNum=NewAppt(covered.Patient.PatNum,plan.PlanNum).AptNum;
			long aptNumDependent=NewAppt(dependent.PatNum,plan.PlanNum).AptNum;
			long aptNumOther=NewAppt(other.Patient.PatNum,plan.PlanNum).AptNum;
			DialogResult dialogResult=EditAndSave(covered,x => {
				Assert.IsFalse(GetField<RadioButton>(x,"radioChangeAll").Checked,"Create new plan if needed is the default.");
				GetField<List<Benefit>>(x,"_listBenefits").Single().MonetaryAmt=1500;
			});
			Assert.AreEqual(DialogResult.OK,dialogResult);
			long planNumNew=GetSub(covered.InsSub.InsSubNum).PlanNum;
			Assert.AreNotEqual(plan.PlanNum,planNumNew);
			Assert.AreEqual("1000",GetAmounts(plan.PlanNum));
			Assert.AreEqual("1500",GetAmounts(planNumNew));
			Assert.AreEqual(plan.PlanNum,GetSub(other.InsSub.InsSubNum).PlanNum);
			Assert.AreEqual(planNumNew,Appointments.GetOneApt(aptNum).InsPlan1,"The patient's appointment.");
			Assert.AreEqual(planNumNew,Appointments.GetOneApt(aptNumDependent).InsPlan1,"A family member on the same subscription.");
			Assert.AreEqual(plan.PlanNum,Appointments.GetOneApt(aptNumOther).InsPlan1);
		}

		[TestMethod]
		public void LastVerifiedDate_PlanWithoutARow_SavesEverything() {
			InsPlan plan=NewPlan(x => x.ClaimFormNum=PrefC.GetLong(PrefName.DefaultClaimForm));
			NewBenefit(plan.PlanNum,1000);
			Covered covered=Cover(plan.PlanNum);
			InsVerifies.DeleteByFKey(plan.PlanNum,VerifyTypes.InsuranceBenefit);
			InsVerifies.DeleteByFKey(covered.PatPlan.PatPlanNum,VerifyTypes.PatientEnrollment);
			DialogResult dialogResult=EditAndSave(covered,x => {
				GetField<Control>(x,"textDateLastVerifiedBenefits").Text=new DateTime(2026,12,1).ToShortDateString();
				GetField<Control>(x,"textDateLastVerifiedPatPlan").Text=new DateTime(2026,12,2).ToShortDateString();
				GetField<Control>(x,"textSubscriberID").Text="CHANGED";
				GetField<List<Benefit>>(x,"_listBenefits").Single().MonetaryAmt=1500;
			});
			Assert.AreEqual(DialogResult.OK,dialogResult);
			Assert.AreEqual("1500",GetAmounts(plan.PlanNum));
			Assert.AreEqual("CHANGED",GetSub(covered.InsSub.InsSubNum).SubscriberID);
			Assert.AreEqual(new DateTime(2026,12,1),InsVerifies.GetOneByFKey(plan.PlanNum,VerifyTypes.InsuranceBenefit).DateLastVerified);
			Assert.AreEqual(new DateTime(2026,12,2),InsVerifies.GetOneByFKey(covered.PatPlan.PatPlanNum,VerifyTypes.PatientEnrollment).DateLastVerified);
		}

		///<summary>Another user removes the coverage, or its subscription, after the check at the start of the save: the program says so and saves nothing. Before, it showed "Error Code 1. Please contact support".</summary>
		[TestMethod]
		public void ACoverageRemovedDuringTheSave_IsSaid() {
			InsPlan plan=NewPlan(x => x.ClaimFormNum=PrefC.GetLong(PrefName.DefaultClaimForm));
			foreach(string command in new[] { "DELETE FROM patplan WHERE PatPlanNum={0}","DELETE FROM inssub WHERE InsSubNum={1}" }) {
				Covered covered=Cover(plan.PlanNum);
				bool isFilled=true;
				List<string> listMessages=BPROCTests.WindowRig.Run(() => {
					using FormInsPlan formInsPlan=new FormInsPlan(InsPlans.GetPlan(plan.PlanNum,new List<InsPlan>()),PatPlans.GetByPatPlanNum(covered.PatPlan.PatPlanNum),GetSub(covered.InsSub.InsSubNum));
					typeof(Form).GetMethod("OnLoad",INSTANCE)!.Invoke(formInsPlan,new object[] { EventArgs.Empty });
					typeof(FormInsPlan).GetMethod("TryReadNow",INSTANCE)!.Invoke(formInsPlan,null);//the check at the start of the save
					DataCore.NonQ(string.Format(CultureInfo.InvariantCulture,command,covered.PatPlan.PatPlanNum,covered.InsSub.InsSubNum));
					isFilled=(bool)typeof(FormInsPlan).GetMethod("FillPlanCurFromForm",INSTANCE)!.Invoke(formInsPlan,new object[] { true })!;
				});
				Assert.IsFalse(isFilled);
				StringAssert.Contains(listMessages.Single(),"This plan was removed by another user and no longer exists.");
			}
		}

		///<summary>A mistyped Ortho Auto Fee was stored as 0.00, and the next ortho claims went out with it.</summary>
		[TestMethod]
		public void AMistypedOrthoAutoFee_IsNotSavedAsZero() {
			InsPlan plan=NewPlan(x => {
				x.ClaimFormNum=PrefC.GetLong(PrefName.DefaultClaimForm);
				x.OrthoAutoFeeBilled=150;
			});
			foreach((string typed,bool isRight) in new[] { ("15O",false),("175.50",true),("",true) }) {
				double feeOfWindow=-1;
				bool isFilled=false;
				List<string> listMessages=BPROCTests.WindowRig.Run(() => {
					using FormInsPlan formInsPlan=new FormInsPlan(InsPlans.GetPlan(plan.PlanNum,new List<InsPlan>()),null!,null!);
					typeof(Form).GetMethod("OnLoad",INSTANCE)!.Invoke(formInsPlan,new object[] { EventArgs.Empty });
					typeof(FormInsPlan).GetMethod("TryReadNow",INSTANCE)!.Invoke(formInsPlan,null);
					GetField<Control>(formInsPlan,"textOrthoAutoFee").Text=typed;
					isFilled=(bool)typeof(FormInsPlan).GetMethod("FillPlanCurFromForm",INSTANCE)!.Invoke(formInsPlan,new object[] { false })!;
					feeOfWindow=GetField<InsPlan>(formInsPlan,"_insPlan").OrthoAutoFeeBilled;
				});
				string messages=string.Join(" | ",listMessages);
				Assert.AreEqual(isRight,isFilled,typed+": "+messages);
				Assert.AreEqual(!isRight,messages.Contains("Ortho Auto Fee",StringComparison.Ordinal),typed+": "+messages);
				Assert.AreEqual(typed=="15O" ? 150 : typed=="" ? 0 : 175.5,feeOfWindow,typed);
			}
		}

		///<summary>The same from the list of insurance plans, where the window has no patient. Its message for this was never reached.</summary>
		[TestMethod]
		public void APlanOfTheListDeletedMeanwhile_IsSaid() {
			InsPlan plan=NewPlan(x => x.ClaimFormNum=PrefC.GetLong(PrefName.DefaultClaimForm));
			bool isFilled=true;
			List<string> listMessages=BPROCTests.WindowRig.Run(() => {
				using FormInsPlan formInsPlan=new FormInsPlan(InsPlans.GetPlan(plan.PlanNum,new List<InsPlan>()),null!,null!);
				typeof(Form).GetMethod("OnLoad",INSTANCE)!.Invoke(formInsPlan,new object[] { EventArgs.Empty });
				typeof(FormInsPlan).GetMethod("TryReadNow",INSTANCE)!.Invoke(formInsPlan,null);
				DataCore.NonQ("DELETE FROM insplan WHERE PlanNum="+POut.Long(plan.PlanNum));
				isFilled=(bool)typeof(FormInsPlan).GetMethod("FillPlanCurFromForm",INSTANCE)!.Invoke(formInsPlan,new object[] { true })!;
			});
			Assert.IsFalse(isFilled);
			StringAssert.Contains(listMessages.Single(),"Insurance plan has been combined or deleted since the window was opened.");
		}

		[TestMethod]
		public void CarrierEmployerAndFeeSchedule_AreMadeAfterTheLastQuestion() {
			//The questions are message boxes, which a test cannot answer, so the order is read from the source.
			string source=File.ReadAllText(TestDb.FindRepoFile(Path.Combine("OpenPmsDental","Forms","FormInsPlan.cs"))).Replace("\r\n","\n");
			string fill=GetMethod(source,"private bool FillPlanCurFromForm(");
			int indexLastQuestion=fill.LastIndexOf("MsgBox.Show(",StringComparison.Ordinal);
			foreach(string make in new[] { "FillCarrierOfPlan(isSaving)","GetEmployerNum()","FeeScheds.Insert(" }) {
				Assert.IsTrue(fill.IndexOf(make,StringComparison.Ordinal)>indexLastQuestion,make+" comes after every question.");
			}
			Assert.IsTrue(fill.IndexOf("FillCarrierOfPlan(isSaving)",StringComparison.Ordinal)<fill.IndexOf("GetEmployerNum()",StringComparison.Ordinal),
				"The carrier's own questions come before the employer is made.");
			string carrier=GetMethod(source,"private bool FillCarrierOfPlan(");
			Assert.IsTrue(carrier.IndexOf("CheckForReceivedClaims()",StringComparison.Ordinal)<carrier.IndexOf("Carriers.GetIdentical(",StringComparison.Ordinal));
			string save=GetMethod(source,"private void butSave_Click(");
			Assert.IsTrue(save.IndexOf("!Security.IsAuthorized(EnumPermType.InsPlanChangeAssign)",StringComparison.Ordinal)
				<save.IndexOf("FillPlanCurFromForm(isSaving:true)",StringComparison.Ordinal));
		}

		private static string GetMethod(string source,string signature) {
			int index=source.IndexOf(signature,StringComparison.Ordinal);
			Assert.IsTrue(index>=0,signature);
			return source.Substring(index,source.IndexOf("\n\t\t}\n",index,StringComparison.Ordinal)-index);
		}
	}
}
