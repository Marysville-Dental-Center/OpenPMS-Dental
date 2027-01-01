// HIDDEN-VALUES (docs/port-notes/HIDDEN-VALUES.md), the rest: the windows that refused to save a value that was hidden since ("Please select ..."), and those of recalls, schedules and setup.
// The helpers are in HiddenValuesDbTests.cs. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;
using CodeBase;
using DataConnectionBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using UnitTestsCore;

namespace BPROCTests {
	public partial class HiddenValuesDbTests {
		private static string Stored(string column,string table,string keyColumn,long key) {
			return DataCore.GetScalar("SELECT "+column+" FROM "+table+" WHERE "+keyColumn+"="+POut.Long(key));
		}

		private static void Type(object window,string name,string text) {
			WindowRig.Get<Control>(window,name).Text=text;
		}

		private static string ShownMulti(object window,string name) {
			return WindowRig.Get<OpenPmsDental.UI.ListBox>(window,name).GetStringSelectedItems();
		}

		private static long HiddenProvider(out long provNumOther) {
			long provNum=ProviderT.CreateProvider(Unique("H").Replace(" ",""),"Former","Sample",isHidden:true);
			provNumOther=ProviderT.CreateProvider(Unique("C").Replace(" ",""),"Current","Sample");
			Providers.RefreshCache();
			return provNum;
		}

		#region Payments and adjustments
		private static string EditPayment(double amount,long payType,Action<Form> action) {
			Patient patient=NewPatient();
			Payment payment=amount==0 ? PaymentT.MakePaymentNoSplits(patient.PatNum,0,payType:payType) : PaymentT.MakePayment(patient.PatNum,amount,payType:payType,provNum:patient.PriProv);
			if(amount==0) {//a payment of nothing is kept for its two splits
				PaySplitT.CreateOne(patient.PatNum,20,payment.PayNum,patient.PriProv);
				PaySplitT.CreateOne(patient.PatNum,-20,payment.PayNum,patient.PriProv);
			}
			OpenAndSave(() => new FormPayment(patient,Patients.GetFamily(patient.PatNum),Payments.GetPayment(payment.PayNum),false) { IsNew=false },"FormPayment_Load",form => {
				action(form);
				Type(form,"textNote","Changed");
			});
			Assert.AreEqual("Changed",Stored("PayNote","payment","PayNum",payment.PayNum));
			return Stored("PayType","payment","PayNum",payment.PayNum);
		}

		///<summary>It could not be saved before another type was chosen; and one of 0.00 became an income transfer.</summary>
		[TestMethod]
		public void Payment_KeepsItsHiddenType() {
			(Def defHidden,Def defOther)=MakeDefs(DefCat.PaymentTypes);
			Assert.AreEqual(defHidden.DefNum.ToString(),EditPayment(50,defHidden.DefNum,form => Assert.AreEqual(defHidden.ItemName+HIDDEN,Shown(form,"listPayType"))));
			Assert.AreEqual(defHidden.DefNum.ToString(),EditPayment(0,defHidden.DefNum,form => { }));
			Assert.AreEqual(defOther.DefNum.ToString(),EditPayment(50,defHidden.DefNum,form => Pick(form,"listPayType",defOther.ItemName)));
			Assert.AreEqual("0",EditPayment(0,0,form => Assert.AreEqual("",Shown(form,"listPayType"))));
		}

		///<summary>The list is wider for a hidden type, and the box to void a card payment that is shown beside it stays beside it. Without a hidden type nothing moves.</summary>
		[TestMethod]
		[DataRow(true,false,489,609,615)]
		[DataRow(false,false,489,609,615)]
		[DataRow(true,true,489,655,661)]
		[DataRow(false,true,489,669,615)]
		public void Payment_AHiddenTypeIsNotCut_NorCoversTheCardBox(bool isCard,bool isHidden,int left,int right,int leftGroup) {
			(Def defHidden,Def defOther)=MakeDefs(DefCat.PaymentTypes);
			Patient patient=NewPatient();
			Payment payment=PaymentT.MakePayment(patient.PatNum,50,payType:isHidden ? defHidden.DefNum : defOther.DefNum,provNum:patient.PriProv);
			if(isCard) {
				XWebResponses.Insert(new XWebResponse { PatNum=patient.PatNum,PaymentNum=payment.PayNum,TransactionID="1",OrderId="",PayNote="" });
			}
			WindowRig.Run(() => {
				using FormPayment formPayment=new FormPayment(patient,Patients.GetFamily(patient.PatNum),Payments.GetPayment(payment.PayNum),false) { IsNew=false };
				Assert.AreNotEqual(IntPtr.Zero,formPayment.Handle);
				float scale=WindowRig.Get<Control>(formPayment,"listPayType").Width/120f;
				typeof(Form).GetMethod("OnLoad",BindingFlags.Instance|BindingFlags.NonPublic)!.Invoke(formPayment,new object[] { EventArgs.Empty });//as ShowDialog: the layout is ready, then Load
				Control listPayType=WindowRig.Get<Control>(formPayment,"listPayType");
				Control groupXWeb=WindowRig.Get<Control>(formPayment,"groupXWeb");
				Assert.AreEqual(left*scale,listPayType.Left,2f);
				Assert.AreEqual(right*scale,listPayType.Right,2f);
				Assert.AreEqual(leftGroup*scale,groupXWeb.Left,2f);
				if(isCard) {
					Assert.IsTrue(listPayType.Right<groupXWeb.Left);
					Assert.IsTrue(groupXWeb.Right<WindowRig.Get<Control>(formPayment,"comboCreditCards").Left);
				}
			});
		}

		private static (double Amount,string Type) EditAdjustment(double amount,long adjType,Action<Form> action) {
			Patient patient=NewPatient();
			Adjustment adjustment=AdjustmentT.MakeAdjustment(patient.PatNum,amount,adjType:adjType,provNum:patient.PriProv);
			OpenAndSave(() => new FormAdjust(patient,Adjustments.GetOne(adjustment.AdjNum)),"FormAdjust_Load",form => {
				action(form);
				Type(form,"textNote","Changed");
			});
			Assert.AreEqual("Changed",Stored("AdjNote","adjustment","AdjNum",adjustment.AdjNum));
			return (PIn.Double(Stored("AdjAmt","adjustment","AdjNum",adjustment.AdjNum)),Stored("AdjType","adjustment","AdjNum",adjustment.AdjNum));
		}

		[TestMethod]
		public void Adjustment_KeepsItsHiddenType_AndItsSign() {
			(Def defHiddenPos,Def defPos)=MakeDefs(DefCat.AdjTypes,"+");
			(Def defHiddenNeg,Def defNeg)=MakeDefs(DefCat.AdjTypes,"-");
			Assert.AreEqual((15.0,defHiddenPos.DefNum.ToString()),EditAdjustment(15,defHiddenPos.DefNum,form => Assert.AreEqual((defHiddenPos.ItemName+HIDDEN,""),(Shown(form,"listTypePos"),Shown(form,"listTypeNeg")))));
			Assert.AreEqual((-15.0,defHiddenNeg.DefNum.ToString()),EditAdjustment(-15,defHiddenNeg.DefNum,form => Assert.AreEqual(defHiddenNeg.ItemName+HIDDEN,Shown(form,"listTypeNeg"))));
			Assert.AreEqual((-15.0,defNeg.DefNum.ToString()),EditAdjustment(-15,defHiddenNeg.DefNum,form => Pick(form,"listTypeNeg",defNeg.ItemName)));
			Assert.AreEqual((15.0,defPos.DefNum.ToString()),EditAdjustment(-15,defHiddenNeg.DefNum,form => Pick(form,"listTypePos",defPos.ItemName)));
		}

		[TestMethod]
		public void DiscountPlan_KeepsItsHiddenFeeScheduleAndAdjustmentType() {
			(Def defHidden,Def defOther)=MakeDefs(DefCat.AdjTypes,"dp");
			FeeSched feeSched=FeeSchedT.GetNewFeeSched(FeeScheduleType.Normal,Unique("Former"),isHidden:true);
			FeeScheds.RefreshCache();
			(string,string) Edit(Action<Form> action) {
				DiscountPlan discountPlan=DiscountPlanT.CreateDiscountPlan(Unique("Plan"),defHidden.DefNum,feeSched.FeeSchedNum);
				OpenAndSave(() => new FormDiscountPlanEdit { DiscountPlanCur=DiscountPlans.GetPlan(discountPlan.DiscountPlanNum) },"FormDiscountPlanEdit_Load",form => {
					action(form);
					Type(form,"textPlanNote","Changed");
				});
				Assert.AreEqual("Changed",Stored("PlanNote","discountplan","DiscountPlanNum",discountPlan.DiscountPlanNum));
				return (Stored("FeeSchedNum","discountplan","DiscountPlanNum",discountPlan.DiscountPlanNum),Stored("DefNum","discountplan","DiscountPlanNum",discountPlan.DiscountPlanNum));
			}
			Assert.AreEqual((feeSched.FeeSchedNum.ToString(),defHidden.DefNum.ToString()),Edit(form =>
				Assert.AreEqual((feeSched.Description+HIDDEN,defHidden.ItemName+HIDDEN),(WindowRig.Get<Control>(form,"textFeeSched").Text,Shown(form,"comboBoxAdjType")))));
			Assert.AreEqual((feeSched.FeeSchedNum.ToString(),defOther.DefNum.ToString()),Edit(form => Pick(form,"comboBoxAdjType",defOther.ItemName)));
		}

		///<summary>CareCredit's payment type can't be hidden, as those of the other card programs.</summary>
		[TestMethod]
		public void PaymentTypeOfCareCredit_IsInUse() {
			(Def _,Def def)=MakeDefs(DefCat.PaymentTypes);
			Assert.IsFalse(Defs.IsPaymentTypeInUse(def));
			ProgramProperty programProperty=new ProgramProperty { ProgramNum=Programs.GetProgramNum(ProgramName.CareCredit),PropertyDesc=ProgramProperties.PropertyDescs.CareCredit.CareCreditPaymentType,
				PropertyValue=def.DefNum.ToString(),ComputerName="",ClinicNum=987654 };
			ProgramProperties.Insert(programProperty);
			ProgramProperties.RefreshCache();
			try {
				Assert.IsTrue(Defs.IsPaymentTypeInUse(def));
			}
			finally {
				DataCore.NonQ("DELETE FROM programproperty WHERE ProgramPropertyNum="+POut.Long(programProperty.ProgramPropertyNum));
				ProgramProperties.RefreshCache();
			}
		}
		#endregion Payments and adjustments

		#region Claims and clinics
		[TestMethod]
		public void ClaimTracking_KeepsItsHiddenStatus() {
			(Def defHidden,Def defOther)=MakeDefs(DefCat.ClaimCustomTracking);
			long Edit(Action<Form> action) {
				(Patient _,Claim claim,long _,Procedure _)=MakeClaim();
				ClaimTracking claimTracking=new ClaimTracking { ClaimNum=claim.ClaimNum,TrackingDefNum=defHidden.DefNum,Note="Old",TrackingType=ClaimTrackingType.StatusHistory,UserNum=1 };
				ClaimTrackings.Insert(claimTracking);
				OpenAndSave(() => new FormClaimCustomTrackingUpdate(claim,claimTracking),"FormClaimCustomTrackingUpdate_Load",form => {
					action(form);
					Type(form,"textNotes","Changed");
				});
				Assert.AreEqual("Changed",Stored("Note","claimtracking","ClaimTrackingNum",claimTracking.ClaimTrackingNum));
				return PIn.Long(Stored("TrackingDefNum","claimtracking","ClaimTrackingNum",claimTracking.ClaimTrackingNum));
			}
			Assert.AreEqual(defHidden.DefNum,Edit(form => Assert.AreEqual(defHidden.ItemName+HIDDEN,Shown(form,"comboCustomTracking"))));
			Assert.AreEqual(defOther.DefNum,Edit(form => Pick(form,"comboCustomTracking",defOther.ItemName)));
		}

		///<summary>Add Tracking Status from an ERA hands over the payer's remarks: they were cleared as the window opened, and the note was always blank.</summary>
		[TestMethod]
		[DataRow("45 - Charge exceeds the fee schedule\r\n96 - Non-covered charge")]
		[DataRow("")]
		public void ClaimTracking_ANewEntryKeepsTheNoteItWasOpenedWith(string noteText) {
			(Def _,Def defOther)=MakeDefs(DefCat.ClaimCustomTracking);
			(Patient _,Claim claim,long _,Procedure _)=MakeClaim();
			OpenAndSave(() => new FormClaimCustomTrackingUpdate(claim,noteText),"FormClaimCustomTrackingUpdate_Load",form => {
				Assert.AreEqual(noteText.Replace("\r",""),WindowRig.Get<Control>(form,"textNotes").Text.Replace("\r",""));
				Pick(form,"comboCustomTracking",defOther.ItemName);
			});
			Assert.AreEqual(noteText.Replace("\r",""),Stored("Note","claimtracking","ClaimNum",claim.ClaimNum).Replace("\r",""));
		}

		///<summary>Remarks that are longer than the column are neither cut nor stored: Save says so, and the window stays open with the whole text.</summary>
		[TestMethod]
		public void ClaimTracking_ANoteThatIsTooLongIsRefusedWhole() {
			(Def _,Def defOther)=MakeDefs(DefCat.ClaimCustomTracking);
			(Patient _,Claim claim,long _,Procedure _)=MakeClaim();
			string noteText=new string('x',70000);
			DialogResult dialogResult=DialogResult.None;
			string textAfter="";
			List<string> listMessages=WindowRig.Run(() => {
				using Form form=new FormClaimCustomTrackingUpdate(claim,noteText);
				Assert.AreNotEqual(IntPtr.Zero,form.Handle);
				WindowRig.Call(form,"FormClaimCustomTrackingUpdate_Load");
				Pick(form,"comboCustomTracking",defOther.ItemName);
				WindowRig.Call(form,"butSave_Click");
				dialogResult=form.DialogResult;
				textAfter=WindowRig.Get<Control>(form,"textNotes").Text;
			});
			Assert.AreEqual(1,listMessages.Count);
			Assert.AreEqual(DialogResult.None,dialogResult);
			Assert.AreEqual(noteText,textAfter);
			Assert.AreEqual("0",DataCore.GetScalar("SELECT COUNT(*) FROM claimtracking WHERE ClaimNum="+POut.Long(claim.ClaimNum)));
		}

		[TestMethod]
		public void Clinic_KeepsItsHiddenProviderAndRegion() {
			(Def defHidden,Def defOther)=MakeDefs(DefCat.Regions);
			long provNum=HiddenProvider(out long provNumOther);
			Clinic Edit(Action<Form> action) {
				Clinic clinic=ClinicT.CreateClinic(Unique("Clinic"));
				clinic.Abbr=clinic.Description;
				clinic.InsBillingProv=provNum;
				clinic.Region=defHidden.DefNum;
				OpenAndSave(() => new FormClinicEdit(clinic),"FormClinicEdit_Load",action);
				return clinic;
			}
			Clinic clinicSame=Edit(form => Assert.AreEqual(defHidden.ItemName+HIDDEN,Shown(form,"comboRegion")));
			Assert.AreEqual((provNum,defHidden.DefNum),(clinicSame.InsBillingProv,clinicSame.Region));
			Clinic clinicOther=Edit(form => {
				WindowRig.Get<OpenPmsDental.UI.ComboBox>(form,"comboInsBillingProv").SetSelectedProvNum(provNumOther);
				Pick(form,"comboRegion",defOther.ItemName);
			});
			Assert.AreEqual((provNumOther,defOther.DefNum),(clinicOther.InsBillingProv,clinicOther.Region));
		}
		#endregion Claims and clinics

		#region Recalls and reactivations
		[TestMethod]
		public void Recall_KeepsItsHiddenStatus() {
			(Def defHidden,Def defOther)=MakeDefs(DefCat.RecallUnschedStatus);
			RecallType recallType=RecallTypeT.CreateRecallType(Unique("Cleaning"));
			long Edit(Action<Form> action) {
				Recall recall=RecallT.CreateRecall(NewPatient().PatNum,recallType.RecallTypeNum,DateTime.Today.AddDays(30),new Interval(0,0,6,0),defHidden.DefNum);
				OpenAndSave(() => new FormRecallEdit { RecallCur=recall },"FormRecallEdit_Load",form => {
					action(form);
					Type(form,"textNote","Changed");
				});
				Assert.AreEqual("Changed",Stored("Note","recall","RecallNum",recall.RecallNum));
				return PIn.Long(Stored("RecallStatus","recall","RecallNum",recall.RecallNum));
			}
			Assert.AreEqual(defHidden.DefNum,Edit(form => Assert.AreEqual(defHidden.ItemName+HIDDEN,Shown(form,"comboStatus"))));
			Assert.AreEqual(defOther.DefNum,Edit(form => Pick(form,"comboStatus",defOther.ItemName)));
			Assert.AreEqual(0L,Edit(form => Pick(form,"comboStatus","None")));
		}

		///<summary>It lost the status, and as that was taken for a change of it (Yes), the list wrote a commlog entry of a contact that never was.</summary>
		[TestMethod]
		public void Reactivation_KeepsItsHiddenStatus_AndIsNotAChange() {
			(Def defHidden,Def defOther)=MakeDefs(DefCat.RecallUnschedStatus);
			(DialogResult,long) Edit(Action<Form> action) {
				Reactivation reactivation=new Reactivation { PatNum=NewPatient().PatNum,ReactivationStatus=defHidden.DefNum,ReactivationNote="" };
				reactivation.ReactivationNum=Reactivations.Insert(reactivation);
				DialogResult dialogResult=DialogResult.None;
				WindowRig.Run(() => {
					using FormReactivationEdit formReactivationEdit=new FormReactivationEdit(Reactivations.GetOne(reactivation.ReactivationNum));
					Assert.AreNotEqual(IntPtr.Zero,formReactivationEdit.Handle);
					WindowRig.Call(formReactivationEdit,"FormReactivationEdit_Load");
					action(formReactivationEdit);
					Type(formReactivationEdit,"textNote","Changed");
					WindowRig.Call(formReactivationEdit,"butSave_Click");
					dialogResult=formReactivationEdit.DialogResult;
				});
				Assert.AreEqual("Changed",Stored("ReactivationNote","reactivation","ReactivationNum",reactivation.ReactivationNum));
				return (dialogResult,PIn.Long(Stored("ReactivationStatus","reactivation","ReactivationNum",reactivation.ReactivationNum)));
			}
			Assert.AreEqual((DialogResult.OK,defHidden.DefNum),Edit(form => Assert.AreEqual(defHidden.ItemName+HIDDEN,Shown(form,"comboStatus"))));
			Assert.AreEqual((DialogResult.Yes,defOther.DefNum),Edit(form => Pick(form,"comboStatus",defOther.ItemName)));
			Assert.AreEqual((DialogResult.Yes,0L),Edit(form => Pick(form,"comboStatus","None")));
		}

		[TestMethod]
		public void ReactivationSetup_KeepsHiddenStatuses() {
			(Def defHidden,Def defOther)=MakeDefs(DefCat.RecallUnschedStatus);
			string hidden=defHidden.DefNum.ToString();
			WithPrefs(() => {
				OpenAndSave(() => new FormReactivationSetup(),"FormReactivationSetup_Load",form => Assert.AreEqual(defHidden.ItemName+HIDDEN,Shown(form,"comboStatusMailedReactivation")));
				Assert.AreEqual((hidden,hidden),(PrefC.GetString(PrefName.ReactivationStatusMailed),PrefC.GetString(PrefName.ReactivationStatusEmailed)));
				OpenAndSave(() => new FormReactivationSetup(),"FormReactivationSetup_Load",form => Pick(form,"comboStatusMailedReactivation",defOther.ItemName));
				Assert.AreEqual((defOther.DefNum.ToString(),hidden),(PrefC.GetString(PrefName.ReactivationStatusMailed),PrefC.GetString(PrefName.ReactivationStatusEmailed)));
			},(PrefName.ReactivationStatusMailed,hidden),(PrefName.ReactivationStatusEmailed,hidden),(PrefName.ReactivationPostcardsPerSheet,"3"));
		}

		///<summary>Its restriction to blockouts was lost: without any, the recalls can go anywhere.</summary>
		[TestMethod]
		public void RecallType_KeepsItsHiddenBlockoutTypes() {
			(Def defHidden,Def _)=MakeDefs(DefCat.BlockoutTypes);
			RecallType recallType=RecallTypeT.CreateRecallType(Unique("Type"));
			DefLinks.SetLinks(DefLinkType.RecallType,recallType.RecallTypeNum,new List<long> { defHidden.DefNum },new List<DefLink>());
			OpenAndSave(() => new FormRecallTypeEdit { RecallTypeCur=recallType },"FormRecallTypeEdit_Load",form =>
				Assert.AreEqual(defHidden.ItemName+HIDDEN,WindowRig.Get<Control>(form,"textRestrictToBlockouts").Text));
			Assert.AreEqual(defHidden.DefNum.ToString(),DataCore.GetScalar("SELECT GROUP_CONCAT(DefNum) FROM deflink WHERE LinkType="+(int)DefLinkType.RecallType+" AND FKey="+POut.Long(recallType.RecallTypeNum)));
			//and taken out by a window that knows only the definition, not the link's number
			DefLinks.SetLinks(DefLinkType.RecallType,recallType.RecallTypeNum,new List<long>(),new List<DefLink> { new DefLink { DefNum=defHidden.DefNum } });
			Assert.AreEqual("0",DataCore.GetScalar("SELECT COUNT(*) FROM deflink WHERE LinkType="+(int)DefLinkType.RecallType+" AND FKey="+POut.Long(recallType.RecallTypeNum)));
		}

		///<summary>The picker shows the hidden one it was given, and no other hidden one.</summary>
		[TestMethod]
		public void DefinitionPicker_ShowsTheHiddenOneItWasGiven() {
			(Def defHidden,Def defOther)=MakeDefs(DefCat.BlockoutTypes);
			(Def defHidden2,Def _)=MakeDefs(DefCat.BlockoutTypes);
			WindowRig.Run(() => {
				using FormDefinitionPicker formDefinitionPicker=new FormDefinitionPicker(DefCat.BlockoutTypes,new List<Def> { defHidden }) { IsMultiSelectionMode=true };
				Assert.AreNotEqual(IntPtr.Zero,formDefinitionPicker.Handle);
				WindowRig.Call(formDefinitionPicker,"FormDefinitionPicker_Load");
				List<string> listShown=WindowRig.Get<GridOD>(formDefinitionPicker,"gridMain").ListGridRows.Select(x => x.Cells[0].Text).ToList();
				CollectionAssert.Contains(listShown,defHidden.ItemName+HIDDEN);
				CollectionAssert.Contains(listShown,defOther.ItemName);
				Assert.IsFalse(listShown.Any(x => x.StartsWith(defHidden2.ItemName)));
				WindowRig.Call(formDefinitionPicker,"butOK_Click");
				Assert.AreEqual(defHidden.DefNum,formDefinitionPicker.ListDefsSelected.Single().DefNum);
			});
		}
		#endregion Recalls and reactivations

		#region Schedules and views
		private static Operatory MakeOperatory(bool isHidden) {
			Operatory operatory=OperatoryT.CreateOperatory(Unique("Op"),Unique(isHidden ? "Former op" : "Current op"));
			if(isHidden) {
				DataCore.NonQ("UPDATE operatory SET IsHidden=1 WHERE OperatoryNum="+POut.Long(operatory.OperatoryNum));
			}
			Operatories.RefreshCache();
			return operatory;
		}

		///<summary>Without its one operatory the provider's schedule was "not specified".</summary>
		[TestMethod]
		public void Schedule_KeepsAHiddenOperatory() {
			Operatory operatory=MakeOperatory(isHidden:true);
			Operatory operatoryOther=MakeOperatory(isHidden:false);
			List<long> Edit(Action<Form> action) {
				Schedule schedule=new Schedule { SchedDate=DateTime.Today.AddDays(9),StartTime=TimeSpan.FromHours(8),StopTime=TimeSpan.FromHours(12),SchedType=ScheduleType.Provider,
					ProvNum=PrefC.GetLong(PrefName.PracticeDefaultProv),Note="",Ops=new List<long> { operatory.OperatoryNum } };
				OpenAndSave(() => new FormScheduleEdit { ScheduleCur=schedule,ListSchedules=new List<Schedule>(),ListProvNums=new List<long>() },"FormScheduleEdit_Load",form => {
					action(form);
					Type(form,"textNote","Changed");
				});
				Assert.AreEqual("Changed",schedule.Note);
				return schedule.Ops;
			}
			CollectionAssert.AreEqual(new List<long> { operatory.OperatoryNum },Edit(form => Assert.AreEqual(operatory.OpName+HIDDEN,ShownMulti(form,"listBoxOps"))));
			CollectionAssert.AreEqual(new List<long> { operatoryOther.OperatoryNum },Edit(form => Pick(form,"listBoxOps",operatoryOther.OpName)));
			Assert.AreEqual(0,Edit(form => WindowRig.Get<OpenPmsDental.UI.ListBox>(form,"listBoxOps").SelectedIndex=0).Count,"Not specified, chosen.");
		}

		[TestMethod]
		public void AppointmentView_KeepsHiddenOperatoriesAndProviders() {
			Operatory operatory=MakeOperatory(isHidden:true);
			Operatory operatoryOther=MakeOperatory(isHidden:false);
			long provNum=HiddenProvider(out long provNumOther);
			ApptView apptView=ApptViewT.CreateApptView(Unique("View"));
			foreach(ApptViewItem apptViewItem in new[] { new ApptViewItem { OpNum=operatory.OperatoryNum },new ApptViewItem { OpNum=operatoryOther.OperatoryNum },new ApptViewItem { ProvNum=provNum },
				new ApptViewItem { ProvNum=provNumOther },new ApptViewItem { ElementDesc="PatientName",ElementColor=System.Drawing.Color.Black } })
			{
				apptViewItem.ApptViewNum=apptView.ApptViewNum;
				ApptViewItems.Insert(apptViewItem);
			}
			ApptViewItems.RefreshCache();
			OpenAndSave(() => new FormApptViewEdit { ApptViewCur=apptView },"FormApptViewEdit_Load",form =>
				StringAssert.Contains(ShownMulti(form,"listOps"),operatory.OpName+HIDDEN));
			Assert.AreEqual("4",DataCore.GetScalar("SELECT COUNT(*) FROM apptviewitem WHERE ApptViewNum="+POut.Long(apptView.ApptViewNum)
				+" AND (OpNum IN("+operatory.OperatoryNum+","+operatoryOther.OperatoryNum+") OR ProvNum IN("+provNum+","+provNumOther+"))"));
		}
		#endregion Schedules and views

		#region Setup windows
		[TestMethod]
		public void ProcedureCodeNote_KeepsItsHiddenProvider() {
			long provNum=HiddenProvider(out long provNumOther);
			long Edit(Action<Form> action) {
				ProcCodeNote procCodeNote=new ProcCodeNote { CodeNum=ProcedureCodeT.CreateProcCode("Z7404").CodeNum,ProvNum=provNum,Note="Old",ProcTime="/X/",ProcStatus=ProcStat.C };
				ProcCodeNotes.Insert(procCodeNote);
				OpenAndSave(() => new FormProcCodeNoteEdit(false) { ProcCodeNoteCur=procCodeNote },"FormProcCodeNoteEdit_Load",form => {
					action(form);
					Type(form,"textNote","Changed");
				});
				Assert.AreEqual("Changed",Stored("Note","proccodenote","ProcCodeNoteNum",procCodeNote.ProcCodeNoteNum));
				return PIn.Long(Stored("ProvNum","proccodenote","ProcCodeNoteNum",procCodeNote.ProcCodeNoteNum));
			}
			Assert.AreEqual(provNum,Edit(form => StringAssert.EndsWith(Shown(form,"listProv"),HIDDEN)));
			Assert.AreEqual(provNumOther,Edit(form => Pick(form,"listProv",Providers.GetLongDesc(provNumOther))));
		}

		[TestMethod]
		public void LetterMergeAutomationAndAutoPay_KeepTheirHiddenDefinitions() {
			(Def defCat,Def defCatOther)=MakeDefs(DefCat.LetterMergeCats);
			long EditLetter(Action<Form> action) {
				LetterMerge letterMerge=new LetterMerge { Description="Letter",TemplateName="a.doc",DataFileName="a.txt",Category=defCat.DefNum };
				LetterMerges.Insert(letterMerge);
				OpenAndSave(() => new FormLetterMergeEdit(letterMerge),"FormLetterMergeEdit_Load",form => {
					action(form);
					WindowRig.Get<OpenPmsDental.UI.ListBox>(form,"listPatSelect").SetSelected(0);
				});
				return PIn.Long(Stored("Category","lettermerge","LetterMergeNum",letterMerge.LetterMergeNum));
			}
			Assert.AreEqual(defCat.DefNum,EditLetter(form => Assert.AreEqual(defCat.ItemName+HIDDEN,Shown(form,"comboCategory"))));
			Assert.AreEqual(defCatOther.DefNum,EditLetter(form => Pick(form,"comboCategory",defCatOther.ItemName)));
			(Def defComm,Def defCommOther)=MakeDefs(DefCat.CommLogTypes);
			long EditAutomation(Action<Form> action) {
				Automation automation=new Automation { Description="Automation",Autotrigger=EnumAutomationTrigger.PatientOpen,ProcCodes="",AutoAction=AutomationAction.CreateCommlog,CommType=defComm.DefNum,MessageContent="" };
				Automations.Insert(automation);
				OpenAndSave(() => new FormAutomationEdit(automation),"FormAutomationEdit_Load",action);
				return PIn.Long(Stored("CommType","automation","AutomationNum",automation.AutomationNum));
			}
			Assert.AreEqual(defComm.DefNum,EditAutomation(form => Assert.AreEqual(defComm.ItemName+HIDDEN,Shown(form,"comboActionObject"))));
			Assert.AreEqual(defCommOther.DefNum,EditAutomation(form => Pick(form,"comboActionObject",defCommOther.ItemName)));
			(Def defPay,Def defPayOther)=MakeDefs(DefCat.PaymentTypes);
			long EditAutoPay(Action<Form> action) {
				AccountingAutoPay accountingAutoPay=new AccountingAutoPay { PayType=defPay.DefNum,PickList="1" };
				OpenAndSave(() => new FormAccountingAutoPayEdit { AccountingAutoPayCur=accountingAutoPay },"FormAccountingAutoPayEdit_Load",action,"butOK_Click");
				return accountingAutoPay.PayType;
			}
			Assert.AreEqual(defPay.DefNum,EditAutoPay(form => Assert.AreEqual(defPay.ItemName+HIDDEN,Shown(form,"comboPayType"))));
			Assert.AreEqual(defPayOther.DefNum,EditAutoPay(form => Pick(form,"comboPayType",defPayOther.ItemName)));
		}

		[TestMethod]
		public void SheetFields_KeepTheirHiddenEntries() {
			(Def defHidden,Def defOther)=MakeDefs(DefCat.ImageCats);
			string EditPicture(Action<Form> action) {
				SheetFieldDef sheetFieldDef=new SheetFieldDef { FieldType=SheetFieldType.PatImage,FieldName=defHidden.DefNum.ToString(),XPos=10,YPos=10,Width=50,Height=50 };
				OpenAndSave(() => new FormSheetFieldPatImage { SheetFieldDefCur=sheetFieldDef,SheetDefCur=new SheetDef { Width=850,Height=1100 } },"FormSheetFieldPatImage_Load",action);
				return sheetFieldDef.FieldName;
			}
			Assert.AreEqual(defHidden.DefNum.ToString(),EditPicture(form => Assert.AreEqual(defHidden.ItemName+HIDDEN,Shown(form,"comboImageCategory"))));
			Assert.AreEqual(defOther.DefNum.ToString(),EditPicture(form => Pick(form,"comboImageCategory",defOther.ItemName)));
			AllergyDef allergyDef=AllergyDefT.CreateAllergyDef(Unique("Former allergy"),isHidden:true);
			DiseaseDef diseaseDef=DiseaseDefT.CreateDiseaseDef(Unique("Former problem"));
			DataCore.NonQ("UPDATE diseasedef SET IsHidden=1 WHERE DiseaseDefNum="+POut.Long(diseaseDef.DiseaseDefNum));
			DiseaseDefs.RefreshCache();
			foreach((string fieldName,string shown) in new[] { ("allergy:"+allergyDef.Description,allergyDef.Description+HIDDEN),("problem:"+diseaseDef.DiseaseName,diseaseDef.DiseaseName+HIDDEN) }) {
				SheetFieldDef sheetFieldDef=new SheetFieldDef { FieldType=SheetFieldType.CheckBox,FieldName=fieldName,XPos=10,YPos=10,Width=50,Height=50,RadioButtonValue="Y",RadioButtonGroup="",UiLabelMobile="",
					UiLabelMobileRadioButton="",ReportableName="" };
				SheetDef sheetDef=new SheetDef { SheetType=SheetTypeEnum.MedicalHistory,Width=850,Height=1100,SheetFieldDefs=new List<SheetFieldDef> { sheetFieldDef } };
				WindowRig.Run(() => {
					using FormSheetFieldCheckBox formSheetFieldCheckBox=new FormSheetFieldCheckBox { SheetFieldDefCur=sheetFieldDef,SheetDefCur=sheetDef,Opacity=0,ShowInTaskbar=false };
					formSheetFieldCheckBox.Show();//what is saved depends on what is seen
					Assert.AreEqual(shown,Shown(formSheetFieldCheckBox,"listMedical"));
					WindowRig.Call(formSheetFieldCheckBox,"butSave_Click");
					Assert.AreEqual(DialogResult.OK,formSheetFieldCheckBox.DialogResult);
				});
				Assert.AreEqual(fieldName,sheetFieldDef.FieldName);
			}
		}

		[TestMethod]
		public void RequiredFieldCondition_KeepsHiddenValues() {
			(Def defHidden,Def defOther)=MakeDefs(DefCat.BillingTypes);
			long provNum=HiddenProvider(out long provNumOther);
			foreach((RequiredFieldName requiredFieldName,long numHidden,long numOther) in new[] { (RequiredFieldName.BillingType,defHidden.DefNum,defOther.DefNum),(RequiredFieldName.PrimaryProvider,provNum,provNumOther) }) {
				RequiredField requiredField=new RequiredField { FieldType=RequiredFieldType.PatientInfo,FieldName=RequiredFieldName.Address };
				RequiredFields.Insert(requiredField);
				List<RequiredFieldCondition> listRequiredFieldConditions=new[] { numHidden,numOther }.Select(x => new RequiredFieldCondition { RequiredFieldNum=requiredField.RequiredFieldNum,
					ConditionType=requiredFieldName,Operator=ConditionOperator.Equals,ConditionValue=x.ToString() }).ToList();
				listRequiredFieldConditions.ForEach(x => RequiredFieldConditions.Insert(x));
				RequiredFieldConditions.RefreshCache();
				OpenAndSave(() => new FormReqFieldCondEdit { RequiredField_=requiredField,RequiredFieldName_=requiredFieldName,ListRequiredFieldConditions=listRequiredFieldConditions },"FormReqFieldCondEdit_Load",
					form => StringAssert.Contains(ShownMulti(form,"listConditionValues"),HIDDEN));
				Assert.AreEqual(numHidden+","+numOther,DataCore.GetScalar("SELECT GROUP_CONCAT(ConditionValue ORDER BY ConditionValue="+numOther+") FROM requiredfieldcondition WHERE RequiredFieldNum="
					+POut.Long(requiredField.RequiredFieldNum)));
			}
		}

		///<summary>A language that the practice's list doesn't have any more was not shown, and Save deleted its condition. Without any language in the list, the condition could not be opened at all.</summary>
		[TestMethod]
		public void RequiredFieldCondition_KeepsALanguageThatIsNotUsedAnyMore() {
			foreach(string languages in new[] { "Sample language","" }) {
				RequiredField requiredField=new RequiredField { FieldType=RequiredFieldType.PatientInfo,FieldName=RequiredFieldName.Address };
				RequiredFields.Insert(requiredField);
				List<RequiredFieldCondition> listRequiredFieldConditions=new[] { "Former language","Sample language" }.Select(x => new RequiredFieldCondition { RequiredFieldNum=requiredField.RequiredFieldNum,
					ConditionType=RequiredFieldName.Language,Operator=ConditionOperator.Equals,ConditionValue=x }).ToList();
				listRequiredFieldConditions.ForEach(x => RequiredFieldConditions.Insert(x));
				RequiredFieldConditions.RefreshCache();
				WithPrefs(() => OpenAndSave(() => new FormReqFieldCondEdit { RequiredField_=requiredField,RequiredFieldName_=RequiredFieldName.Language,ListRequiredFieldConditions=listRequiredFieldConditions },
					"FormReqFieldCondEdit_Load",form => StringAssert.Contains(ShownMulti(form,"listConditionValues"),"Former language")),(PrefName.LanguagesUsedByPatients,languages));
				Assert.AreEqual("Former language,Sample language",DataCore.GetScalar("SELECT GROUP_CONCAT(ConditionValue ORDER BY ConditionValue) FROM requiredfieldcondition WHERE RequiredFieldNum="
					+POut.Long(requiredField.RequiredFieldNum)));
			}
		}

		[TestMethod]
		public void ScreeningGroup_KeepsItsHiddenProvider() {
			long provNum=HiddenProvider(out long provNumOther);
			long Edit(Action<Form> action) {
				ScreenGroup screenGroup=new ScreenGroup { Description="Group",SGDate=DateTime.Today,ProvNum=provNum,ProvName="Sample, Former",County="",GradeSchool="" };
				ScreenGroups.Insert(screenGroup);
				OpenAndSave(() => new FormScreenGroupEdit(screenGroup),"FormScreenGroup_Load",action);
				return PIn.Long(Stored("ProvNum","screengroup","ScreenGroupNum",screenGroup.ScreenGroupNum));
			}
			Assert.AreEqual(provNum,Edit(form => StringAssert.EndsWith(Shown(form,"comboProv"),HIDDEN)));
			Assert.AreEqual(provNumOther,Edit(form => Pick(form,"comboProv",Providers.GetAbbr(provNumOther))));
			Assert.AreEqual(0L,Edit(form => WindowRig.CallWith(form,"textProvName_KeyUp",new KeyEventArgs(Keys.A))),"A name that was typed is nobody's.");
		}

		[TestMethod]
		public void TaskPreferences_KeepACategoryThatLostItsUsage() {
			Def def=DefT.CreateDefinition(DefCat.ImageCats,Unique("Attachments"));
			Cache.Refresh(InvalidType.Defs);
			const System.Reflection.BindingFlags FLAGS=System.Reflection.BindingFlags.Static|System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic;
			System.Reflection.FieldInfo fieldInfoSingleton=typeof(FormOpenDental).GetField("_formOpenDentalSingleton",FLAGS)!;
			object? formOpenDentalBefore=fieldInfoSingleton.GetValue(null);
			object formOpenDental=System.Runtime.CompilerServices.RuntimeHelpers.GetUninitializedObject(typeof(FormOpenDental));
			typeof(FormOpenDental).GetField("splitContainer",FLAGS)!.SetValue(formOpenDental,new OpenPmsDental.UI.SplitContainer { Panel2Collapsed=true });
			fieldInfoSingleton.SetValue(null,formOpenDental);//the window asks the main one whether its dashboard is shown
			try {
				TaskPreferencesKeep(def);
			}
			finally {
				fieldInfoSingleton.SetValue(null,formOpenDentalBefore);
			}
		}

		private static void TaskPreferencesKeep(Def def) {
			WithPrefs(() => {
				OpenAndSave(() => new FormTaskPreferences(),"FormTaskPreferences_Load",form => Assert.AreEqual(def.ItemName,Shown(form,"comboImageCategoryFolders")));
				Assert.AreEqual(def.DefNum,PrefC.GetLong(PrefName.TaskAttachmentCategory));
				OpenAndSave(() => new FormTaskPreferences(),"FormTaskPreferences_Load",form => Pick(form,"comboImageCategoryFolders","none"));
				Assert.AreEqual(0L,PrefC.GetLong(PrefName.TaskAttachmentCategory));
			},(PrefName.TaskAttachmentCategory,def.DefNum.ToString()));
		}

		///<summary>Without its one type the saved default was all types, for every statement run.</summary>
		[TestMethod]
		public void BillingOptions_KeepASavedBillingTypeThatWasHidden() {
			(Def defHidden,Def _)=MakeDefs(DefCat.BillingTypes);
			WithPrefs(() => {
				WindowRig.Run(() => {
					using FormBillingOptions formBillingOptions=new FormBillingOptions();
					Assert.AreNotEqual(IntPtr.Zero,formBillingOptions.Handle);
					WindowRig.Call(formBillingOptions,"FormBillingOptions_Load");
					Assert.AreEqual(defHidden.ItemName+HIDDEN,ShownMulti(formBillingOptions,"listBillType"));
					WindowRig.Call(formBillingOptions,"butSaveDefault_Click");
				});
				Assert.AreEqual(defHidden.DefNum.ToString(),PrefC.GetString(PrefName.BillingSelectBillingTypes));
			},(PrefName.BillingSelectBillingTypes,defHidden.DefNum.ToString()));
		}

		[TestMethod]
		public void LateCharges_KeepASavedBillingTypeThatWasHidden() {
			(Def defHidden,Def defOther)=MakeDefs(DefCat.BillingTypes);
			string types=defOther.DefNum+","+defHidden.DefNum;
			WithPrefs(() => {
				WindowRig.Run(() => {
					using FormLateCharges formLateCharges=new FormLateCharges();
					Assert.AreNotEqual(IntPtr.Zero,formLateCharges.Handle);
					WindowRig.Call(formLateCharges,"FillSettings");
					StringAssert.Contains(ShownMulti(formLateCharges,"listBillType"),defHidden.ItemName+HIDDEN);
					WindowRig.Call(formLateCharges,"butSaveDefaults_Click");
				});
				Assert.AreEqual(types,PrefC.GetString(PrefName.LateChargeDefaultBillingTypes));
			},(PrefName.LateChargeDefaultBillingTypes,types));
		}

		[TestMethod]
		public void RecallSetup_KeepsHiddenStatuses() {
			(Def defHidden,Def defOther)=MakeDefs(DefCat.RecallUnschedStatus);
			string hidden=defHidden.DefNum.ToString();
			WithPrefs(() => {
				OpenAndSave(() => new FormRecallSetup(),"FormRecallSetup_Load",form => {
					Assert.AreEqual(defHidden.ItemName+HIDDEN,Shown(form,"comboStatusMailedRecall"));
					Pick(form,"comboStatusTextedRecall",defOther.ItemName);
				});
				Assert.AreEqual((hidden,hidden,defOther.DefNum.ToString(),hidden),(PrefC.GetString(PrefName.RecallStatusMailed),PrefC.GetString(PrefName.RecallStatusEmailed),
					PrefC.GetString(PrefName.RecallStatusTexted),PrefC.GetString(PrefName.RecallStatusEmailedTexted)));
			},(PrefName.RecallStatusMailed,hidden),(PrefName.RecallStatusEmailed,hidden),(PrefName.RecallStatusTexted,hidden),(PrefName.RecallStatusEmailedTexted,hidden),(PrefName.RecallPostcardsPerSheet,"3"));
		}

		private static Clinic HiddenClinic() {
			Clinic clinic=ClinicT.CreateClinic(Unique("Former clinic"));
			DataCore.NonQ("UPDATE clinic SET IsHidden=1,Abbr=Description WHERE ClinicNum="+POut.Long(clinic.ClinicNum));
			Clinics.RefreshCache();
			return Clinics.GetClinic(clinic.ClinicNum);
		}

		///<summary>The default clinic asked for another one; the alerts of a hidden clinic were lost.</summary>
		[TestMethod]
		public void User_KeepsHiddenClinics() {
			Clinic clinic=HiddenClinic();
			bool isOnBefore=PrefC.HasClinicsEnabled;
			Prefs.UpdateBool(PrefName.EasyNoClinics,false);
			try {
				Userod userod=UserodT.CreateUser(Unique("u").Replace(" ",""),clinicNum:clinic.ClinicNum);
				AlertSubs.Insert(new AlertSub { UserNum=userod.UserNum,ClinicNum=clinic.ClinicNum,AlertCategoryNum=AlertCategories.GetDeepCopy()[0].AlertCategoryNum });
				OpenAndSave(() => new FormUserEdit(Userods.GetUser(userod.UserNum)),"FormUserEdit_Load",form => {
					Assert.AreEqual(clinic.Abbr+HIDDEN,ShownMulti(form,"listClinic"));
					Type(form,"textBadgeId","77");
				});
				Assert.AreEqual("77",Stored("BadgeId","userod","UserNum",userod.UserNum));
				Assert.AreEqual(clinic.ClinicNum.ToString(),Stored("ClinicNum","userod","UserNum",userod.UserNum));
				Assert.AreEqual(clinic.ClinicNum.ToString(),DataCore.GetScalar("SELECT GROUP_CONCAT(DISTINCT ClinicNum) FROM alertsub WHERE UserNum="+POut.Long(userod.UserNum)));
			}
			finally {
				Prefs.UpdateBool(PrefName.EasyNoClinics,!isOnBefore);
			}
		}

		[TestMethod]
		public void FeeScheduleGroup_KeepsItsHiddenFeeSchedule() {
			FeeSched feeSched=FeeSchedT.GetNewFeeSched(FeeScheduleType.Normal,Unique("Former"),isHidden:true);
			FeeScheds.RefreshCache();
			Clinic clinic=ClinicT.CreateClinic(Unique("Group clinic"));
			FeeSchedGroup feeSchedGroup=new FeeSchedGroup { Description="Group",FeeSchedNum=feeSched.FeeSchedNum,ClinicNums=clinic.ClinicNum.ToString() };
			FeeSchedGroups.Insert(feeSchedGroup);
			FeeSchedGroup feeSchedGroupStored=FeeSchedGroups.GetAll().Single(x => x.FeeSchedGroupNum==feeSchedGroup.FeeSchedGroupNum);
			OpenAndSave(() => new FormFeeSchedGroupEdit(feeSchedGroupStored),"FormFeeSchedGroupEdit_Load",form => Type(form,"textDescription","Changed"));
			Assert.AreEqual(("Changed",feeSched.FeeSchedNum),(feeSchedGroupStored.Description,feeSchedGroupStored.FeeSchedNum));
		}
		#endregion Setup windows

		#region Images
		///<summary>A mount in a hidden category could not be saved at all (WPF).</summary>
		[TestMethod]
		public void Mount_KeepsItsHiddenCategory() {
			(Def defHidden,Def defOther)=MakeDefs(DefCat.ImageCats);
			long Edit(Action<WpfControls.UI.ListBox> action) {
				Mount mount=new Mount { PatNum=NewPatient().PatNum,DocCategory=defHidden.DefNum,DateCreated=DateTime.Now,Description="Mount",Note="" };
				Mounts.Insert(mount);
				List<string> listMessages=WindowRig.Run(() => {
					FrmMountEdit frmMountEdit=new FrmMountEdit { MountCur=mount };
					WindowRig.Call(frmMountEdit,"FrmMountEdit_Load");
					action(WindowRig.Get<WpfControls.UI.ListBox>(frmMountEdit,"listCategory"));
					WindowRig.Get<WpfControls.UI.TextBox>(frmMountEdit,"textDescription").Text="Changed";
					WindowRig.Call(frmMountEdit,"butSave_Click");
				});
				Assert.AreEqual("",string.Join(" | ",listMessages));
				Assert.AreEqual("Changed",Stored("Description","mount","MountNum",mount.MountNum));
				return PIn.Long(Stored("DocCategory","mount","MountNum",mount.MountNum));
			}
			Assert.AreEqual(defHidden.DefNum,Edit(listBox => Assert.AreEqual(defHidden.ItemName+HIDDEN,listBox.Items.GetTextShowingAt(listBox.SelectedIndex))));
			Assert.AreEqual(defOther.DefNum,Edit(listBox => listBox.SelectedIndex=Defs.GetDefsForCategory(DefCat.ImageCats,true).FindIndex(x => x.DefNum==defOther.DefNum)));
		}
		#endregion Images
	}
}
